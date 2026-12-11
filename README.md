# 회의실·장비 예약

[![CI](https://github.com/Nick-ugi/csharp-room-booking/actions/workflows/ci.yml/badge.svg)](https://github.com/Nick-ugi/csharp-room-booking/actions/workflows/ci.yml)

회사 안의 회의실과 장비(빔프로젝터, 노트북 등)를 30분 단위로 예약하는 웹 애플리케이션입니다.
C# 풀스택 웹 개발자 지원용 포트폴리오로, **Blazor WebAssembly 화면 → ASP.NET Core Web API → EF Core → SQL Server**를 처음부터 끝까지 직접 만들었습니다.
핵심 규칙은 "같은 자원을 같은 시간에 두 번 예약할 수 없다"이며, 동시에 들어온 요청까지 막도록 낙관적 동시성 제어를 적용했습니다.

> 현재 3단계 중 Docker 이미지와 GitHub Actions CI까지 완료했습니다. `docker compose up` 한 번으로 앱과 DB를 함께 실행할 수 있습니다. Azure 배포는 다음 단계에서 진행합니다.

## 기술 스택과 공고 키워드

| 공고 키워드 | 이 프로젝트에서 보여주는 곳 |
|---|---|
| Blazor | `Booking.Client` (Blazor WebAssembly) 전체 화면 |
| ASP.NET Core MVC / Razor | `Booking.Api`의 Controller 기반 Web API (MVC의 Model·Controller), Razor 컴포넌트 문법 (View는 의도적으로 사용하지 않음) |
| MSSQL + EF Core | SQL Server + EF Core 마이그레이션, 낙관적 동시성 제어 |
| 클라우드 배포 / Docker | 멀티 스테이지 `Dockerfile`, `compose.yaml`(앱 + SQL Server), GitHub Actions CI(테스트 → 이미지 → 스모크 테스트 → ghcr.io 배포). Azure Container Apps + Azure SQL은 다음 단계 |

- .NET 10, C#
- 인증: ASP.NET Core Identity (`MapIdentityApi`) + 쿠키 인증
- 테스트: xUnit, `FakeTimeProvider`, `WebApplicationFactory` + Testcontainers(실제 SQL Server 컨테이너)

## 구조

```
[브라우저]  Booking.Client  (Blazor WebAssembly, 화면 전부)
     │  HTTPS 요청 + 로그인 쿠키
     ▼
[서버]     Booking.Api     (ASP.NET Core Web API, Controller 방식)
                           + Booking.Client 정적 파일 제공 (배포 시 같은 주소 하나로 화면과 API를 함께 서비스)
     │  EF Core
     ▼
[DB]       SQL Server (로컬: Docker 컨테이너)
```

| 프로젝트 | 역할 |
|---|---|
| `src/Booking.Api` | Controller, 예약·자원 서비스, 규칙(겹침 판정, 취소 조건), EF Core `DbContext`, 마이그레이션, Identity(Admin 역할), 시드 |
| `src/Booking.Client` | Blazor WebAssembly 화면(관리자 화면 포함), `ApiClient`, 로그인 상태 관리 (Bootstrap 기본 스타일) |
| `src/Booking.Shared` | 요청/응답 DTO, 입력 검증 특성, 정책 상수, 시간 규칙(R1~R3). 화면과 서버가 같은 코드를 씁니다. |
| `tests/Booking.Api.Tests` | 단위 테스트(`Unit/`)와 통합 테스트(`Integration/`, 실제 API + Testcontainers SQL Server) |

### API

| 메서드 | 경로 | 설명 |
|---|---|---|
| POST | `/api/auth/register` | 회원가입 |
| POST | `/api/auth/login?useCookies=true` | 로그인 (쿠키 발급) |
| POST | `/api/auth/logout` | 로그아웃 (본문 `{}`) |
| GET | `/api/auth/me` | 로그인한 사용자 정보 |
| GET | `/api/resources?type=&includeInactive=` | 자원 목록 (`1`=회의실, `2`=장비). `includeInactive=true`는 관리자에게만 적용되고, 일반 사용자에게는 항상 활성 자원만 보입니다. |
| GET | `/api/resources/{id}` | 자원 상세 |
| GET | `/api/resources/{id}/schedule?date=` | 하루 시간표 (다른 사람의 예약은 시간만 보임) |
| POST | `/api/reservations` | 예약 만들기 |
| GET | `/api/reservations/mine` | 오늘 이후의 내 예약 |
| POST | `/api/reservations/{id}/cancel` | 예약 취소 (관리자는 다른 사람의 예약도 취소 가능) |
| POST | `/api/resources` | 자원 추가 (관리자). 이름이 겹치면 409 `DUPLICATE_RESOURCE_NAME` |
| PUT | `/api/resources/{id}` | 자원 수정과 활성/비활성 전환 (관리자). 삭제 API는 없습니다. |
| GET | `/api/admin/reservations?date=&resourceId=` | 전체 예약 (관리자). `date` 필수, `resourceId` 선택, 예약자 이메일 포함 |
| GET | `/health` | 헬스 체크 (앱과 DB 연결). 정상이면 200 `Healthy` |

`/api/`로 시작하는 없는 주소는 화면(index.html)으로 넘어가지 않고 404를 돌려줍니다. 그 밖의 주소(`/admin/resources` 등)는 Blazor 화면이 처리합니다.

오류 응답은 ProblemDetails 형식이고, 확장 필드 `code`(예: `RESERVATION_OVERLAP`)와 한국어 `detail` 문구를 담습니다.
요청 예시는 `src/Booking.Api/Booking.Api.http`에 있습니다.

### 화면

| 경로 | 화면 | 권한 |
|---|---|---|
| `/login`, `/register` | 로그인, 회원가입 | 누구나 |
| `/` | 자원 목록 (전체/회의실/장비 필터) | 로그인 |
| `/resources/{id}?date=` | 하루 시간표 (30분 칸 18개) | 로그인 |
| `/reserve` | 예약 만들기 | 로그인 |
| `/my` | 내 예약과 취소 | 로그인 |
| `/admin/resources` | 자원 추가, 수정, 비활성화 | 관리자 |
| `/admin/reservations` | 날짜·자원별 전체 예약 조회와 취소 | 관리자 |

관리자가 아니면 관리자 메뉴가 보이지 않고, 주소로 직접 들어오면 "권한이 없습니다."가 보입니다.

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
| R8 | 취소 조건 | 본인 예약(관리자는 모든 예약), 아직 취소 안 됨, 시작 전 | 서버 | 403 `FORBIDDEN` / 409 `ALREADY_CANCELLED` / 409 `ALREADY_STARTED` |

- 규칙은 R1부터 순서대로 확인하고, 처음 어긋난 규칙 하나만 응답합니다.
- 종료 시각은 범위에 포함하지 않습니다. 10:00~11:00 예약 뒤에 11:00~12:00 예약은 가능합니다.
- **동시 요청:** 자원마다 `ReservationVersion` 값을 두고, 예약을 저장할 때 함께 바꿉니다. 그 사이 다른 요청이 먼저 저장했다면 EF Core가 `DbUpdateConcurrencyException`을 내고, 처음부터 다시 확인합니다(최대 3번). 같은 칸에 동시에 10건을 보내면 1건만 저장되고 9건은 409가 됩니다(통합 테스트로 확인).
- 관리자가 자원을 수정·비활성화할 때도 `ReservationVersion`을 바꿉니다. 비활성화와 거의 동시에 저장되던 예약은 다시 확인되어 409 `RESOURCE_INACTIVE`가 됩니다.
- "지금"과 "오늘"은 서버 시간대와 상관없이 한국 시간(UTC+9)으로 계산합니다.

## Docker로 실행 (가장 빠른 방법)

[Docker Desktop](https://www.docker.com/products/docker-desktop/)만 있으면 됩니다. .NET SDK는 필요 없습니다.

```bash
cp .env.example .env        # 필요하면 .env의 비밀번호를 바꿉니다
docker compose up -d --build
```

- 브라우저에서 `http://localhost:8080`을 엽니다. 화면과 API가 같은 주소에서 동작합니다.
- 관리자 계정은 `.env`의 `ADMIN_EMAIL` / `ADMIN_PASSWORD`입니다.
- 처음 실행할 때 SQL Server가 준비되기까지 30초 정도 걸립니다. 상태 확인: `curl http://localhost:8080/health` → `Healthy`
- 확인 스크립트: `./scripts/smoke-test.sh` (헬스 체크, 화면 경로, API 404, Blazor 스크립트 확인)
- 종료: `docker compose down` (DB 데이터까지 지우려면 `docker compose down -v`)

빌드하지 않고 CI가 올린 이미지를 쓰려면 `.env`에 `BOOKING_IMAGE=ghcr.io/nick-ugi/csharp-room-booking:latest`를 넣고 `docker compose up -d`를 실행합니다.

이미지만 따로 실행할 때는 DB 연결 문자열과 관리자 계정을 환경 변수로 넘깁니다.

```bash
docker build -t csharp-room-booking .
docker run -d -p 8080:8080 \
  -e "ConnectionStrings__Default=Server=<DB 주소>,1433;Database=Booking;User Id=sa;Password=<SA 비밀번호>;TrustServerCertificate=True" \
  -e "Seed__AdminEmail=admin@test.local" -e "Seed__AdminPassword=<관리자 비밀번호>" \
  csharp-room-booking
```

| 파일 | 내용 |
|---|---|
| `Dockerfile` | 멀티 스테이지 빌드. SDK 이미지에서 `dotnet publish src/Booking.Api` (Booking.Client 화면 포함) → ASP.NET Core 런타임 이미지, root가 아닌 사용자로 8080 포트 실행 |
| `compose.yaml` | SQL Server 2022 + 앱. SQL Server가 준비된 뒤(healthcheck) 앱이 시작되고, 앱이 마이그레이션과 시드를 적용 |
| `.env.example` | SA 비밀번호, 관리자 계정, 사용할 이미지 설정 예시 |

## CI (GitHub Actions)

`.github/workflows/ci.yml`이 PR과 `main` 푸시마다 실행됩니다.

1. **빌드와 테스트:** `dotnet build`, `dotnet test` (단위 + Testcontainers SQL Server 통합 테스트)
2. **이미지 빌드와 스모크 테스트:** `docker build` → `docker compose up`으로 앱과 SQL Server 실행 → `scripts/smoke-test.sh`로 `/health`, `/`, `/admin/resources`(HTML), 없는 `/api` 주소(404) 확인
3. **배포 (main만):** 통과한 이미지를 `ghcr.io/nick-ugi/csharp-room-booking`에 `latest`와 `sha-<커밋>` 태그로 올립니다.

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

### 4. 관리자 계정 설정 (저장소에는 올라가지 않음)

```bash
dotnet user-secrets set "Seed:AdminEmail" "admin@test.local" --project src/Booking.Api
dotnet user-secrets set "Seed:AdminPassword" "<관리자 비밀번호>" --project src/Booking.Api
```

API가 시작될 때 `Admin` 역할과 이 계정을 만듭니다. 계정이 이미 있으면 비밀번호는 바꾸지 않고 역할만 확인합니다.
설정이 없으면 경고 로그만 남기고 관리자 계정 없이 시작합니다. 비밀번호는 Identity 기본 정책(6자 이상, 대·소문자·숫자·기호 포함)을 따라야 합니다.

### 5. 실행

터미널 두 개에서 각각 실행합니다. API는 처음 실행할 때 DB 마이그레이션과 자원 5개 시드를 자동으로 적용합니다.

```bash
dotnet run --project src/Booking.Api --launch-profile https   # https://localhost:7119
dotnet run --project src/Booking.Client                       # https://localhost:7291
```

브라우저에서 `https://localhost:7291`을 열고 회원가입합니다.

## 테스트

통합 테스트는 Testcontainers가 SQL Server 컨테이너를 직접 띄우므로 **Docker Desktop이 켜져 있어야** 합니다(개발용 DB 컨테이너와는 별개로, 테스트가 끝나면 지워집니다).

```bash
dotnet test                                              # 전체 (75개)
dotnet test --filter "FullyQualifiedName~.Unit."         # 단위 테스트만 (Docker 불필요)
```

- **단위 테스트 51개:** 시간 규칙(R1~R3), 한국 시간과 일정 규칙(R4·R5, 자정 전후 포함), 겹침 판정(R7), 취소 조건(R8, 관리자 예외 포함), 자원 요청 검증, 시간표 칸 계산
- **통합 테스트 24개** (실제 API + 실제 SQL Server):
  1. 로그인 없이 자원 목록 → 401
  2. 가입 → 로그인 → 예약 → 201
  3. 같은 시간대 재예약 → 409 `RESERVATION_OVERLAP`
  4. 다른 사용자의 예약 취소 → 403
  5. 일반 사용자의 자원 추가 → 403
  6. 관리자가 다른 사용자의 예약 취소 → 204
  7. **동시성:** 서로 다른 사용자 10명이 같은 칸을 동시에 예약 → 201은 정확히 1건, 나머지 9건은 409, DB에 유효한 예약 1건
  - 배포 형태: `/health` → 200 `Healthy`, 없는 `/api` 주소 → 404(HTML 아님), `/`와 `/admin/resources` → Blazor 화면 HTML
  - 그 밖에 자원 추가·수정(이름 중복은 대소문자·앞뒤 공백 무시, 비활성화 시 버전 변경), 비활성 자원 목록 권한, 관리자 전체 예약 조회(날짜 필수, 자원 필터, 예약자 이메일)

## 진행 단계

- [x] **1단계: 핵심 예약** — 회원가입·로그인, 자원 목록, 하루 시간표, 예약 만들기(R1~R7), 내 예약과 취소(R8), 단위 테스트
- [x] **2단계: 관리자 기능과 테스트 보강** — 관리자 역할, 자원 관리, 전체 예약 조회, 실제 SQL Server를 쓰는 통합 테스트(동시성 포함)
- [ ] **3단계: 실행과 배포**
  - [x] Docker 이미지와 `docker compose up`, 헬스 체크
  - [x] GitHub Actions CI (테스트 → 이미지 → 스모크 테스트 → ghcr.io)
  - [ ] Azure Container Apps + Azure SQL, 데모 계정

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

관리자 (`Seed:AdminEmail` 계정으로 로그인)
- [ ] 메뉴에 "자원 관리", "전체 예약"이 보인다. 일반 사용자에게는 보이지 않고, 주소로 직접 열면 `권한이 없습니다.`
- [ ] 자원 추가 → 표에 나타난다. 같은 이름(대소문자·앞뒤 공백만 다름)을 다시 추가 → `같은 이름의 자원이 이미 있습니다.`
- [ ] 회의실인데 수용 인원을 비우고 추가 → `회의실은 수용 인원을 1~100명으로 입력해 주세요.`
- [ ] 수용 인원을 넣은 채 종류를 장비로 바꾸고 저장 → 수용 인원 칸이 사라지고 저장된다.
- [ ] 위치만 바꿔 저장 → 반영된다. [비활성화] → 상태 `비활성`, `/` 목록에서 사라짐. [다시 사용] → 돌아온다.
- [ ] 전체 예약에서 날짜를 고르면 그날 예약이 예약자 이메일과 함께 보이고, [취소] → `취소됨`
- [ ] 자원 필터를 다른 자원으로 바꾸면 그 예약이 사라지고 `이 날짜에 예약이 없습니다.`
- [ ] 이미 시작된 예약의 [취소] → `이미 시작된 예약은 취소할 수 없습니다.`

## 알려진 한계

- 한 시간대(한국 시간)만 지원합니다. 여러 시간대를 지원하려면 UTC로 저장해야 합니다.
- 이메일 인증, 비밀번호 찾기, 알림이 없습니다.
- 화면 컴포넌트 자동 테스트와 E2E 테스트가 없습니다(규칙 로직은 단위 테스트, API 동작은 통합 테스트로 확인).
- 역할은 `Admin` 하나이고, 관리자 지정은 설정값의 계정 하나만 합니다(역할 관리 화면 없음).
- 반복 예약과 승인 절차가 없습니다.
- (3단계 배포 후) 무료 구성이라 한동안 접속이 없으면 첫 접속이 느리고, 데모 데이터는 앱이 다시 시작될 때 초기화됩니다.
