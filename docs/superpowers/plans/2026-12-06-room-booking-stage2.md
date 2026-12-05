# 회의실·장비 예약 웹앱 2단계 (관리자 기능과 테스트 보강) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리자가 자원을 추가·수정·비활성화하고 전체 예약을 조회·취소할 수 있으며, 실제 API와 실제 SQL Server로 도는 통합 테스트(동시성 포함)가 모두 통과하는 상태를 만든다.

**Architecture:** 역할은 Identity의 `Admin` 하나이고, 첫 관리자 계정은 앱 시작 시 설정값(`Seed:AdminEmail`, `Seed:AdminPassword`)으로 시드한다. 관리자 API는 `[Authorize(Roles = AppRoles.Admin)]`로 막고, 자원 수정은 새 `ResourceService`가 예약 생성과 같은 `ReservationVersion` 낙관적 동시성으로 저장한다. 통합 테스트는 `WebApplicationFactory<Program>` + `Testcontainers.MsSql`로, 테스트 묶음(collection) 하나에 SQL Server 컨테이너와 DB 하나를 쓴다.

**Tech Stack:** 1단계와 같음(.NET 10, ASP.NET Core Web API, Blazor WebAssembly, EF Core 10 + SQL Server, Identity, xUnit 2.9) + `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.MsSql`

**Spec:** `docs/superpowers/specs/2026-12-05-room-booking-design.md` (이 계획은 스펙 "2단계: 관리자 기능과 테스트 보강"만 다룬다. `/health`, Docker 이미지, CI, Azure 배포, 데모 모드는 3단계 계획에서 다룬다.)

## Global Constraints

- 1단계 계획(`docs/superpowers/plans/2026-12-05-room-booking-stage1.md`)의 Global Constraints가 그대로 적용된다. 특히: `net10.0`, Microsoft 패키지는 `Version="10.0.*"`, 현재 시각은 `TimeProvider` + 고정 오프셋 +09:00, 오류는 ProblemDetails + 확장 필드 `code`, 사용자 문구는 모두 한국어, 비밀 값은 `dotnet user-secrets`에만, EF Core InMemory·SQLite 금지.
- 새 패키지 버전: `Microsoft.AspNetCore.Mvc.Testing` `Version="10.0.*"`, `Testcontainers.MsSql` `Version="4.*"`. `dotnet add package`는 쓰지 않고 `.csproj`에 직접 적는다.
- 역할은 `Admin` 하나(`AppRoles.Admin`)다. 회원가입 때 역할을 붙이지 않는다.
- 자원은 삭제하지 않는다. 삭제 API를 만들지 않고 비활성화(`IsActive = false`)만 한다.
- 관리자 예외는 R8의 "본인 예약" 조건 하나뿐이다. 관리자도 이미 취소된 예약(409 `ALREADY_CANCELLED`)과 이미 시작된 예약(409 `ALREADY_STARTED`)은 취소할 수 없다.
- 예약자 이메일은 `GET /api/admin/reservations` 응답에만 넣는다. 일반 사용자용 응답(시간표 등)에는 여전히 다른 사람의 예약자 정보를 넣지 않는다.
- 통합 테스트의 환경 이름은 `Testing`이다(user-secrets와 `appsettings.Development.json`을 읽지 않는다). 연결 문자열과 시드 관리자 값은 `UseSetting`으로 넣는다.
- 통합 테스트는 Docker Desktop이 켜져 있어야 한다. SQL Server 이미지는 개발용 컨테이너와 같은 `mcr.microsoft.com/mssql/server:2022-latest`를 쓴다. 단위 테스트만 돌릴 때는 `dotnet test --filter "FullyQualifiedName~.Unit."`.
- 개발 PC의 관리자 비밀번호는 user-secrets에만 두고, 채팅·로그·커밋에 출력하지 않는다. (`dotnet user-secrets set`은 저장한 값을 화면에 출력하므로 결과를 `/dev/null`로 버린다.)
- 커밋 메시지는 `git commit -m "<요약>" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"` 형식이다. 저장소의 커밋 이메일(저장소 로컬 설정, GitHub noreply)은 바꾸지 않는다. `CLAUDE.md`와 `.claude/`는 커밋하지 않는다.
- 명령은 저장소 루트(`C:\project\Cproject`)의 Git Bash 기준이다. `dotnet`이 없으면 `export PATH="/c/Program Files/dotnet:$PATH"`.

## Review Focus

1. **자원 비활성화와 예약 생성이 거의 동시에 저장됨:** 비활성화가 먼저 저장됐다면 그 뒤에 저장되려던 예약은 409 `RESOURCE_INACTIVE`가 되어야 한다(비활성 자원에 새 예약이 생기면 안 된다). 그래서 자원 수정도 `ReservationVersion`을 바꾼다. → Task 5 `DeactivateResource_ChangesVersion_AndRejectsNewReservations`
2. **앞뒤 공백이나 대소문자만 다른 자원 이름**(`"  room x  "`와 `"Room X"`): 고유 인덱스 예외로 500이 나면 안 되고 409 `DUPLICATE_RESOURCE_NAME`이어야 한다. → Task 5 `CreateResource_DuplicateName_IgnoringCaseAndSpaces_Returns409`
3. **이름은 그대로 두고 위치만 수정하거나 비활성화 버튼을 누름:** 자기 자신과 이름이 같다는 이유로 409가 나면 안 된다. → Task 5 `UpdateResource_KeepSameName_Returns200`
4. **관리자가 아닌 사용자가 관리자 기능에 접근**(`includeInactive=true`, `/api/admin/reservations`, `/admin/*` 주소 직접 입력): 활성 자원만 보이고, API는 403, 화면은 "권한이 없습니다."를 보여야 한다. → Task 5 `GetResources_IncludeInactive_OnlyForAdmin`, Task 6 `AdminReservations_AsNormalUser_Returns403`, Task 7·8 브라우저 확인 항목
5. **자원 종류를 회의실 ↔ 장비로 바꾸며 수정:** 장비로 바꾸면 수용 인원이 비워져야 하고(화면에서 숨긴 값 때문에 저장이 막히면 안 된다), 회의실로 바꾸면 1~100명을 요구해야 한다. → Task 1 `Capacity_DependsOnType`, Task 7 브라우저 확인 항목

---

## 파일 구조

```
src/Booking.Shared/
  AppRoles.cs                      (새) 역할 이름 상수
  ErrorCodes.cs, ErrorMessages.cs  (수정) DUPLICATE_RESOURCE_NAME, 새 문구
  Dtos/ResourceDtos.cs             (수정) ResourceRequest (추가·수정 요청 + 검증)
  Dtos/ReservationDtos.cs          (수정) AdminReservationDto
src/Booking.Api/
  Program.cs                       (수정) ResourceService 등록
  Data/SeedData.cs                 (수정) Admin 역할과 첫 관리자 계정
  Data/Resource.cs                 (수정) ToDto()
  Domain/ReservationCancelRules.cs (새) R8 (관리자 예외 포함), 순수 함수
  Services/ResourceService.cs      (새) 자원 추가·수정 (이름 중복, 버전 충돌 재시도)
  Services/ReservationService.cs   (수정) CancelAsync(isAdmin), GetForAdminAsync
  Controllers/ResourcesController.cs          (수정) includeInactive, POST, PUT
  Controllers/ReservationsController.cs       (수정) 취소에 관리자 여부 전달
  Controllers/AdminReservationsController.cs  (새) GET /api/admin/reservations
  Booking.Api.http                 (수정) 관리자 API 예시
src/Booking.Client/
  Services/ApiClient.cs            (수정) 자원 추가·수정, 비활성 포함 목록, 전체 예약
  Layout/NavMenu.razor             (수정) 관리자 메뉴
  Pages/Admin/AdminResources.razor     (새) /admin/resources
  Pages/Admin/AdminReservations.razor  (새) /admin/reservations
tests/Booking.Api.Tests/
  Booking.Api.Tests.csproj         (수정) Web SDK, Mvc.Testing, Testcontainers.MsSql
  Unit/ResourceRequestValidationTests.cs, Unit/ReservationCancelRulesTests.cs   (새)
  Integration/BookingApiFactory.cs, IntegrationCollection.cs, IntegrationTestBase.cs  (새) 기반
  Integration/ReservationApiTests.cs, ConcurrencyTests.cs,
  Integration/ResourceAdminApiTests.cs, AdminReservationApiTests.cs               (새) 시나리오
README.md                          (수정)
```

---

### Task 1: Shared — 역할 이름, 자원 요청 검증, 관리자용 예약 DTO

**Files:**
- Create: `src/Booking.Shared/AppRoles.cs`
- Modify: `src/Booking.Shared/ErrorCodes.cs`, `src/Booking.Shared/ErrorMessages.cs`, `src/Booking.Shared/Dtos/ResourceDtos.cs`, `src/Booking.Shared/Dtos/ReservationDtos.cs`
- Test: `tests/Booking.Api.Tests/Unit/ResourceRequestValidationTests.cs`

**Interfaces:**
- Produces:
  - `public static class AppRoles { public const string Admin = "Admin"; }`
  - `public sealed class ResourceRequest : IValidatableObject` — 속성 `string Name = ""`, `ResourceType Type`, `int? Capacity`, `string? Location`, `bool IsActive = true`. 화면 폼이 값을 바꾸므로 record가 아닌 class다(`CreateReservationRequest`와 같은 이유).
  - `public sealed record AdminReservationDto(int Id, int ResourceId, string ResourceName, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string Purpose, string UserEmail, bool IsCancelled);`
  - `ErrorCodes.DuplicateResourceName = "DUPLICATE_RESOURCE_NAME"`, `ErrorMessages.DuplicateResourceName`, `ErrorMessages.DateRequired`

**검증 규칙과 문구** (검증 실패 항목 이름은 속성 이름 그대로):

| 대상 | 규칙 | 문구 |
|---|---|---|
| `Name` | `[Required]` (공백만 있어도 실패) | 이름을 입력해 주세요. |
| `Name` | `[StringLength(100)]` | 이름은 100자 이하로 입력해 주세요. |
| `Type` | `[EnumDataType(typeof(ResourceType))]` (0 같은 정의되지 않은 값 거절) | 종류를 선택해 주세요. |
| `Capacity` | `Validate()`: 회의실이면 1~100 필수 | 회의실은 수용 인원을 1~100명으로 입력해 주세요. |
| `Capacity` | `Validate()`: 장비이면 `null`이어야 함 | 장비는 수용 인원을 비워 두세요. |
| `Location` | `[StringLength(100)]` | 위치는 100자 이하로 입력해 주세요. |
| `ErrorMessages.DuplicateResourceName` | | 같은 이름의 자원이 이미 있습니다. |
| `ErrorMessages.DateRequired` | | 날짜를 선택해 주세요. |

- [ ] **Step 0: 작업 브랜치** — `git switch -c stage2`

- [ ] **Step 1: 실패하는 테스트 작성** — `Unit/ResourceRequestValidationTests.cs`. 검증은 `Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true)`로 한다(서버 `[ApiController]`, 화면 `DataAnnotationsValidator`와 같은 규칙).

```csharp
[Theory]
[InlineData(ResourceType.MeetingRoom, 1, true)]
[InlineData(ResourceType.MeetingRoom, 100, true)]
[InlineData(ResourceType.MeetingRoom, null, false)]
[InlineData(ResourceType.MeetingRoom, 0, false)]
[InlineData(ResourceType.MeetingRoom, 101, false)]
[InlineData(ResourceType.Equipment, null, true)]
[InlineData(ResourceType.Equipment, 5, false)]
public void Capacity_DependsOnType(ResourceType type, int? capacity, bool valid)
// Name = "회의실 X"로 검증 → 오류 0개이면 valid. invalid이면 오류는 1개이고 MemberNames에 "Capacity"
```

  - `Name_Blank_IsInvalid` (`[InlineData("")]`, `[InlineData("   ")]`): 오류 1개, 항목 `Name`, 문구 "이름을 입력해 주세요."
  - `Name_Over100_IsInvalid`: `new string('가', 101)` → 항목 `Name`
  - `Type_Undefined_IsInvalid`: `Type = 0` → 항목 `Type`, 문구 "종류를 선택해 주세요."
  - `Location_Over100_IsInvalid`: 회의실(수용 6) + 101자 위치 → 항목 `Location`

- [ ] **Step 2: 실패 확인**

Run: `dotnet test --filter "FullyQualifiedName~ResourceRequestValidationTests"`
Expected: 빌드 실패 (`ResourceRequest`가 없음)

- [ ] **Step 3: 구현** — 위 Interfaces와 표대로 `AppRoles`, `ResourceRequest`, `AdminReservationDto`, 오류 코드·문구를 추가한다. `Validate()`는 표의 두 `Capacity` 규칙만 확인하고, 결과의 항목 이름은 `nameof(Capacity)`다.

- [ ] **Step 4: 통과 확인**

Run: `dotnet test --filter "FullyQualifiedName~.Unit."`
Expected: 44개 Passed (기존 32 + 새 12)

- [ ] **Step 5: Commit** — `git add -A src/Booking.Shared tests/Booking.Api.Tests/Unit && git commit -m "feat(shared): add admin role name, resource request validation, admin reservation dto" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 2: Api — Admin 역할과 첫 관리자 시드

**Files:**
- Modify: `src/Booking.Api/Data/SeedData.cs`
- 개발 PC 설정: `Booking.Api`의 user-secrets (저장소에 들어가지 않음)

**Interfaces:**
- Consumes: `AppRoles.Admin`
- Produces: 앱이 시작될 때 `Admin` 역할이 항상 있다. `Seed:AdminEmail`과 `Seed:AdminPassword`가 둘 다 있으면 그 계정(`UserName = Email = Seed:AdminEmail`, `MapIdentityApi` 로그인이 이메일을 사용자 이름으로 쓰기 때문)이 있고 `Admin` 역할을 가진다. 그 계정으로 로그인하면 `/api/auth/me`의 `roles`가 `["Admin"]`이다. (Task 4의 테스트 기반이 이 동작에 기댄다.)

- [ ] **Step 1: 시드 구현** — `SeedData.InitializeAsync`의 자원 시드 뒤에 `private static Task SeedAdminAsync(IServiceProvider services)`를 호출한다(같은 scope의 `ServiceProvider`).
  - `RoleManager<IdentityRole>`로 `Admin` 역할이 없으면 만든다.
  - `IConfiguration`에서 `Seed:AdminEmail`, `Seed:AdminPassword`를 읽는다. 둘 중 하나라도 비어 있으면 `ILogger`(카테고리 `"SeedData"`)로 경고 "Seed:AdminEmail 또는 Seed:AdminPassword 설정이 없어 관리자 계정을 만들지 않았습니다."를 남기고 끝낸다.
  - `UserManager<IdentityUser>.FindByEmailAsync`로 찾고, 없으면 `CreateAsync(user, password)`로 만든다. **이미 있는 계정의 비밀번호는 바꾸지 않는다.** 역할이 없으면 `AddToRoleAsync`.
  - `IdentityResult`가 실패하면 `InvalidOperationException("관리자 계정을 만들지 못했습니다: " + 오류 Description들을 공백으로 이어 붙인 값)`을 던진다(설정 실수를 시작 시점에 바로 알 수 있게).

- [ ] **Step 2: 빌드** — Run: `dotnet build` / Expected: 경고 0개, 오류 0개

- [ ] **Step 3: 개발 PC의 관리자 설정** — 비밀번호는 무작위로 만들고 화면에 출력하지 않는다. 사용자는 `dotnet user-secrets list --project src/Booking.Api`로 직접 확인할 수 있다.

```bash
dotnet user-secrets set "Seed:AdminEmail" "admin@test.local" --project src/Booking.Api
pw="$(openssl rand -base64 18)Aa1!"   # Identity 기본 정책(대문자·소문자·숫자·특수문자) 충족
dotnet user-secrets set "Seed:AdminPassword" "$pw" --project src/Booking.Api > /dev/null
unset pw
```

- [ ] **Step 4: 동작 확인** — Docker Desktop이 꺼져 있으면 사용자에게 켜 달라고 요청한 뒤 `docker start booking-sql`. API를 백그라운드로 실행(`dotnet run --project src/Booking.Api --launch-profile https`)하고:
  - 비밀번호를 user-secrets에서 읽어(`dotnet user-secrets list ... | sed -n 's/^Seed:AdminPassword = //p'`) 임시 폴더의 UTF-8 JSON 파일로 만들고 `curl -sk -c <쿠키 파일> --data-binary @<파일> -H "Content-Type: application/json" "https://localhost:7119/api/auth/login?useCookies=true"` → 200. 확인 후 JSON 파일은 지운다.
  - `curl -sk -b <쿠키 파일> https://localhost:7119/api/auth/me` → `{"email":"admin@test.local","roles":["Admin"]}`
  - `user1@test.local`로 로그인한 `me` → `"roles":[]`
  - API를 한 번 더 재시작해도 시작 오류가 없다(시드가 여러 번 실행돼도 결과가 같음).

- [ ] **Step 5: Commit** — `git add src/Booking.Api/Data/SeedData.cs && git commit -m "feat(api): seed admin role and first admin account from settings" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 3: Api — 취소 규칙(R8)에 관리자 예외 추가

**Files:**
- Create: `src/Booking.Api/Domain/ReservationCancelRules.cs`
- Modify: `src/Booking.Api/Services/ReservationService.cs` (`CancelAsync`), `src/Booking.Api/Controllers/ReservationsController.cs` (`Cancel`)
- Test: `tests/Booking.Api.Tests/Unit/ReservationCancelRulesTests.cs`

**Interfaces:**
- Consumes: `ApiError`, `ErrorCodes`, `ErrorMessages`(기존 `NotOwner`, `AlreadyCancelled`, `AlreadyStarted`), `AppRoles.Admin`
- Produces:
  - `public static class ReservationCancelRules { public static ApiError? Check(Reservation reservation, string userId, bool isAdmin, DateTime nowKst); }` — 확인 순서: ① 본인도 관리자도 아니면 403 `FORBIDDEN` ② 이미 취소됨 409 `ALREADY_CANCELLED` ③ `Date.ToDateTime(StartTime) <= nowKst`이면 409 `ALREADY_STARTED` ④ 통과하면 `null`
  - `ReservationService.CancelAsync(int reservationId, string userId, bool isAdmin, CancellationToken ct) : Task<Result>` — 예약이 없으면 404 `NOT_FOUND`(규칙보다 먼저), 그다음 `ReservationCancelRules.Check(..., KoreanTime.Now(time))`, 통과하면 `CancelledAt = time.GetUtcNow()` 저장(버전은 바꾸지 않음 — 1단계와 같음)
  - `ReservationsController.Cancel`은 `User.IsInRole(AppRoles.Admin)`을 넘긴다.

- [ ] **Step 1: 실패하는 테스트 작성** — 기준: 예약 소유자 `"owner"`, 날짜 2026-12-10, 10:00~11:00, `nowKst = 2026-12-10 09:00`
  - `Owner_BeforeStart_Allowed`: `Check(r, "owner", false, now)` → `null`
  - `OtherUser_Forbidden`: `Check(r, "other", false, now)` → Status 403, Code `FORBIDDEN`
  - `Admin_OtherUsersReservation_Allowed`: `Check(r, "admin", true, now)` → `null`
  - `Admin_AlreadyCancelled_Conflict`: `CancelledAt` 있음, 관리자 → 409 `ALREADY_CANCELLED`
  - `Admin_AtOrAfterStart_AlreadyStarted` (`[InlineData(10, 0)]`, `[InlineData(10, 30)]`): 현재 시각이 그 시각일 때 관리자 → 409 `ALREADY_STARTED`
  - `OtherUser_CancelledReservation_ForbiddenFirst`: 취소된 남의 예약, 관리자 아님 → 403 (권한 확인이 먼저)

- [ ] **Step 2: 실패 확인** — Run: `dotnet test --filter "FullyQualifiedName~ReservationCancelRulesTests"` / Expected: 빌드 실패 (`ReservationCancelRules`가 없음)

- [ ] **Step 3: 구현** — 위 Interfaces대로. `CancelAsync`에 있던 세 조건은 `ReservationCancelRules`로 옮기고, 서비스 요약 주석을 "본인 예약(관리자는 모든 예약)을 시작 전까지만 취소한다"로 고친다.

- [ ] **Step 4: 통과 확인** — Run: `dotnet test --filter "FullyQualifiedName~.Unit."` / Expected: 51개 Passed

- [ ] **Step 5: Commit** — `git add -A src/Booking.Api tests/Booking.Api.Tests/Unit && git commit -m "feat(api): let admins cancel other users' reservations (R8)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 4: 통합 테스트 기반과 예약 시나리오 (스펙 시나리오 1·2·3·4·6·7)

**Files:**
- Modify: `tests/Booking.Api.Tests/Booking.Api.Tests.csproj`
- Create: `tests/Booking.Api.Tests/Integration/BookingApiFactory.cs`, `IntegrationCollection.cs`, `IntegrationTestBase.cs`, `ReservationApiTests.cs`, `ConcurrencyTests.cs`

**Interfaces:**
- Consumes: Task 2(설정값으로 관리자 시드), Task 3(관리자 취소). `Program`은 .NET 10이 `public partial class Program`을 자동으로 만들어 주므로 Api 코드는 바꾸지 않는다.
- Produces (Task 5·6이 쓴다):
  - `public sealed class BookingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime` — `public const string AdminEmail = "admin@test.local";`, `public const string Password = "Test1234!";`(관리자와 테스트 사용자 공통, 테스트 전용 값)
  - `[CollectionDefinition(Name)] public class IntegrationCollection : ICollectionFixture<BookingApiFactory> { public const string Name = "Integration"; }` — 통합 테스트 클래스는 모두 `[Collection(IntegrationCollection.Name)]`을 붙인다. 묶음 하나 = 컨테이너 하나 = DB 하나이고, 묶음 안의 테스트는 차례로 실행된다.
  - `public abstract class IntegrationTestBase(BookingApiFactory factory)`:
    - `protected BookingApiFactory Factory { get; }`
    - `protected HttpClient CreateClient()` — `BaseAddress = https://localhost`(HTTPS 리다이렉트를 피함), 쿠키 유지(기본값). 클라이언트 하나 = 로그인 세션 하나
    - `protected static string NewEmail()` — `user-{Guid:N}@test.local`
    - `protected Task<HttpClient> RegisterAndLoginAsync(string? email = null)` — 가입(`api/auth/register`) 후 `api/auth/login?useCookies=true`, 둘 다 성공을 단언하고 클라이언트를 돌려준다
    - `protected Task<HttpClient> LoginAsAdminAsync()`
    - `protected Task<int> AddResourceAsync(bool isActive = true)` — DB에 직접 회의실(이름 `테스트 회의실 {Guid:N}`, 수용 6, 새 `ReservationVersion`)을 넣고 Id를 돌려준다. 테스트마다 자기 자원을 써서 서로 간섭하지 않는다.
    - `protected static DateOnly Tomorrow => KoreanTime.Today(TimeProvider.System).AddDays(1);`
    - `protected static CreateReservationRequest NewReservation(int resourceId, int startHour = 10)` — 내일 `startHour:00`~`startHour+1:00`, 목적 "통합 테스트"
    - `protected static Task<string?> ReadCodeAsync(HttpResponseMessage response)` — ProblemDetails 본문의 `code`
    - `protected Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)` — `Factory.Services`의 새 scope에서 `AppDbContext`로 조회

- [ ] **Step 1: 테스트 프로젝트 설정** — `Booking.Api.Tests.csproj`의 SDK를 `Microsoft.NET.Sdk.Web`으로 바꾸고(공식 통합 테스트 문서의 요구 사항), `Microsoft.AspNetCore.Mvc.Testing` `10.0.*`, `Testcontainers.MsSql` `4.*`를 추가한다.
  Run: `dotnet build` / Expected: 경고 0개, 오류 0개

- [ ] **Step 2: 테스트 기반 작성** — `IntegrationCollection`, `IntegrationTestBase`(위 Interfaces), 그리고 팩토리:

```csharp
public sealed class BookingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";
    public const string Password = "Test1234!";

    private readonly MsSqlContainer sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    // 테스트 묶음이 시작될 때 컨테이너를 띄우고, 끝나면 지운다.
    public Task InitializeAsync() => sql.StartAsync();
    public new Task DisposeAsync() => sql.DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // 컨테이너 기본 DB(master) 대신 테스트용 DB를 쓴다. 앱 시작 시 MigrateAsync가 DB를 만들고 시드를 넣는다.
        var connectionString = new SqlConnectionStringBuilder(sql.GetConnectionString()) { InitialCatalog = "BookingTests" }.ConnectionString;

        builder.UseEnvironment("Testing"); // user-secrets와 개발용 설정(CORS 등)을 읽지 않는다.
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
    }
}
```

  `UseSetting` 값은 `WebApplicationFactory`가 앱 시작 인수(`args`)로 넘기므로 `appsettings.json`의 빈 연결 문자열보다 우선한다. `xunit` v2는 컬렉션 픽스처의 `IAsyncLifetime.DisposeAsync`와 `IDisposable.Dispose`를 둘 다 호출하므로 호스트도 함께 정리된다.

- [ ] **Step 3: 시나리오 테스트 작성** — `ReservationApiTests`:
  - `GetResources_WithoutLogin_Returns401` (시나리오 1): 로그인하지 않은 클라이언트로 `GET api/resources` → 401
  - `RegisterLoginReserve_Returns201` (시나리오 2): `RegisterAndLoginAsync()` → `POST api/reservations` → 201, 본문 `ReservationDto`의 `ResourceId`가 같고 `StartTime == 10:00`, `IsCancelled == false`
  - `SameSlot_Returns409Overlap` (시나리오 3): 사용자 A가 201을 받은 뒤 사용자 B가 같은 요청 → 409, `code == RESERVATION_OVERLAP`
  - `CancelOthersReservation_Returns403` (시나리오 4): A의 예약을 B가 `POST api/reservations/{id}/cancel` → 403, `code == FORBIDDEN`, DB의 `CancelledAt`은 여전히 `null`
  - `AdminCancelsOthersReservation_Returns204` (시나리오 6): A의 예약을 관리자가 취소 → 204, DB의 `CancelledAt`이 `null`이 아님

  `ConcurrencyTests.TenUsersSameSlot_ExactlyOneCreated` (시나리오 7). 가입·로그인은 경쟁 전에 미리 끝낸다:

```csharp
var resourceId = await AddResourceAsync();
var users = new List<HttpClient>();
for (var i = 0; i < 10; i++)
    users.Add(await RegisterAndLoginAsync());

var request = NewReservation(resourceId);
var responses = await Task.WhenAll(users.Select(u => u.PostAsJsonAsync("api/reservations", request)));

Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
var failures = responses.Where(r => r.StatusCode != HttpStatusCode.Created).ToList();
Assert.Equal(9, failures.Count);
foreach (var failure in failures)
{
    Assert.Equal(HttpStatusCode.Conflict, failure.StatusCode);
    Assert.Contains(await ReadCodeAsync(failure), new[] { ErrorCodes.ReservationOverlap, ErrorCodes.ConcurrentUpdate });
}
Assert.Equal(1, await QueryDbAsync(db => db.Reservations.CountAsync(r => r.ResourceId == resourceId && r.CancelledAt == null)));
```

- [ ] **Step 4: 실행** — Docker Desktop이 켜져 있는지 확인한다(꺼져 있으면 사용자에게 요청). 처음 실행할 때 Testcontainers가 작은 정리용 이미지(`testcontainers/ryuk`)를 받는다.
  Run: `dotnet test --filter "FullyQualifiedName~.Integration."`
  Expected: 6개 Passed. 이 테스트들은 이미 만든 기능을 확인하므로 처음부터 통과해야 한다. 실패하면 기능보다 테스트 기반(연결 문자열, 쿠키, 시드)을 먼저 의심한다.

- [ ] **Step 5: 전체 테스트** — Run: `dotnet test` / Expected: 57개 Passed (단위 51 + 통합 6)

- [ ] **Step 6: Commit** — `git add -A tests/Booking.Api.Tests && git commit -m "test: add integration tests with Testcontainers SQL Server (incl. concurrency)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 5: Api — 자원 추가·수정·비활성화 (관리자)

**Files:**
- Create: `src/Booking.Api/Services/ResourceService.cs`
- Modify: `src/Booking.Api/Data/Resource.cs`, `src/Booking.Api/Controllers/ResourcesController.cs`, `src/Booking.Api/Program.cs`
- Test: `tests/Booking.Api.Tests/Integration/ResourceAdminApiTests.cs`

**Interfaces:**
- Consumes: `ResourceRequest`, `AppRoles.Admin`, `ErrorCodes.DuplicateResourceName`, `IntegrationTestBase`
- Produces:
  - `Resource.ToDto() : ResourceDto` — `ResourcesController`의 private `ToDto`를 대신한다.
  - `public class ResourceService(AppDbContext db)` (scoped 등록):
    - `Task<Result<ResourceDto>> CreateAsync(ResourceRequest request, CancellationToken ct)`
    - `Task<Result<ResourceDto>> UpdateAsync(int id, ResourceRequest request, CancellationToken ct)`
  - `POST /api/resources` → 201 + `ResourceDto`, `PUT /api/resources/{id:int}` → 200 + `ResourceDto`. 둘 다 `[Authorize(Roles = AppRoles.Admin)]`
  - `GET /api/resources?type=&includeInactive=` — `[FromQuery] bool includeInactive = false`. 비활성 자원은 `includeInactive && User.IsInRole(AppRoles.Admin)`일 때만 포함한다. 일반 사용자에게는 403이 아니라 활성 자원만 돌려준다(스펙 5장).

**규칙:**
- 저장 전에 `Name`, `Location`의 앞뒤 공백을 없애고, 빈 `Location`은 `null`로 저장한다.
- 확인 순서: 입력 형식(자동 400) → 수정 대상이 없으면 404 `NOT_FOUND`(`ErrorMessages.ResourceNotFound`) → 이름 중복 409 `DUPLICATE_RESOURCE_NAME`.
- 이름 중복은 `db.Resources.AnyAsync(r => r.Name == name && r.Id != id)`로 확인한다(추가는 `id` 조건 없음). SQL Server 기본 정렬은 대소문자를 구분하지 않으므로 `"Room X"`와 `"room x"`도 중복이고, 고유 인덱스와 같은 기준이다.
- 추가: 새 `ReservationVersion`을 넣고 `IsActive`는 요청값을 쓴다.
- 수정: 값을 덮어쓰고 **`ReservationVersion = Guid.NewGuid()`도 바꾼다.** 비활성화와 동시에 저장되던 예약 생성은 버전 충돌로 처음부터 다시 확인되어 409 `RESOURCE_INACTIVE`가 된다. `DbUpdateConcurrencyException`이면(그 사이 예약이 저장됨) `ChangeTracker.Clear()` 후 처음부터 다시 한다. `ReservationService.CreateAsync`와 같은 모양으로 총 3번 시도하고, 모두 충돌하면 409 `CONCURRENT_UPDATE`.

- [ ] **Step 1: 실패하는 테스트 작성** — `ResourceAdminApiTests` (요청 이름은 `"Room {Guid:N}"`처럼 테스트마다 고유하게):
  - `CreateResource_AsNormalUser_Returns403` (시나리오 5): 일반 사용자가 올바른 요청으로 `POST api/resources` → 403
  - `CreateResource_AsAdmin_Returns201`: 회의실, 수용 8, 위치 "4층" → 201, 본문 `Id > 0`, `IsActive == true`, 같은 이름
  - `CreateResource_MeetingRoomWithoutCapacity_Returns400`: → 400, 본문 `errors`에 `Capacity`
  - `CreateResource_DuplicateName_IgnoringCaseAndSpaces_Returns409`: `"Room {g}"` 추가 후 `"  room {g}  "` 추가 → 409, `code == DUPLICATE_RESOURCE_NAME`
  - `UpdateResource_KeepSameName_Returns200`: 이름은 그대로, 위치만 "5층" → 200, 본문 `Location == "5층"`
  - `UpdateResource_ToAnotherResourcesName_Returns409`: 자원 A, B를 만들고 B의 이름을 A로 → 409 `DUPLICATE_RESOURCE_NAME`
  - `UpdateResource_Missing_Returns404`: `PUT api/resources/999999` → 404, `code == NOT_FOUND`
  - `DeactivateResource_ChangesVersion_AndRejectsNewReservations`: `AddResourceAsync()` → DB에서 `ReservationVersion` 읽기 → 관리자가 `IsActive = false`로 PUT → 200 → DB의 버전이 바뀜 → 일반 사용자가 그 자원에 예약 → 409 `RESOURCE_INACTIVE`
  - `GetResources_IncludeInactive_OnlyForAdmin`: `AddResourceAsync(isActive: false)` → 일반 사용자 `GET api/resources?includeInactive=true`에는 없음, 관리자 `?includeInactive=true`에는 있음, 관리자 `GET api/resources`(플래그 없음)에는 없음

- [ ] **Step 2: 실패 확인** — Run: `dotnet test --filter "FullyQualifiedName~ResourceAdminApiTests"` / Expected: FAIL (POST·PUT은 405, 비활성 자원이 관리자 목록에 없음)

- [ ] **Step 3: 구현** — 위 Interfaces와 규칙대로. `Program.cs`에 `builder.Services.AddScoped<ResourceService>();`

- [ ] **Step 4: 통과 확인** — Run: `dotnet test` / Expected: 66개 Passed (단위 51 + 통합 15)

- [ ] **Step 5: Commit** — `git add -A src/Booking.Api tests/Booking.Api.Tests && git commit -m "feat(api): add admin resource create/update/deactivate" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 6: Api — 전체 예약 조회 (관리자)

**Files:**
- Create: `src/Booking.Api/Controllers/AdminReservationsController.cs`
- Modify: `src/Booking.Api/Services/ReservationService.cs`
- Test: `tests/Booking.Api.Tests/Integration/AdminReservationApiTests.cs`

**Interfaces:**
- Consumes: `AdminReservationDto`, `ErrorMessages.DateRequired`, `AppRoles.Admin`
- Produces:
  - `ReservationService.GetForAdminAsync(DateOnly date, int? resourceId, CancellationToken ct) : Task<IReadOnlyList<AdminReservationDto>>` — 그 날짜의 예약(취소 포함). `resourceId`가 있으면 그 자원만. 정렬은 시작 시각 → 자원 이름. 예약자 이메일은 `db.Users`와 `UserId`로 조인해서 얻는다(`Email`이 `null`이면 `""`).
  - `GET /api/admin/reservations?date=&resourceId=` — `[ApiController][Authorize(Roles = AppRoles.Admin)][Route("api/admin/reservations")]`. 매개변수 `[FromQuery, Required(ErrorMessage = ErrorMessages.DateRequired)] DateOnly? date`, `[FromQuery] int? resourceId`. `date`가 없으면 `[ApiController]`가 400 `ValidationProblemDetails`(`errors.date`)를 만든다.

- [ ] **Step 1: 실패하는 테스트 작성** — `AdminReservationApiTests`:
  - `AdminReservations_AsNormalUser_Returns403`: 일반 사용자 `GET api/admin/reservations?date=<내일>` → 403
  - `AdminReservations_WithoutDate_Returns400`: 관리자 `GET api/admin/reservations` → 400, 본문에 "날짜를 선택해 주세요." 포함
  - `AdminReservations_ListsReservationsWithEmail`: 자원 X·Y를 `AddResourceAsync()`로 만들고, 사용자 A(`NewEmail()`로 이메일을 정해 가입)가 X 10:00 예약, 사용자 B가 X 13:00 예약 후 본인이 취소, A가 Y 10:00 예약 → 관리자 `?date=<내일>&resourceId=<X>` → 2건, 첫 번째는 10:00이고 `UserEmail == A의 이메일`·`IsCancelled == false`, 두 번째는 13:00이고 `IsCancelled == true`, Y의 예약은 없음

- [ ] **Step 2: 실패 확인** — Run: `dotnet test --filter "FullyQualifiedName~AdminReservationApiTests"` / Expected: FAIL (경로가 없어 404)

- [ ] **Step 3: 구현** — 위 Interfaces대로. 날짜는 쿼리 문자열 `yyyy-MM-dd` 형식이다.

- [ ] **Step 4: 통과 확인** — Run: `dotnet test` / Expected: 69개 Passed (단위 51 + 통합 18)

- [ ] **Step 5: Commit** — `git add -A src/Booking.Api tests/Booking.Api.Tests && git commit -m "feat(api): add admin reservation list by date and resource" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 7: Client — 관리자 메뉴와 자원 관리 화면

**Files:**
- Modify: `src/Booking.Client/Services/ApiClient.cs`, `src/Booking.Client/Layout/NavMenu.razor`
- Create: `src/Booking.Client/Pages/Admin/AdminResources.razor`

**Interfaces:**
- Consumes: Task 5의 API, `ResourceRequest`, `ResourceDto`, `AppRoles.Admin`
- Produces:
  - `ApiClient.GetResourcesAsync(ResourceType? type, bool includeInactive = false)` — 기존 호출은 그대로 동작한다. 쿼리 문자열은 `type`, `includeInactive=true`를 필요한 것만 붙인다.
  - `ApiClient.CreateResourceAsync(ResourceRequest request) : Task<ApiResult<ResourceDto>>` (`POST api/resources`)
  - `ApiClient.UpdateResourceAsync(int id, ResourceRequest request) : Task<ApiResult<ResourceDto>>` (`PUT api/resources/{id}`, `PutAsJsonAsync`)
  - 메뉴: 로그인 메뉴(`Authorized`) 안에 `<AuthorizeView Roles="@AppRoles.Admin" Context="admin">`로 "자원 관리"(`admin/resources`) 링크. 바깥 `AuthorizeView`의 `context`와 이름이 겹치면 컴파일 오류가 나므로 `Context`를 꼭 바꾼다.

**화면 `/admin/resources`:**
- `@attribute [Authorize(Roles = AppRoles.Admin)]`. 관리자가 아니면 `App.razor`의 "권한이 없습니다."가 보인다(새 코드 없음).
- 표: 이름 / 종류(회의실·장비) / 수용 인원 / 위치 / 상태(사용 중·비활성) / [수정] [비활성화 또는 다시 사용]. 비활성 행은 `text-secondary`. 목록은 `GetResourcesAsync(null, includeInactive: true)`.
- 표 위의 폼: 제목 "자원 추가" 또는 "자원 수정: {이름}". `EditForm` + `DataAnnotationsValidator` + 항목별 `ValidationMessage`. 이름(`InputText`), 종류(`InputSelect`, 회의실/장비), 수용 인원(`InputNumber`, 회의실일 때만 보임), 위치(`InputText`). 버튼은 "추가" 또는 "저장", 수정 중이면 "취소"(추가 모드로 돌아감).
- 종류를 장비로 바꾸면 `Capacity = null`로 비운다(`@bind-Value:after`). 숨은 값 때문에 검증이 막히지 않게 하기 위해서다.
- 새 요청 기본값: 종류 회의실, `IsActive = true`. [수정]을 누르면 그 행의 값(IsActive 포함)으로 새 `ResourceRequest`를 채운다.
- [비활성화]/[다시 사용]: 그 행의 현재 값으로 요청을 만들고 `IsActive`만 반대로 해서 PUT.
- 요청 중에는 버튼을 비활성화한다(연타 방지). 실패하면 `ErrorAlert`에 서버 문구(예: "같은 이름의 자원이 이미 있습니다.")를 보여 주고, 성공하면 목록을 다시 읽고 폼을 추가 모드로 되돌린다.

- [ ] **Step 1: 구현** — 위 내용대로 `ApiClient`, `NavMenu`, 화면을 만든다.

- [ ] **Step 2: 빌드** — Run: `dotnet build` / Expected: 경고 0개, 오류 0개

- [ ] **Step 3: 브라우저 확인** — `.claude/launch.json`의 `booking-api`, `booking-client`로 실행. 관리자 비밀번호는 user-secrets에서 읽어 로그인 폼에만 넣고, 채팅에 출력하지 않는다.
  - 관리자 로그인 → 메뉴에 "자원 관리"가 보인다.
  - "회의실 C"(회의실, 8, 4층) 추가 → 표에 나타난다. 같은 이름을 다시 추가 → "같은 이름의 자원이 이미 있습니다."
  - 회의실인데 수용 인원을 비우고 추가 → 항목 아래 "회의실은 수용 인원을 1~100명으로 입력해 주세요."
  - 수용 인원을 입력한 상태에서 종류를 장비로 바꾸고 저장 → 수용 인원 칸이 사라지고 저장된다(Review Focus 5).
  - 위치만 바꿔 저장 → 반영된다(Review Focus 3). [비활성화] → 상태 "비활성", `/` 자원 목록에서 사라짐. [다시 사용] → 돌아옴.
  - 일반 사용자(`user1@test.local`) 로그인 → "자원 관리" 메뉴 없음, `/admin/resources`를 주소로 열면 "권한이 없습니다."(Review Focus 4)

- [ ] **Step 4: Commit** — `git add -A src/Booking.Client && git commit -m "feat(client): add admin menu and resource management page" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 8: Client — 전체 예약 화면

**Files:**
- Modify: `src/Booking.Client/Services/ApiClient.cs`, `src/Booking.Client/Layout/NavMenu.razor`
- Create: `src/Booking.Client/Pages/Admin/AdminReservations.razor`

**Interfaces:**
- Consumes: Task 6의 API, 기존 `ApiClient.CancelReservationAsync(int id)`, `AdminReservationDto`
- Produces:
  - `ApiClient.GetAdminReservationsAsync(DateOnly date, int? resourceId) : Task<ApiResult<List<AdminReservationDto>>>` — `api/admin/reservations?date=yyyy-MM-dd[&resourceId=n]` (`CultureInfo.InvariantCulture`)
  - 관리자 메뉴에 "전체 예약"(`admin/reservations`) 링크 추가

**화면 `/admin/reservations`:**
- `@attribute [Authorize(Roles = AppRoles.Admin)]`
- 필터: 날짜(`input type="date"`, 기본값은 Schedule 화면과 같은 `DateOnly.FromDateTime(DateTime.Now)`), 자원 선택("전체 자원" + 비활성 포함 자원 목록). 값이 바뀌면 바로 다시 조회한다.
- 표: 시간 / 자원 / 예약자(이메일) / 사용 목적 / 상태(예약됨·취소됨) / [취소](취소되지 않은 예약만). 취소된 행은 `text-secondary`. 결과가 없으면 "이 날짜에 예약이 없습니다."
- 취소는 `MyReservations.razor`와 같은 방식(요청 중 모든 취소 버튼 비활성화, 실패 문구는 `ErrorAlert`, 성공하면 다시 조회).

- [ ] **Step 1: 구현** — 위 내용대로.

- [ ] **Step 2: 빌드** — Run: `dotnet build` / Expected: 경고 0개, 오류 0개

- [ ] **Step 3: 브라우저 확인**
  - `user1@test.local`로 내일 예약 하나를 만든다 → 관리자로 "전체 예약", 날짜를 내일로 → 그 예약이 예약자 이메일과 함께 보인다 → [취소] → 상태 "취소됨"
  - 자원 필터를 다른 자원으로 바꾸면 그 예약이 사라지고 "이 날짜에 예약이 없습니다."
  - 날짜를 2026-12-05로 → 1단계 확인용으로 넣은 "started check" 예약의 [취소] → "이미 시작된 예약은 취소할 수 없습니다."
  - 일반 사용자로 `/admin/reservations`를 주소로 열면 "권한이 없습니다."

- [ ] **Step 4: Commit** — `git add -A src/Booking.Client && git commit -m "feat(client): add admin reservation list page with cancel" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 9: 문서와 최종 확인

**Files:**
- Modify: `src/Booking.Api/Booking.Api.http`, `README.md`

- [ ] **Step 1: `.http` 파일** — 관리자 로그인(`@adminEmail = admin@test.local`, `@adminPassword = <user-secrets의 Seed:AdminPassword>` 자리 표시만 두고 실제 비밀번호는 적지 않음), 자원 추가, 자원 수정(비활성화), `GET /api/resources?includeInactive=true`, `GET /api/admin/reservations?date=...&resourceId=...` 예시를 추가한다.

- [ ] **Step 2: README**
  - 구조 표: 테스트 프로젝트 설명을 "단위 테스트(`Unit/`)와 통합 테스트(`Integration/`, Testcontainers SQL Server)"로
  - API 표: `includeInactive`(관리자만 적용), `POST /api/resources`, `PUT /api/resources/{id}`, `GET /api/admin/reservations`, 관리자 취소
  - 화면 목록: `/admin/resources`, `/admin/reservations`
  - 실행 절차: "관리자 계정 설정" 단계 — `dotnet user-secrets set "Seed:AdminEmail" "admin@test.local" --project src/Booking.Api`, `dotnet user-secrets set "Seed:AdminPassword" "<관리자 비밀번호>" --project src/Booking.Api`, 앱 시작 시 계정이 만들어지고 이미 있으면 비밀번호를 바꾸지 않는다는 설명
  - 테스트: Docker Desktop이 필요하다는 것, 전체(`dotnet test`)와 단위만(`dotnet test --filter "FullyQualifiedName~.Unit."`) 명령, 테스트 개수와 통합 시나리오 목록(동시성 포함)
  - 진행 단계: 2단계 체크, 수동 확인 체크리스트에 관리자 항목(Task 7·8 Step 3 흐름) 추가

- [ ] **Step 3: 최종 확인**
  Run: `dotnet build` / Expected: 경고 0개, 오류 0개
  Run: `dotnet test` / Expected: 69개 Passed, Failed 0

- [ ] **Step 4: Commit** — `git add README.md src/Booking.Api/Booking.Api.http && git commit -m "docs: document admin features and integration tests" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

- [ ] **Step 5: 브랜치 마무리** — superpowers:finishing-a-development-branch로 `main` 병합 여부를 사용자에게 묻는다. GitHub push는 사용자가 따로 허락할 때만 한다.
