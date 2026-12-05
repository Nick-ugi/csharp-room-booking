# 회의실·장비 예약

회사 안의 회의실과 장비(빔프로젝터, 노트북 등)를 30분 단위로 예약하는 웹 애플리케이션입니다.
C# 풀스택 웹 개발자 지원용 포트폴리오로, **Blazor WebAssembly 화면 → ASP.NET Core Web API → EF Core → SQL Server**를 처음부터 끝까지 직접 만들었습니다.
핵심 규칙은 "같은 자원을 같은 시간에 두 번 예약할 수 없다"이며, 동시에 들어온 요청까지 막도록 낙관적 동시성 제어를 적용했습니다.

> 현재 1단계(핵심 예약 기능)까지 완료했습니다. 관리자 기능, Docker/Azure 배포는 다음 단계에서 진행합니다.

## 기술 스택과 공고 키워드

| 공고 키워드 | 이 프로젝트에서 보여주는 곳 |
|---|---|
| Blazor | `Booking.Client` (Blazor WebAssembly) 전체 화면 |
| ASP.NET Core MVC / Razor | `Booking.Api`의 Controller 기반 Web API (MVC의 Model·Controller), Razor 컴포넌트 문법 (View는 의도적으로 사용하지 않음) |
| MSSQL + EF Core | SQL Server + EF Core 마이그레이션, 낙관적 동시성 제어 |
| 클라우드 배포 / Docker | 로컬 DB는 Docker 컨테이너. 배포(Docker 이미지, GitHub Actions, Azure Container Apps + Azure SQL)는 3단계 예정 |

- .NET 10, C#
- 인증: ASP.NET Core Identity (`MapIdentityApi`) + 쿠키 인증
- 테스트: xUnit, `FakeTimeProvider`

## 구조

```
[브라우저]  Booking.Client  (Blazor WebAssembly, 화면 전부)
     │  HTTPS 요청 + 로그인 쿠키
     ▼
[서버]     Booking.Api     (ASP.NET Core Web API, Controller 방식)
     │  EF Core
     ▼
[DB]       SQL Server (로컬: Docker 컨테이너)
```

| 프로젝트 | 역할 |
|---|---|
| `src/Booking.Api` | Controller, 예약 서비스, 규칙(겹침 판정), EF Core `DbContext`, 마이그레이션, Identity, 시드 |
| `src/Booking.Client` | Blazor WebAssembly 화면, `ApiClient`, 로그인 상태 관리 (Bootstrap 기본 스타일) |
| `src/Booking.Shared` | 요청/응답 DTO, 입력 검증 특성, 정책 상수, 시간 규칙(R1~R3). 화면과 서버가 같은 코드를 씁니다. |
| `tests/Booking.Api.Tests` | xUnit 단위 테스트 |

### API

| 메서드 | 경로 | 설명 |
|---|---|---|
| POST | `/api/auth/register` | 회원가입 |
| POST | `/api/auth/login?useCookies=true` | 로그인 (쿠키 발급) |
| POST | `/api/auth/logout` | 로그아웃 (본문 `{}`) |
| GET | `/api/auth/me` | 로그인한 사용자 정보 |
| GET | `/api/resources?type=` | 자원 목록 (`1`=회의실, `2`=장비) |
| GET | `/api/resources/{id}` | 자원 상세 |
| GET | `/api/resources/{id}/schedule?date=` | 하루 시간표 (다른 사람의 예약은 시간만 보임) |
| POST | `/api/reservations` | 예약 만들기 |
| GET | `/api/reservations/mine` | 오늘 이후의 내 예약 |
| POST | `/api/reservations/{id}/cancel` | 예약 취소 |

오류 응답은 ProblemDetails 형식이고, 확장 필드 `code`(예: `RESERVATION_OVERLAP`)와 한국어 `detail` 문구를 담습니다.
요청 예시는 `src/Booking.Api/Booking.Api.http`에 있습니다.

## 예약 규칙

| # | 규칙 | 조건 | 확인 위치 | 위반 시 |
|---|---|---|---|---|
| R1 | 시간 순서 | 시작 < 종료 | 화면 + 서버 | 400 `INVALID_TIME_RANGE` |
| R2 | 30분 단위 | 분이 0 또는 30 | 화면 + 서버 | 400 `NOT_30_MIN_UNIT` |
| R3 | 운영 시간 | 09:00 ≤ 시작, 종료 ≤ 18:00 | 화면 + 서버 | 400 `OUTSIDE_BUSINESS_HOURS` |
| R4 | 과거 금지 | 날짜 + 시작 시각 > 지금(한국 시간) | 서버 | 400 `PAST_TIME` |
| R5 | 예약 가능 기간 | 날짜 ≤ 오늘 + 30일 | 서버 | 400 `TOO_FAR_AHEAD` |
| R6 | 활성 자원 | 예약을 받는 자원 | 서버 | 409 `RESOURCE_INACTIVE` |
| R7 | **겹침 금지** | `기존.시작 < 새.종료` 그리고 `새.시작 < 기존.종료` | 서버 | 409 `RESERVATION_OVERLAP` |
| R8 | 취소 조건 | 본인 예약, 아직 취소 안 됨, 시작 전 | 서버 | 403 `FORBIDDEN` / 409 `ALREADY_CANCELLED` / 409 `ALREADY_STARTED` |

- 규칙은 R1부터 순서대로 확인하고, 처음 어긋난 규칙 하나만 응답합니다.
- 종료 시각은 범위에 포함하지 않습니다. 10:00~11:00 예약 뒤에 11:00~12:00 예약은 가능합니다.
- **동시 요청:** 자원마다 `ReservationVersion` 값을 두고, 예약을 저장할 때 함께 바꿉니다. 그 사이 다른 요청이 먼저 저장했다면 EF Core가 `DbUpdateConcurrencyException`을 내고, 처음부터 다시 확인합니다(최대 3번). 같은 칸에 동시에 10건을 보내면 1건만 저장되고 9건은 409가 됩니다.
- "지금"과 "오늘"은 서버 시간대와 상관없이 한국 시간(UTC+9)으로 계산합니다.

## 개발 환경에서 실행

### 1. 준비

- [.NET 10 SDK](https://dotnet.microsoft.com/download) — Windows: `winget install Microsoft.DotNet.SDK.10`
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- 개발용 HTTPS 인증서 신뢰: `dotnet dev-certs https --trust` (확인 창에서 "예")

### 2. SQL Server 컨테이너 실행

SA 비밀번호는 직접 정합니다(8자 이상, 대·소문자·숫자·기호 포함).

```bash
docker run -d --name booking-sql -e "ACCEPT_EULA=Y" -e "MSSQL_PID=Developer" \
  -e "MSSQL_SA_PASSWORD=<SA 비밀번호>" -p 1433:1433 -v booking-sql-data:/var/opt/mssql \
  mcr.microsoft.com/mssql/server:2022-latest
```

### 3. 연결 문자열 저장 (저장소에는 올라가지 않음)

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=Booking;User Id=sa;Password=<SA 비밀번호>;TrustServerCertificate=True" --project src/Booking.Api
```

### 4. 실행

터미널 두 개에서 각각 실행합니다. API는 처음 실행할 때 DB 마이그레이션과 자원 5개 시드를 자동으로 적용합니다.

```bash
dotnet run --project src/Booking.Api --launch-profile https   # https://localhost:7119
dotnet run --project src/Booking.Client                       # https://localhost:7291
```

브라우저에서 `https://localhost:7291`을 열고 회원가입합니다.

## 테스트

```bash
dotnet test
```

단위 테스트 32개: 시간 규칙(R1~R3), 한국 시간과 일정 규칙(R4·R5, 자정 전후 포함), 겹침 판정(R7), 시간표 칸 계산.

## 진행 단계

- [x] **1단계: 핵심 예약** — 회원가입·로그인, 자원 목록, 하루 시간표, 예약 만들기(R1~R7), 내 예약과 취소(R8), 단위 테스트
- [ ] **2단계: 관리자 기능과 테스트 보강** — 관리자 역할, 자원 관리, 전체 예약 조회, 실제 SQL Server를 쓰는 통합 테스트(동시성 포함)
- [ ] **3단계: 실행과 배포** — Docker 이미지와 `docker compose up`, GitHub Actions CI/CD, Azure Container Apps + Azure SQL, 데모 계정

## 수동 확인 체크리스트

로그인·회원가입
- [ ] 로그인하지 않고 `/`에 들어가면 `/login`으로 이동한다.
- [ ] 회원가입에서 비밀번호 `short`를 넣으면 한국어 오류가 보인다.
- [ ] 정상 가입 → 자동 로그인 → `/`, 메뉴에 이메일이 보인다.
- [ ] 로그아웃 → `/login`
- [ ] 틀린 비밀번호 → `이메일 또는 비밀번호가 올바르지 않습니다.`

자원과 시간표
- [ ] 목록에 자원 5개가 보이고 전체/회의실/장비 필터가 동작한다.
- [ ] 내 예약은 시간표에 "내 예약", 다른 사람의 예약은 "예약됨"으로 보인다.
- [ ] `/resources/999` → `자원을 찾을 수 없습니다.`
- [ ] `/resources/1?date=abc` → 오늘 날짜 시간표

예약 만들기
- [ ] 시간표의 빈 칸 → 값이 채워진 폼 → 제출 → `/my`에 새 예약이 보인다.
- [ ] 같은 칸을 다시 예약 → `HH:mm~HH:mm에 이미 예약이 있습니다.`
- [ ] 종료를 시작보다 이르게 고르면 즉시 `종료 시각은 시작 시각보다 늦어야 합니다.`가 보이고 버튼이 비활성화된다.
- [ ] 오늘 지난 시각 칸 → `이미 지난 시각은 예약할 수 없습니다.`
- [ ] 사용 목적을 비우면 `사용 목적을 입력해 주세요.`
- [ ] `/reserve?resourceId=abc&start=25:00` → `자원을 찾을 수 없습니다.` / `/reserve?resourceId=1&start=25:00` → 시작 09:00
- [ ] 제출 버튼을 빠르게 두 번 눌러도 예약이 1건만 생긴다.
- [ ] 다른 탭에서 로그아웃한 뒤 제출 → `/login`으로 이동한다.

내 예약
- [ ] 취소 → 상태가 `취소됨`이 되고, 시간표에서 해당 칸이 빈 칸이 된다.
- [ ] 이미 시작된 예약을 취소하면 `이미 시작된 예약은 취소할 수 없습니다.`가 나온다.

## 알려진 한계

- 한 시간대(한국 시간)만 지원합니다. 여러 시간대를 지원하려면 UTC로 저장해야 합니다.
- 이메일 인증, 비밀번호 찾기, 알림이 없습니다.
- 화면 컴포넌트 자동 테스트와 E2E 테스트가 없습니다(규칙 로직은 Shared와 서버 단위 테스트로 확인).
- 반복 예약과 승인 절차가 없습니다.
- (3단계 배포 후) 무료 구성이라 한동안 접속이 없으면 첫 접속이 느리고, 데모 데이터는 앱이 다시 시작될 때 초기화됩니다.
