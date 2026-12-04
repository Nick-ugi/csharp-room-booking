# 회의실·장비 예약 웹앱 설계 (C# 풀스택 포트폴리오)

- 작성일: 2026-12-05
- 상태: 설계 확정 전 검토용

---

## 0. 목적과 성공 기준

### 목적
C# **풀스택 웹** 개발자 채용에 지원할 때 보여줄 포트폴리오다. 서류 검토자와 면접관이 코드, 실행 결과, 설계 설명을 보고 "C#/.NET으로 화면부터 DB, 배포까지 끝까지 만들 수 있다"고 판단할 수 있어야 한다.

### 대상 공고 키워드와 대응
| 공고 키워드 | 이 프로젝트에서 보여주는 곳 |
|---|---|
| Blazor | `Booking.Client` (Blazor WebAssembly) 전체 화면 |
| ASP.NET Core MVC / Razor | `Booking.Api`의 Controller 기반 Web API (MVC의 Model·Controller), Razor 컴포넌트 문법 (View는 의도적으로 사용하지 않음) |
| MSSQL + EF Core | SQL Server + EF Core 마이그레이션, 낙관적 동시성 제어 |
| 클라우드 배포 / Docker | Docker 이미지, `docker compose`, GitHub Actions, Azure Container Apps + Azure SQL Database |

### 전제 조건
- 개발자는 C#/.NET 경험이 거의 없다. **코드 전부를 면접에서 직접 설명할 수 있어야** 하므로 개념 수를 줄이고 공식 템플릿과 공식 문서 예제를 따른다.
- 마감이 없다. 단계별로 만들고, 각 단계가 끝날 때마다 GitHub에 공개할 수 있는 상태를 유지한다.

### 최종 성공 기준
1. `docker compose up` 한 줄로 로컬에서 실행된다.
2. 중복 예약 방지가 자동 테스트로 증명된다. 동시 요청 상황도 포함한다.
3. README만 읽어도 위 공고 키워드를 모두 확인할 수 있다.
4. 데모 URL에 접속해서 공개된 데모 계정으로 로그인하고 예약할 수 있다.

---

## 1. 범위와 단계

**용어:** 회의실과 장비를 묶어 **자원(Resource)**이라고 부른다. 둘 다 같은 예약 규칙을 따른다.

### 1단계: 핵심 예약 (첫 공개 버전)
- 회원가입, 로그인, 로그아웃
- 자원 목록 (종류별 필터). 자원은 시드 데이터로 미리 넣는다.
- 자원별 하루 시간표 (30분 칸 18개, 09:00~18:00)
- 예약 만들기 (R1~R7 규칙 검증)
- 내 예약 목록과 취소 (R8)
- 오류 응답 형식 (ProblemDetails + `code`, 7장). 예약 폼이 겹침 같은 실패 이유를 보여주려면 1단계부터 필요하다.
- 단위 테스트 (규칙 R1~R7)
- README 초안
- **완료 조건:** 로컬에서 "가입 → 로그인 → 시간표 → 예약 → 중복 거절 → 내 예약 → 취소" 흐름이 동작한다. 단위 테스트가 모두 통과한다. GitHub 공개 저장소에 올라가 있다.

### 2단계: 관리자 기능과 테스트 보강
- 관리자 역할. 첫 관리자 계정은 설정값으로 시드한다.
- 자원 추가, 수정, 비활성화 (삭제 기능은 없음)
- 전체 예약 조회 (날짜 필수, 자원 선택)와 관리자 취소
- 통합 테스트 (실제 API + 실제 SQL Server, 동시성 테스트 포함)
- **완료 조건:** 관리자 화면이 동작하고, 통합 테스트(동시성 포함)가 모두 통과한다.

### 3단계: 실행과 배포
- 배포용 Docker 이미지 (API가 화면 파일도 함께 제공), `docker compose up`
- GitHub Actions: CI(빌드와 테스트), CD(이미지 게시와 Azure 배포)
- Azure Container Apps + Azure SQL Database 무료 제공분에 배포
- 데모 모드: 로그인 화면에 데모 계정 안내, 앱 시작 시 데모 데이터 초기화
- `/health` 헬스 체크
- README 완성 (스크린샷/GIF, 구조 그림, 설계 결정, 실행 방법, 알려진 한계, 수동 확인 체크리스트)
- **완료 조건:** 성공 기준 1~4를 모두 만족한다. CI가 통과(녹색) 상태다.

### 4단계 (선택)
- 주간 달력 화면
- 자원별 이용률 통계 대시보드

### 구현 계획 작성 방식
구현 계획은 단계별로 따로 작성한다. 먼저 1단계 계획만 작성하고, 1단계가 끝나면 다음 단계 계획을 작성한다.

### 만들지 않을 것
반복 예약, 승인 절차, 이메일·알림 발송(이메일 인증과 비밀번호 찾기 포함), Outlook/Google 캘린더 연동, 소셜 로그인, 다국어, 모바일 앱, 화면 컴포넌트 자동 테스트, 브라우저 E2E 테스트.

---

## 2. 전체 구조

```
[브라우저]  Booking.Client  (Blazor WebAssembly, 화면 전부)
     │  HTTPS 요청 + 로그인 쿠키
     ▼
[서버]     Booking.Api     (ASP.NET Core Web API, Controller 방식)
     │  EF Core
     ▼
[DB]       SQL Server (로컬: Docker 컨테이너 / 배포: Azure SQL Database)
```

- 런타임은 .NET 10 (LTS)이다.
- 솔루션 하나에 프로젝트 4개를 둔다.

| 프로젝트 | 역할 | 참조 |
|---|---|---|
| `src/Booking.Api` | Controller, 예약 서비스, 규칙(겹침 판정), EF Core `DbContext`, 마이그레이션, Identity, 시드 | Shared, (배포용) Client |
| `src/Booking.Client` | Blazor WebAssembly 화면, `ApiClient`, 인증 상태 관리. Bootstrap 스타일(템플릿 기본값) | Shared |
| `src/Booking.Shared` | 요청/응답 DTO, 입력 검증 특성(DataAnnotations), `ReservationPolicy` 상수, `ReservationTimeRules`(R1~R3) | 없음 |
| `tests/Booking.Api.Tests` | xUnit 단위 테스트(`Unit/`)와 통합 테스트(`Integration/`) | Api, Shared |

### 인증과 권한
- ASP.NET Core Identity의 `MapIdentityApi`를 쓰고, **쿠키 인증**으로 로그인 상태를 유지한다. Microsoft 공식 문서의 "standalone Blazor WebAssembly + Identity" 예제 구성을 따른다.
- 사용자 엔티티는 `IdentityUser`를 그대로 쓴다. 추가 필드는 없다.
- 역할은 `Admin` 하나만 만든다. 로그인한 사용자는 모두 일반 사용자이고, `Admin` 역할이 있으면 관리자다. 가입할 때 따로 역할을 붙이지 않아도 되므로 `MapIdentityApi`의 회원가입을 그대로 쓸 수 있다.
- 비밀번호 정책은 Identity 기본값을 쓴다. 이메일 인증은 하지 않는다.
- Client는 `/api/auth/me`를 호출해서 로그인 여부와 역할을 알아낸다(`AuthenticationStateProvider` 구현).
- Client의 모든 API 요청은 쿠키를 포함해서 보낸다(`BrowserRequestCredentials.Include`를 설정하는 핸들러).

### 개발과 배포 환경에서 주소 차이
| 환경 | Client 주소 | API 주소 | CORS | 쿠키 SameSite |
|---|---|---|---|---|
| 개발 | `https://localhost` (Client 템플릿이 정한 포트) | `https://localhost` (Api 템플릿이 정한 다른 포트) | Development 환경에서만 Client 주소 허용 + credentials 허용 | Lax (포트만 다르면 같은 사이트) |
| `docker compose` / Azure | 같은 주소 (API가 화면 파일 제공) | 같은 주소 | 없음 | Lax |

- Client의 API 기본 주소는 `wwwroot/appsettings.json`의 `ApiBaseAddress`에서 읽는다. 값이 비어 있으면 자신이 실행 중인 주소(`HostEnvironment.BaseAddress`)를 쓴다.
- 배포 환경에서는 `/api/*`와 `/health`를 제외한 경로가 `index.html`로 fallback된다. 그래서 Client의 화면 경로는 모두 Blazor 라우터가 처리한다.

---

## 3. 데이터 모델

Identity가 만드는 테이블(AspNetUsers 등)을 제외하고 직접 설계하는 테이블은 2개다.

### Resource
| 컬럼 | 타입 | 제약 |
|---|---|---|
| Id | int | PK, identity |
| Name | nvarchar(100) | 필수, **고유 인덱스** |
| Type | int | 필수. `ResourceType` enum: `MeetingRoom = 1`, `Equipment = 2` |
| Capacity | int? | 회의실이면 필수(1~100), 장비이면 `null` |
| Location | nvarchar(100)? | 선택 |
| IsActive | bit | 기본값 `true` |
| ReservationVersion | uniqueidentifier | `[ConcurrencyCheck]`. 예약을 생성할 때마다 새 Guid로 바꾼다(4장 참고). |

### Reservation
| 컬럼 | 타입 | 제약 |
|---|---|---|
| Id | int | PK, identity |
| ResourceId | int | FK → Resource |
| UserId | nvarchar(450) | FK → AspNetUsers |
| Date | date (`DateOnly`) | 필수 |
| StartTime | time (`TimeOnly`) | 필수 |
| EndTime | time (`TimeOnly`) | 필수 |
| Purpose | nvarchar(200) | 필수, 1~200자 |
| CreatedAt | datetimeoffset | 필수 (UTC 시각, `TimeProvider.GetUtcNow()`) |
| CancelledAt | datetimeoffset? | `null`이면 유효한 예약. 취소해도 행을 지우지 않는다. |

- 인덱스: `(ResourceId, Date)`. 하루 시간표 조회와 겹침 검사에 쓴다.
- 자원을 비활성화해도 이미 잡힌 예약은 그대로 남는다. 필요하면 관리자가 하나씩 취소한다.

### 시간 처리
- 한국의 한 사무실에서 쓰는 앱으로 가정한다. 예약 시각은 **날짜(`DateOnly`)와 벽시계 시각(`TimeOnly`)으로 따로** 저장한다. 시간대 변환은 하지 않는다.
- "현재 시각"은 `TimeProvider`로 받아서 **고정 오프셋 +09:00**으로 변환한다. 한국은 서머타임이 없어서 고정 오프셋으로 충분하고, 서버 OS의 시간대 데이터에 의존하지 않는다.
- 테스트에서는 `FakeTimeProvider`로 현재 시각을 고정한다.
- 주말과 공휴일은 구분하지 않는다. 모든 날짜에 같은 규칙을 적용한다.

---

## 4. 예약 규칙

### 정책 상수 (`Booking.Shared.ReservationPolicy`)
| 이름 | 값 |
|---|---|
| SlotMinutes | 30 |
| OpenTime | 09:00 |
| CloseTime | 18:00 |
| MaxDaysAhead | 30 |

### 규칙
| # | 규칙 | 정확한 조건 | 확인 위치 | 위반 시 응답 |
|---|---|---|---|---|
| R1 | 시간 순서 | `StartTime < EndTime` | Shared (화면 + 서버) | 400 `INVALID_TIME_RANGE` |
| R2 | 30분 단위 | 시작·종료 시각의 분이 0 또는 30이고, 초가 0 | Shared | 400 `NOT_30_MIN_UNIT` |
| R3 | 운영 시간 | `OpenTime ≤ StartTime` 그리고 `EndTime ≤ CloseTime` | Shared | 400 `OUTSIDE_BUSINESS_HOURS` |
| R4 | 과거 금지 | `Date + StartTime > 현재(KST)` | 서버 | 400 `PAST_TIME` |
| R5 | 예약 가능 기간 | `Date ≤ 오늘(KST) + 30일` | 서버 | 400 `TOO_FAR_AHEAD` |
| R6 | 활성 자원 | `Resource.IsActive == true` | 서버 | 409 `RESOURCE_INACTIVE` |
| R7 | **겹침 금지** | 아래 "겹침 판정" 참고 | 서버 | 409 `RESERVATION_OVERLAP` |
| R8 | 취소 조건 | 본인 예약이거나 요청자가 관리자이고, 아직 취소되지 않았고, `Date + StartTime > 현재(KST)` | 서버 | 403 `FORBIDDEN` / 409 `ALREADY_CANCELLED` / 409 `ALREADY_STARTED` |

- 규칙은 R1부터 순서대로 확인하고, **처음 어긋난 규칙 하나만** 응답한다.
- 존재하지 않는 자원이나 예약이면 404 `NOT_FOUND`를 응답한다. 이 확인은 R6과 R8보다 먼저 한다.

### 겹침 판정 (R7)
- 같은 `ResourceId`, 같은 `Date`이면서 `CancelledAt == null`인 기존 예약 중에서, 다음 조건을 만족하는 예약이 하나라도 있으면 겹친 것이다.
  `기존.StartTime < 새.EndTime` **그리고** `새.StartTime < 기존.EndTime`
- 종료 시각은 범위에 포함하지 않는다(반열린 구간). 10:00~11:00 예약 뒤에 11:00~12:00 예약은 가능하다.
- 판정은 **DB와 상관없는 순수 함수**(`Booking.Api` 안의 `ReservationOverlap.FindConflict`)로 만든다. 서비스는 그날의 유효한 예약을 DB에서 읽어서 이 함수에 넘긴다.
- 409 응답의 `detail` 문구에는 겹친 기존 예약의 시간대를 넣는다. 예: "10:00~11:00에 이미 예약이 있습니다."

### 동시 요청 처리 (낙관적 동시성 제어)
두 요청이 동시에 "겹침 없음"을 확인하고 둘 다 저장되는 것을 막는다.

1. 서비스는 **자원을 먼저 읽고**(변경 추적 상태, `ReservationVersion` 포함), **그다음에 그날의 예약을 읽는다.** 이 순서를 지켜야 빈틈이 생기지 않는다.
2. R4~R7을 확인한다.
3. 예약을 추가하고 `resource.ReservationVersion = Guid.NewGuid()`로 바꾼 뒤, `SaveChangesAsync`를 한 번 호출한다. 예약 추가와 버전 변경은 하나의 트랜잭션으로 저장된다.
4. 다른 요청이 그 사이에 같은 자원에 예약을 저장했다면, 버전 조건 때문에 UPDATE가 0행이 되고 `DbUpdateConcurrencyException`이 발생한다. 이때 트랜잭션 전체가 취소된다.
5. 예외가 나면 변경 추적기를 비우고 1번부터 다시 한다. **총 3번 시도한다.**
   - 다시 확인했을 때 실제로 겹치면 409 `RESERVATION_OVERLAP`
   - 겹치지 않으면 정상 저장
   - 3번 모두 버전 충돌이면 409 `CONCURRENT_UPDATE` ("잠시 후 다시 시도해 주세요")
- 예약 취소는 겹침을 줄이는 방향의 변경이므로 버전을 바꾸지 않는다.
- 자원 정보를 수정할 때(관리자)는 일반 UPDATE로 저장한다. 버전 조건이 붙어 있으므로, 예약 생성과 동시에 일어나면 한쪽이 재시도된다.

### 고려했다가 제외한 대안
- **DB 행 잠금(비관적 잠금, `UPDLOCK`):** SQL을 직접 써야 하고, EF Core의 기본 흐름에서 벗어난다.
- **30분 칸 테이블 + 고유 인덱스:** 테이블이 하나 늘고, 예약 생성과 취소 때마다 칸 행을 함께 관리해야 한다.

---

## 5. API

Controller 방식(`[ApiController]`)이다. 인증 관련 경로를 제외하고 `/api` 아래는 모두 로그인이 필요하다.

| 메서드 · 경로 | 설명 | 권한 | 단계 |
|---|---|---|---|
| `POST /api/auth/register` | 회원가입 (`MapIdentityApi`) | 누구나 | 1 |
| `POST /api/auth/login?useCookies=true` | 로그인 (`MapIdentityApi`) | 누구나 | 1 |
| `POST /api/auth/logout` | 로그아웃 (직접 구현) | 로그인 | 1 |
| `GET /api/auth/me` | 이메일과 역할 목록 (직접 구현) | 로그인 | 1 |
| `GET /api/resources?type=&includeInactive=` | 자원 목록. `includeInactive=true`는 관리자만 쓸 수 있고, 일반 사용자에게는 항상 활성 자원만 보인다. | 로그인 | 1 |
| `GET /api/resources/{id}` | 자원 상세 | 로그인 | 1 |
| `GET /api/resources/{id}/schedule?date=` | 하루 시간표: 유효한 예약마다 `{startTime, endTime, isMine, reservationId(본인 예약일 때만)}` | 로그인 | 1 |
| `POST /api/reservations` | 예약 생성: 성공 201 + 생성된 예약 | 로그인 | 1 |
| `GET /api/reservations/mine` | `Date ≥ 오늘(KST)`인 내 예약(취소 포함, 상태 표시)을 날짜·시작 시각 오름차순으로 | 로그인 | 1 |
| `POST /api/reservations/{id}/cancel` | 취소: 성공 204. 관리자는 남의 예약도 취소할 수 있다(2단계부터). | 로그인 | 1 |
| `POST /api/resources` | 자원 추가. 이름이 중복이면 409 `DUPLICATE_RESOURCE_NAME` | 관리자 | 2 |
| `PUT /api/resources/{id}` | 자원 수정과 활성/비활성 전환. 이름이 중복이면 409 `DUPLICATE_RESOURCE_NAME` | 관리자 | 2 |
| `GET /api/admin/reservations?date=&resourceId=` | 전체 예약. `date`는 필수, `resourceId`는 선택 | 관리자 | 2 |
| `GET /health` | 헬스 체크 | 누구나 | 3 |

- `MapIdentityApi`는 refresh, 이메일 인증, 비밀번호 찾기, `manage/*` 같은 다른 엔드포인트도 함께 만든다. Client는 이것들을 쓰지 않고, 이메일 발송 기능도 없다(알려진 한계).
- 날짜와 시각은 JSON에서 `"2026-12-10"`, `"10:00:00"` 형식이다(`DateOnly`, `TimeOnly`).
- 다른 사람의 예약은 시간표에서 "예약됨"으로만 보이고, 예약자 정보는 응답에 넣지 않는다.

---

## 6. 화면 (Booking.Client)

| 경로 | 화면 | 권한 | 단계 |
|---|---|---|---|
| `/login` | 로그인. 데모 모드이면 데모 계정을 안내한다(3단계). | 누구나 | 1 |
| `/register` | 회원가입 | 누구나 | 1 |
| `/` | 자원 목록 (종류 필터: 전체/회의실/장비) | 로그인 | 1 |
| `/resources/{id}?date=` | 하루 시간표. 날짜 선택(기본값은 오늘), 30분 칸 18개. 칸 상태는 빈 칸/예약됨/내 예약 | 로그인 | 1 |
| `/reserve?resourceId=&date=&start=` | 예약 만들기. 시간표에서 빈 칸을 누르면 값이 미리 채워진 채로 열린다. 종료 시각의 기본값은 시작 + 30분 | 로그인 | 1 |
| `/my` | 내 예약 목록과 취소 버튼 | 로그인 | 1 |
| `/admin/resources` | 자원 목록, 추가, 수정, 비활성화 | 관리자 | 2 |
| `/admin/reservations` | 날짜·자원 필터로 전체 예약 조회, 취소 | 관리자 | 2 |

- 로그인하지 않은 상태로 보호된 화면에 들어오면 `/login`으로 보낸다. 관리자가 아니면 관리자 메뉴를 숨기고, 주소로 직접 들어오면 "권한 없음"을 표시한다.

---

## 7. 오류 처리

### 서버
- 모든 오류 응답은 **ProblemDetails** 형식이다(`AddProblemDetails`).
  - 공통 필드: `status`, `title`, `detail`(한국어 안내 문구)
  - 확장 필드: `code` (4장과 5장의 코드)
- 입력 형식 오류(필수값 누락, 글자 수 초과)는 `[ApiController]`의 자동 400 응답(`ValidationProblemDetails`, 항목별 `errors`)을 그대로 쓴다.
- **예상할 수 있는 실패는 예외로 처리하지 않는다.** 서비스는 `Result` 값(성공 또는 `Error(code, message, status)`)을 돌려주고, Controller가 이것을 ProblemDetails 응답으로 바꾼다.
- 예상하지 못한 예외는 `UseExceptionHandler()` + `AddProblemDetails()`가 500 응답으로 바꾼다. 사용자에게는 일반 문구만 보여주고, 예외 내용은 `ILogger`로 로그에 남긴다(콘솔 출력, 배포 시 컨테이너 로그).
- 401과 403 응답도 ProblemDetails 형식이다. 쿠키 인증이 로그인 페이지로 리다이렉트하지 않고 상태 코드만 돌려주도록 설정한다.

### 화면
- API 호출은 `ApiClient` 하나로 모은다. 실패 응답을 ProblemDetails로 읽어서 `ApiResult`(성공 데이터 또는 오류 `code`/`detail`/`errors`)로 돌려준다.
- 예약 폼:
  - `EditForm` + `DataAnnotationsValidator`로 입력 형식을 확인한다.
  - 입력이 바뀔 때마다 `ReservationTimeRules`(R1~R3)로 즉시 안내한다.
  - 제출이 실패하면 서버의 `detail` 문구를 폼 위에 표시한다.
  - 전송하는 동안 제출 버튼을 비활성화한다.
- 401 응답을 받으면 인증 상태를 지우고 `/login`으로 보낸다.
- 네트워크 오류나 500 응답이면 화면 위쪽에 "잠시 후 다시 시도해 주세요" 안내를 띄운다.

---

## 8. 테스트

- 도구는 xUnit이고, 기본 `Assert`만 쓴다. 테스트 프로젝트는 `tests/Booking.Api.Tests` 하나다.

### 단위 테스트 (`Unit/`, 1단계)
`[Theory]` + `[InlineData]`로 여러 경우를 한 번에 확인한다.
- **R1~R3** (`ReservationTimeRules`)
  - 09:00 시작 ✅ / 08:30 시작 ❌ / 18:00 종료 ✅ / 18:30 종료 ❌
  - 10:15 시작 ❌ / 10:00:30 시작 ❌ / 시작과 종료가 같음 ❌ / 종료가 시작보다 이름 ❌
- **R7** (`ReservationOverlap.FindConflict`), 기존 예약이 10:00~11:00일 때
  - 10:00~11:00 (같음) ❌ / 09:30~10:30 (앞쪽 걸침) ❌ / 10:30~11:30 (뒤쪽 걸침) ❌ / 09:00~12:00 (감쌈) ❌ / 10:00~10:30 (안에 포함) ❌
  - 11:00~12:00 ✅ / 09:00~10:00 ✅ / 취소된 예약과 겹침 ✅
- **R4·R5** (`FakeTimeProvider`로 현재 시각 고정)
  - 현재가 오늘 17:00일 때: 오늘 16:30 시작 ❌ / 오늘 17:30 시작 ✅ / 오늘 + 30일 ✅ / 오늘 + 31일 ❌

### 통합 테스트 (`Integration/`, 2단계)
- `WebApplicationFactory<Program>`으로 API를 띄우고, **Testcontainers(`Testcontainers.MsSql`)**로 SQL Server 컨테이너를 실행한다. 연결 문자열은 `UseSetting`으로 넣는다.
- 테스트 클래스 묶음마다 DB를 새로 만들고 마이그레이션을 적용한다.
- 시나리오:
  1. 로그인 없이 `GET /api/resources` → 401
  2. 가입 → 로그인 → 예약 → 201
  3. 같은 시간대 재예약 → 409 `RESERVATION_OVERLAP`
  4. 다른 사용자의 예약 취소 → 403
  5. 일반 사용자가 `POST /api/resources` → 403
  6. 관리자가 다른 사용자의 예약 취소 → 204
  7. ⭐ **동시성:** 서로 다른 사용자 10명이 같은 자원, 같은 시간대에 동시에 예약 → **201은 정확히 1개, 나머지 9개는 409** (`RESERVATION_OVERLAP` 또는 `CONCURRENT_UPDATE`). DB에 유효한 예약이 1건만 남는다.
- EF Core InMemory 공급자는 쓰지 않는다. 트랜잭션을 지원하지 않고 실제 DB와 다르게 동작하기 때문이다.

### 보조 도구와 수동 확인
- `src/Booking.Api/Booking.Api.http` 파일에 주요 API 호출 예시를 둔다.
- README에 화면 수동 확인 체크리스트를 둔다(1단계 완료 조건의 흐름).

---

## 9. 실행과 배포

### 개발 환경
- 필요한 것: .NET 10 SDK, Docker Desktop, 편집기(Visual Studio Community 최신 버전 또는 VS Code + C# Dev Kit), Git, GitHub 계정
- SQL Server는 Docker 컨테이너(`mcr.microsoft.com/mssql/server`, Developer 에디션)로 띄운다. Api와 Client는 각각 `dotnet run`으로 실행한다.
- 비밀 값(연결 문자열의 비밀번호, 시드 관리자 비밀번호)은 `dotnet user-secrets`에 둔다. 저장소에는 비밀 값 없이 예시 설정만 커밋한다.

### DB 마이그레이션과 시드
- 앱이 시작될 때 `Database.MigrateAsync()`를 실행한 뒤 시드를 넣는다.
  - 역할: `Admin`
  - 관리자 계정: 설정값 `Seed:AdminEmail`, `Seed:AdminPassword`
  - 자원 5개: 회의실 A(6인), 회의실 B(10인), 대회의실(20인), 빔프로젝터, 노트북
- 시드는 이미 있는 데이터를 건너뛴다. 여러 번 실행해도 결과가 같다.
- 시작 시 마이그레이션은 혼자 만드는 데모에서 단순함을 택한 것이다. 실무에서는 배포 단계에서 따로 적용한다. 이 내용을 README에 적는다.
- EF Core SQL Server 연결에 실패 시 재시도(`EnableRetryOnFailure`)를 켠다. Azure SQL이 일시 정지 상태에서 깨어날 때 첫 연결이 실패하는 상황에 대비한다.

### 배포용 이미지 (주소 하나로 합침)
- 다른 도메인에서 쿠키를 쓰면 Safari처럼 제3자 쿠키를 막는 브라우저에서 로그인이 실패할 수 있다. 그래서 배포할 때는 **API가 Client 빌드 결과(정적 파일)도 함께 제공한다.**
  - `/api/*`와 `/health`는 API가 처리하고, 나머지 경로는 `index.html`로 fallback된다.
- 멀티 스테이지 Dockerfile 하나로 Client와 Api를 빌드하고 게시해서 `app` 이미지를 만든다. 컨테이너는 8080 포트로 받는다.
- 코드는 Client와 Api로 계속 분리되어 있다. 합치는 것은 배포 산출물뿐이다.

### `docker compose`
- `db`: SQL Server 컨테이너. 데이터는 이름 있는 볼륨에 저장한다.
- `app`: 배포용 이미지. `db`가 준비된 뒤 시작한다.
- `.env.example`을 복사해서 `.env`로 비밀번호를 설정한 뒤 `docker compose up` → http://localhost:8080

### CI/CD (GitHub Actions)
- `ci.yml`: push와 PR마다 실행한다. `dotnet build`와 `dotnet test`(통합 테스트 포함, Linux 실행 환경의 Docker 사용)를 돌린다.
- `deploy.yml`: main에 push되면 실행한다.
  1. 이미지를 빌드해서 GitHub Container Registry(`ghcr.io`, 공개 이미지)에 올린다.
  2. Azure에 OIDC 방식으로 로그인한다(저장소에 Azure 비밀번호를 두지 않음).
  3. Container App을 새 이미지로 업데이트한다.

### Azure 구성
- **Azure Container Apps** (Consumption 플랜)
  - 최소 레플리카 0, 최대 1. 외부 인그레스, 대상 포트 8080
  - 비밀 값은 Container Apps secrets → 환경 변수(`ConnectionStrings__Default`, `Seed__AdminPassword`, `Demo__UserPassword`, `Demo__AdminPassword`)로 넣는다.
- **Azure SQL Database 무료 제공분**
  - 무료 한도를 다 쓰면 "다음 달까지 자동 일시 정지" 옵션을 쓴다(초과 과금 없음).
- 무료 범위(2026-12-05 확인):
  - Container Apps: 구독마다 매월 vCPU 180,000초, 360,000 GiB·초, 요청 200만 건
  - Azure SQL: DB마다 매월 vCore 100,000초, 데이터 32GB
- **3단계를 시작할 때 다시 확인할 것:**
  - Azure 가입 방식(무료 계정 또는 학생 계정)
  - 위 무료 한도가 그대로인지
  - Container Apps 환경의 로그 저장소(Log Analytics) 과금 여부 → 과금되면 로그 대상을 바꾼다
  - Container Apps가 `ghcr.io` 공개 이미지를 받아올 수 있는지

### 데모 모드 (`Demo:Enabled=true`, 배포 환경에서만)
- 로그인 화면에 데모 계정 2개(일반/관리자)의 이메일과 비밀번호를 표시한다. 비밀번호는 설정값에서 읽는다.
- **앱이 시작될 때 데모 데이터를 초기화한다.**
  1. 모든 예약 삭제
  2. 모든 자원 삭제 후 시드 자원 5개 다시 생성
  3. 데모 계정 비밀번호를 설정값으로 재설정
  4. 오늘부터 3일 동안의 샘플 예약 생성
- Container Apps는 접속이 없으면 0개로 줄었다가 다시 켜진다. 그래서 오래 쓰지 않으면 다음 접속 때 초기 상태가 된다.
- 자원은 삭제 기능이 없고 비활성화만 할 수 있다. 공개 관리자 계정으로도 데이터를 크게 망가뜨릴 수 없다.

---

## 10. 설계 결정 기록 (면접 대비)

| 결정 | 이유 | 고려한 대안 |
|---|---|---|
| API와 Blazor WebAssembly 분리 | REST API 설계와 프론트/백 분리 구조를 보여준다 | Blazor Web App 단일 앱(가장 단순), MVC + Blazor 혼합 |
| Shared 프로젝트로 DTO와 규칙 공유 | 화면과 서버가 같은 타입과 규칙을 써서 불일치를 컴파일 단계에서 막는다 | 양쪽에 따로 정의 |
| Identity 쿠키 인증 | 공식 예제가 있고, 토큰을 localStorage에 두는 것보다 안전하다 | JWT bearer 토큰 |
| 배포 시 주소 하나로 합침 | 제3자 쿠키 차단 문제와 CORS 설정을 없앤다 | 별도 도메인 + SameSite=None, 사용자 정의 도메인 구매 |
| `DateOnly` + `TimeOnly` 저장 | 시간대 변환이 없고, 자정을 넘는 예약을 타입 단계에서 막는다 | `DateTime`/`DateTimeOffset` UTC 저장 |
| 낙관적 동시성(자원 버전 Guid) | EF Core 기본 기능만으로 동시 중복 예약을 막는다 | 비관적 잠금, 칸 테이블 + 고유 인덱스 |
| 예상 가능한 실패는 Result 값으로 처리 | 흐름이 코드에 드러나고 테스트하기 쉽다 | 사용자 정의 예외 + 예외 처리기 |
| 통합 테스트에 실제 SQL Server(Testcontainers) 사용 | 트랜잭션과 동시성 동작을 실제로 검증한다 | EF Core InMemory, SQLite |
| Azure Container Apps + Azure SQL 무료 제공분 | .NET과 함께 많이 쓰는 클라우드이고, 무료로 데모를 운영할 수 있다 | VM + docker compose(유료), 로컬 실행만 |

---

## 11. 알려진 한계 (README에도 기재)

- 한 시간대(한국 시간)만 지원한다. 여러 시간대를 지원하려면 UTC로 저장해야 한다.
- 이메일 인증, 비밀번호 찾기, 알림이 없다.
- 무료 구성이라 한동안 접속이 없으면 첫 접속이 느리다(앱과 DB가 깨어나는 시간).
- 데모 데이터는 앱이 다시 시작될 때 초기화된다.
- 화면 컴포넌트 자동 테스트와 E2E 테스트가 없다(규칙 로직은 Shared와 서버 테스트로 확인).
- 반복 예약과 승인 절차가 없다.
