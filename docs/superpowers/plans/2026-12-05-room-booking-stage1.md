# 회의실·장비 예약 웹앱 1단계 (핵심 예약) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 로컬에서 "가입 → 로그인 → 시간표 → 예약 → 중복 거절 → 내 예약 → 취소" 흐름이 동작하고, 예약 규칙(R1~R7) 단위 테스트가 통과하며, GitHub 공개 저장소에 올라간 상태를 만든다.

**Architecture:** ASP.NET Core Web API(Controller)와 standalone Blazor WebAssembly를 분리하고, 둘이 함께 쓰는 DTO와 시간 규칙은 `Booking.Shared`에 둔다. 인증은 Identity `MapIdentityApi` + 쿠키를 쓴다. 예약 규칙은 DB와 무관한 순수 함수로 만들어 단위 테스트하고, 동시 예약은 EF Core 낙관적 동시성(자원의 `ReservationVersion` Guid)으로 막는다.

**Tech Stack:** .NET 10, ASP.NET Core Web API, Blazor WebAssembly, EF Core 10 + SQL Server(Docker), ASP.NET Core Identity, xUnit, `Microsoft.Extensions.TimeProvider.Testing`

**Spec:** `docs/superpowers/specs/2026-12-05-room-booking-design.md` (이 계획은 스펙 1단계 범위만 다룬다. 관리자 기능, 통합 테스트, 배포는 다음 계획에서 다룬다.)

## Global Constraints

- 대상 프레임워크는 `net10.0`이다. SDK는 루트 `global.json`으로 10.0.x에 고정한다(`rollForward: latestFeature`).
- Microsoft NuGet 패키지는 `.csproj`에 `Version="10.0.*"`로 직접 적는다. `Microsoft.Extensions.TimeProvider.Testing`만 `Version="10.*"`로 적는다. `dotnet add package`는 최신 메이저(11 등)를 고를 수 있으므로 쓰지 않는다.
- 프로젝트 경로는 `src/Booking.Shared`, `src/Booking.Api`, `src/Booking.Client`, `tests/Booking.Api.Tests`이다. 루트 네임스페이스는 프로젝트 이름과 같다.
- 정책 상수: `SlotMinutes = 30`, `OpenTime = 09:00`, `CloseTime = 18:00`, `MaxDaysAhead = 30`
- 현재 시각은 `TimeProvider`의 UTC 시각에 **고정 오프셋 +09:00**을 적용해서 구한다(`TimeZoneInfo`는 쓰지 않는다).
- 오류 응답은 ProblemDetails 형식이고, 확장 필드 `code`를 넣는다. 코드와 HTTP 상태는 스펙 4장·5장 표 그대로다. 규칙은 R1부터 순서대로 확인하고, 처음 어긋난 규칙 하나만 응답한다.
- 사용자에게 보이는 문구는 모두 한국어다. Identity 오류 문구도 한국어로 바꾼다.
- 시간표 응답에 다른 사람의 예약자 정보(이메일, UserId)를 넣지 않는다.
- 비밀 값(SA 비밀번호, 연결 문자열)은 `dotnet user-secrets`에만 둔다. 저장소의 `appsettings*.json`에는 비밀 값을 넣지 않는다.
- EF Core InMemory 공급자와 SQLite는 쓰지 않는다.
- 커밋 메시지는 `git commit -m "<요약>" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"` 형식이다.
- 명령은 저장소 루트(`C:\project\Cproject`)의 Git Bash 기준이다.

## Review Focus

1. **한국 날짜와 UTC 날짜가 다른 시간(한국 00:00~08:59):** 서버가 UTC로 돌아도 "오늘"은 한국 날짜여야 한다. → Task 2 `KoreanTime_Now_CrossesMidnight` 테스트
2. **지난 시각의 빈 칸을 눌러 예약:** 예약 화면이 `PAST_TIME` 문구를 폼 위에 보여주고, 화면이 깨지거나 멈추지 않아야 한다. → Task 11 Step 4 확인 항목
3. **로그아웃 상태 또는 쿠키 만료 상태에서 보호된 화면을 열거나 예약을 제출:** 로그인 화면으로 이동해야 하고, 무한 로딩이 생기면 안 된다. → Task 9 Step 6, Task 11 Step 4 확인 항목
4. **잘못된 주소 값**(`/resources/999`, `/resources/1?date=abc`, `/reserve?resourceId=abc&start=25:00`): 예외 화면 대신 "자원을 찾을 수 없습니다"가 나오거나 기본값으로 폼이 표시되어야 한다. → Task 10 Step 6, Task 11 Step 4 확인 항목
5. **제출 버튼 연타:** 예약은 1건만 생성되어야 하고, 두 번째 요청이 서버에 도달해도 409 문구가 보여야 한다. → Task 11 Step 4 확인 항목

---

## 파일 구조

```
global.json, .gitignore, .config/dotnet-tools.json, Booking.sln(x), README.md
src/Booking.Shared/
  ReservationPolicy.cs        정책 상수
  ErrorCodes.cs               오류 코드 상수
  ErrorMessages.cs            한국어 오류 문구
  RuleViolation.cs            규칙 위반 (Code, Message)
  ReservationTimeRules.cs     R1~R3
  ResourceType.cs             enum
  ScheduleSlots.cs            30분 칸 18개 계산 (SlotState, SlotView)
  Dtos/AuthDtos.cs            MeDto, CredentialsRequest
  Dtos/ResourceDtos.cs        ResourceDto, ScheduleItemDto, ResourceScheduleDto
  Dtos/ReservationDtos.cs     CreateReservationRequest, ReservationDto
src/Booking.Api/
  Program.cs
  Domain/KoreanTime.cs, Domain/ReservationScheduleRules.cs (R4·R5), Domain/ReservationOverlap.cs (R7)
  Data/Resource.cs, Data/Reservation.cs, Data/AppDbContext.cs, Data/SeedData.cs, Data/Migrations/
  Common/ApiError.cs, Common/Result.cs, Common/ProblemResultExtensions.cs
  Auth/AuthEndpoints.cs, Auth/KoreanIdentityErrorDescriber.cs
  Services/ReservationService.cs
  Controllers/ResourcesController.cs, Controllers/ReservationsController.cs
  Booking.Api.http
src/Booking.Client/
  Program.cs, App.razor, _Imports.razor
  Services/CookieHandler.cs, Services/ApiClient.cs, Services/ApiResult.cs
  Auth/CookieAuthenticationStateProvider.cs
  Shared/RedirectToLogin.razor, Shared/ErrorAlert.razor
  Layout/MainLayout.razor, Layout/NavMenu.razor
  Pages/Login.razor, Register.razor, Resources.razor, Schedule.razor, Reserve.razor, MyReservations.razor
  wwwroot/appsettings.json, wwwroot/appsettings.Development.json
tests/Booking.Api.Tests/Unit/
  ReservationTimeRulesTests.cs, ReservationScheduleRulesTests.cs, ReservationOverlapTests.cs, ScheduleSlotsTests.cs
```

---

### Task 0: 개발 환경과 솔루션 골격

**Files:**
- Create: `global.json`, `.gitignore`, `.config/dotnet-tools.json`, 솔루션 파일, 프로젝트 4개
- Delete: `src/Booking.Shared/Class1.cs`, `src/Booking.Api/WeatherForecast.cs`, `src/Booking.Api/Controllers/WeatherForecastController.cs`

**Interfaces:**
- Produces: 빌드가 되는 솔루션. 프로젝트 참조는 Api→Shared, Client→Shared, Tests→Api·Shared

- [ ] **Step 1 (사용자 작업): 설치**
  - .NET 10 SDK: `winget install Microsoft.DotNet.SDK.10`
  - Docker Desktop 설치 후 실행(WSL2 사용)
  - 개발용 HTTPS 인증서 신뢰: `dotnet dev-certs https --trust` (확인 창에서 "예")
  - 확인: `dotnet --list-sdks`에 `10.0.`이 있고, `docker version`에 Server 정보가 나오면 된다.

- [ ] **Step 2: 저장소와 SDK 고정**

```bash
git init
dotnet new gitignore
dotnet new globaljson --sdk-version <dotnet --list-sdks에 나온 10.0.x> --roll-forward latestFeature
dotnet new sln -n Booking
```

- [ ] **Step 3: 프로젝트 생성과 참조**

```bash
dotnet new classlib  -n Booking.Shared    -o src/Booking.Shared    -f net10.0
dotnet new webapi    -n Booking.Api       -o src/Booking.Api       -f net10.0 --use-controllers
dotnet new blazorwasm -n Booking.Client   -o src/Booking.Client    -f net10.0
dotnet new xunit     -n Booking.Api.Tests -o tests/Booking.Api.Tests -f net10.0
dotnet sln add src/Booking.Shared src/Booking.Api src/Booking.Client tests/Booking.Api.Tests
dotnet add src/Booking.Api reference src/Booking.Shared
dotnet add src/Booking.Client reference src/Booking.Shared
dotnet add tests/Booking.Api.Tests reference src/Booking.Api src/Booking.Shared
```

그다음 위 "Delete" 파일들을 지운다.

- [ ] **Step 4: 패키지와 EF 도구**
  - `src/Booking.Api/Booking.Api.csproj`: `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design`(`PrivateAssets="all"`). 모두 `Version="10.0.*"`
  - `src/Booking.Client/Booking.Client.csproj`: `Microsoft.AspNetCore.Components.Authorization`, `Microsoft.Extensions.Http`. 모두 `Version="10.0.*"`
  - `tests/Booking.Api.Tests/Booking.Api.Tests.csproj`: `Microsoft.Extensions.TimeProvider.Testing` `Version="10.*"`
  - 도구: `dotnet new tool-manifest && dotnet tool install dotnet-ef --version 10.*`

- [ ] **Step 5: 빌드와 테스트 확인**

Run: `dotnet build && dotnet test`
Expected: `Build succeeded`, 오류 0개. 템플릿 테스트 1개 Passed.

- [ ] **Step 6: Commit** — `git add -A && git commit -m "chore: scaffold solution (Api, Client, Shared, Tests)" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"`

---

### Task 1: Shared — 정책 상수, 오류 코드, 시간 규칙(R1~R3)

**Files:**
- Create: `src/Booking.Shared/ReservationPolicy.cs`, `ErrorCodes.cs`, `ErrorMessages.cs`, `RuleViolation.cs`, `ReservationTimeRules.cs`
- Delete: `tests/Booking.Api.Tests/UnitTest1.cs`
- Test: `tests/Booking.Api.Tests/Unit/ReservationTimeRulesTests.cs`

**Interfaces:**
- Produces:
  - `public static class ReservationPolicy { public const int SlotMinutes = 30; public static readonly TimeOnly OpenTime = new(9, 0); public static readonly TimeOnly CloseTime = new(18, 0); public const int MaxDaysAhead = 30; }`
  - `public sealed record RuleViolation(string Code, string Message);`
  - `public static class ReservationTimeRules { public static RuleViolation? Check(TimeOnly start, TimeOnly end); }`: R1→R2→R3 순서로 확인하고, 처음 위반 하나를 돌려준다. 위반이 없으면 `null`
  - `ErrorCodes` (`public const string`):

    | 상수 | 값 |
    |---|---|
    | `InvalidTimeRange` | `"INVALID_TIME_RANGE"` |
    | `Not30MinUnit` | `"NOT_30_MIN_UNIT"` |
    | `OutsideBusinessHours` | `"OUTSIDE_BUSINESS_HOURS"` |
    | `PastTime` | `"PAST_TIME"` |
    | `TooFarAhead` | `"TOO_FAR_AHEAD"` |
    | `ResourceInactive` | `"RESOURCE_INACTIVE"` |
    | `ReservationOverlap` | `"RESERVATION_OVERLAP"` |
    | `AlreadyStarted` | `"ALREADY_STARTED"` |
    | `AlreadyCancelled` | `"ALREADY_CANCELLED"` |
    | `ConcurrentUpdate` | `"CONCURRENT_UPDATE"` |
    | `NotFound` | `"NOT_FOUND"` |
    | `Forbidden` | `"FORBIDDEN"` |

  - `ErrorMessages` (정확한 문구):

    | 상수/메서드 | 문구 |
    |---|---|
    | `InvalidTimeRange` | `종료 시각은 시작 시각보다 늦어야 합니다.` |
    | `Not30MinUnit` | `시각은 30분 단위(정각 또는 30분)로 선택해 주세요.` |
    | `OutsideBusinessHours` | `예약은 09:00~18:00 사이에서만 할 수 있습니다.` |
    | `PastTime` | `이미 지난 시각은 예약할 수 없습니다.` |
    | `TooFarAhead` | `예약은 오늘부터 30일 이내만 할 수 있습니다.` |
    | `ResourceInactive` | `현재 예약을 받지 않는 자원입니다.` |
    | `Overlap(TimeOnly start, TimeOnly end)` | `{start:HH:mm}~{end:HH:mm}에 이미 예약이 있습니다.` (InvariantCulture) |
    | `AlreadyStarted` | `이미 시작된 예약은 취소할 수 없습니다.` |
    | `AlreadyCancelled` | `이미 취소된 예약입니다.` |
    | `ConcurrentUpdate` | `다른 예약과 동시에 처리되었습니다. 잠시 후 다시 시도해 주세요.` |
    | `ResourceNotFound` | `자원을 찾을 수 없습니다.` |
    | `ReservationNotFound` | `예약을 찾을 수 없습니다.` |
    | `NotOwner` | `본인 예약만 취소할 수 있습니다.` |

- [ ] **Step 1: 실패하는 테스트 작성** (`UnitTest1.cs`는 삭제)

```csharp
using System.Globalization;
using Booking.Shared;

namespace Booking.Api.Tests.Unit;

public class ReservationTimeRulesTests
{
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("09:00", "09:30")]
    [InlineData("17:30", "18:00")]
    [InlineData("09:00", "18:00")]
    public void Check_ValidRange_ReturnsNull(string start, string end)
        => Assert.Null(ReservationTimeRules.Check(T(start), T(end)));

    [Theory]
    [InlineData("10:00", "10:00", ErrorCodes.InvalidTimeRange)]
    [InlineData("11:00", "10:00", ErrorCodes.InvalidTimeRange)]
    [InlineData("10:15", "11:00", ErrorCodes.Not30MinUnit)]
    [InlineData("10:00", "10:45", ErrorCodes.Not30MinUnit)]
    [InlineData("10:00:30", "11:00", ErrorCodes.Not30MinUnit)]
    [InlineData("08:30", "09:30", ErrorCodes.OutsideBusinessHours)]
    [InlineData("17:30", "18:30", ErrorCodes.OutsideBusinessHours)]
    public void Check_InvalidRange_ReturnsFirstViolation(string start, string end, string expectedCode)
    {
        var violation = ReservationTimeRules.Check(T(start), T(end));
        Assert.NotNull(violation);
        Assert.Equal(expectedCode, violation.Code);
    }

    [Fact]
    public void Check_OutsideHours_UsesKoreanMessage()
        => Assert.Equal("예약은 09:00~18:00 사이에서만 할 수 있습니다.",
            ReservationTimeRules.Check(T("08:30"), T("09:30"))!.Message);
}
```

- [ ] **Step 2: 실패 확인** — Run: `dotnet test --filter "FullyQualifiedName~ReservationTimeRulesTests"` → Expected: 컴파일 실패(`ReservationTimeRules` 없음)
- [ ] **Step 3: 위 Interfaces대로 5개 파일 구현.** R2는 분이 `0` 또는 `30`이고, 초와 그 이하 단위가 `0`인지 확인한다(`time.Ticks % TimeSpan.TicksPerMinute == 0`).
- [ ] **Step 4: 통과 확인** — 같은 명령 → Expected: 11 Passed
- [ ] **Step 5: Commit** — `"feat(shared): add reservation policy, error codes and time rules (R1-R3)"`

---

### Task 2: Api — 한국 시간과 일정 규칙(R4·R5)

**Files:**
- Create: `src/Booking.Api/Domain/KoreanTime.cs`, `src/Booking.Api/Domain/ReservationScheduleRules.cs`
- Test: `tests/Booking.Api.Tests/Unit/ReservationScheduleRulesTests.cs`

**Interfaces:**
- Consumes: `RuleViolation`, `ErrorCodes`, `ErrorMessages`, `ReservationPolicy` (Task 1)
- Produces:
  - `public static class KoreanTime { public static readonly TimeSpan Offset = TimeSpan.FromHours(9); public static DateTime Now(TimeProvider timeProvider); public static DateOnly Today(TimeProvider timeProvider); }`: 반환하는 `DateTime`은 `Kind = Unspecified`인 한국 벽시계 시각이다.
  - `public static class ReservationScheduleRules { public static RuleViolation? Check(DateOnly date, TimeOnly start, DateTime nowKst); }`: R4(`date.ToDateTime(start) > nowKst`가 아니면 `PAST_TIME`) → R5(`date > DateOnly.FromDateTime(nowKst).AddDays(30)`이면 `TOO_FAR_AHEAD`)

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Globalization;
using Booking.Api.Domain;
using Booking.Shared;
using Microsoft.Extensions.Time.Testing;

namespace Booking.Api.Tests.Unit;

public class ReservationScheduleRulesTests
{
    // 2026-12-10 08:00 UTC == 2026-12-10 17:00 KST
    private static readonly DateTime NowKst =
        KoreanTime.Now(new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero)));

    private static DateOnly D(string s) => DateOnly.Parse(s, CultureInfo.InvariantCulture);
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    [Fact]
    public void KoreanTime_Now_ConvertsUtcToKst()
        => Assert.Equal(new DateTime(2026, 12, 10, 17, 0, 0), NowKst);

    [Fact]
    public void KoreanTime_Now_CrossesMidnight()
    {
        var tp = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 16, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateTime(2026, 12, 11, 1, 0, 0), KoreanTime.Now(tp));
        Assert.Equal(new DateOnly(2026, 12, 11), KoreanTime.Today(tp));
    }

    [Theory]
    [InlineData("2026-12-10", "17:30")]
    [InlineData("2026-12-11", "09:00")]
    [InlineData("2027-01-09", "09:00")] // 오늘 + 30일
    public void Check_Allowed_ReturnsNull(string date, string start)
        => Assert.Null(ReservationScheduleRules.Check(D(date), T(start), NowKst));

    [Theory]
    [InlineData("2026-12-10", "16:30", ErrorCodes.PastTime)]
    [InlineData("2026-12-10", "17:00", ErrorCodes.PastTime)] // 지금과 같은 시각도 불가
    [InlineData("2026-12-09", "10:00", ErrorCodes.PastTime)]
    [InlineData("2027-01-10", "09:00", ErrorCodes.TooFarAhead)] // 오늘 + 31일
    public void Check_Rejected_ReturnsCode(string date, string start, string expectedCode)
        => Assert.Equal(expectedCode, ReservationScheduleRules.Check(D(date), T(start), NowKst)!.Code);
}
```

- [ ] **Step 2: 실패 확인** — `dotnet test --filter "FullyQualifiedName~ReservationScheduleRulesTests"` → 컴파일 실패
- [ ] **Step 3: Interfaces대로 구현.** `Now`는 `timeProvider.GetUtcNow().ToOffset(Offset).DateTime`이고, `Today`는 `DateOnly.FromDateTime(Now(...))`이다.
- [ ] **Step 4: 통과 확인** → 9 Passed
- [ ] **Step 5: Commit** — `"feat(api): add Korean clock and schedule rules (R4-R5)"`

---

### Task 3: Api — 엔티티와 겹침 판정(R7)

**Files:**
- Create: `src/Booking.Shared/ResourceType.cs`, `src/Booking.Api/Data/Resource.cs`, `src/Booking.Api/Data/Reservation.cs`, `src/Booking.Api/Domain/ReservationOverlap.cs`
- Test: `tests/Booking.Api.Tests/Unit/ReservationOverlapTests.cs`

**Interfaces:**
- Produces:
  - `public enum ResourceType { MeetingRoom = 1, Equipment = 2 }` (Shared)
  - `Resource`: `int Id`, `string Name`, `ResourceType Type`, `int? Capacity`, `string? Location`, `bool IsActive = true`, `[ConcurrencyCheck] Guid ReservationVersion`
  - `Reservation`: `int Id`, `int ResourceId`, `Resource Resource = null!`, `string UserId`, `DateOnly Date`, `TimeOnly StartTime`, `TimeOnly EndTime`, `string Purpose`, `DateTimeOffset CreatedAt`, `DateTimeOffset? CancelledAt`
  - `public static class ReservationOverlap { public static Reservation? FindConflict(IEnumerable<Reservation> sameDay, TimeOnly start, TimeOnly end); public static string ConflictMessage(Reservation conflict); }`
    - `FindConflict`: `CancelledAt == null`이면서 `e.StartTime < end && start < e.EndTime`인 첫 예약을 돌려준다. 자원과 날짜로 거르는 일은 호출하는 쪽이 한다.
    - `ConflictMessage`: `ErrorMessages.Overlap(conflict.StartTime, conflict.EndTime)`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Globalization;
using Booking.Api.Data;
using Booking.Api.Domain;

namespace Booking.Api.Tests.Unit;

public class ReservationOverlapTests
{
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    private static Reservation R(string start, string end, bool cancelled = false) => new()
    {
        Id = 1, ResourceId = 1, UserId = "u1", Date = new DateOnly(2026, 12, 10),
        StartTime = T(start), EndTime = T(end), Purpose = "회의",
        CreatedAt = DateTimeOffset.UnixEpoch, CancelledAt = cancelled ? DateTimeOffset.UnixEpoch : null,
    };

    [Theory]
    [InlineData("10:00", "11:00")] // 같음
    [InlineData("09:30", "10:30")] // 앞쪽 걸침
    [InlineData("10:30", "11:30")] // 뒤쪽 걸침
    [InlineData("09:00", "12:00")] // 감쌈
    [InlineData("10:00", "10:30")] // 안에 포함
    public void FindConflict_Overlapping_ReturnsExisting(string start, string end)
    {
        var existing = R("10:00", "11:00");
        Assert.Same(existing, ReservationOverlap.FindConflict([existing], T(start), T(end)));
    }

    [Theory]
    [InlineData("11:00", "12:00")]
    [InlineData("09:00", "10:00")]
    public void FindConflict_Adjacent_ReturnsNull(string start, string end)
        => Assert.Null(ReservationOverlap.FindConflict([R("10:00", "11:00")], T(start), T(end)));

    [Fact]
    public void FindConflict_CancelledReservation_IsIgnored()
        => Assert.Null(ReservationOverlap.FindConflict([R("10:00", "11:00", cancelled: true)], T("10:00"), T("11:00")));

    [Fact]
    public void FindConflict_NoReservations_ReturnsNull()
        => Assert.Null(ReservationOverlap.FindConflict([], T("10:00"), T("11:00")));

    [Fact]
    public void ConflictMessage_ShowsExistingRange()
        => Assert.Equal("10:00~11:00에 이미 예약이 있습니다.", ReservationOverlap.ConflictMessage(R("10:00", "11:00")));
}
```

- [ ] **Step 2: 실패 확인** — `dotnet test --filter "FullyQualifiedName~ReservationOverlapTests"` → 컴파일 실패
- [ ] **Step 3: Interfaces대로 4개 파일 구현**
- [ ] **Step 4: 통과 확인** → 10 Passed
- [ ] **Step 5: Commit** — `"feat(api): add entities and overlap detection (R7)"`

---

### Task 4: Api — DbContext, SQL Server, 마이그레이션, 자원 시드

**Files:**
- Create: `src/Booking.Api/Data/AppDbContext.cs`, `src/Booking.Api/Data/SeedData.cs`, `src/Booking.Api/Data/Migrations/*`(도구가 생성)
- Modify: `src/Booking.Api/Program.cs`, `src/Booking.Api/appsettings.json`

**Interfaces:**
- Consumes: `Resource`, `Reservation`, `ResourceType` (Task 3)
- Produces:
  - `public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)`: `DbSet<Resource> Resources`, `DbSet<Reservation> Reservations`
  - `public static class SeedData { public static Task InitializeAsync(IServiceProvider services); }`: 스코프를 만들고 `MigrateAsync()`를 실행한 뒤, `Resources`가 비어 있을 때만 자원 5개를 넣는다.
  - 연결 문자열 이름: `ConnectionStrings:Default`

- [ ] **Step 1: SQL Server 컨테이너 실행** (비밀번호는 직접 정한다. 8자 이상, 대·소문자·숫자·기호 포함)

```bash
docker run -d --name booking-sql -e "ACCEPT_EULA=Y" -e "MSSQL_PID=Developer" \
  -e "MSSQL_SA_PASSWORD=<SA 비밀번호>" -p 1433:1433 -v booking-sql-data:/var/opt/mssql \
  mcr.microsoft.com/mssql/server:2022-latest
```

Expected: `docker ps`에서 `booking-sql`이 `Up` 상태

- [ ] **Step 2: 연결 문자열을 user-secrets에 저장**

```bash
dotnet user-secrets init --project src/Booking.Api
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=Booking;User Id=sa;Password=<SA 비밀번호>;TrustServerCertificate=True" --project src/Booking.Api
```

`appsettings.json`에는 `"ConnectionStrings": { "Default": "" }`만 둔다.

- [ ] **Step 3: `AppDbContext` 구현.** `OnModelCreating`에서 `base`를 먼저 호출하고, 아래 매핑을 설정한다.
  - `Resource.Name`: `HasMaxLength(100)`, 고유 인덱스
  - `Resource.Location`: `HasMaxLength(100)`
  - `Reservation.Purpose`: `HasMaxLength(200)`
  - `Reservation` → `IdentityUser`: `HasOne<IdentityUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict)`
  - `Reservation` → `Resource`: `OnDelete(DeleteBehavior.Restrict)`
  - 인덱스: `HasIndex(r => new { r.ResourceId, r.Date })`

- [ ] **Step 4: `Program.cs`에 등록** — `AddDbContext<AppDbContext>(o => o.UseSqlServer(connStr, sql => sql.EnableRetryOnFailure()))`, `AddSingleton(TimeProvider.System)`. `app` 빌드 직후 `await SeedData.InitializeAsync(app.Services);`를 호출한다.

- [ ] **Step 5: `SeedData` 구현.** 시드 자원(이름, 종류, 인원, 위치):

| 이름 | 종류 | 인원 | 위치 |
|---|---|---|---|
| 회의실 A | MeetingRoom | 6 | 3층 |
| 회의실 B | MeetingRoom | 10 | 3층 |
| 대회의실 | MeetingRoom | 20 | 5층 |
| 빔프로젝터 | Equipment | null | 총무팀 |
| 노트북 | Equipment | null | 총무팀 |

각 자원의 `ReservationVersion`은 `Guid.NewGuid()`로 넣는다.

- [ ] **Step 6: 마이그레이션 생성** — `dotnet ef migrations add InitialCreate --project src/Booking.Api --output-dir Data/Migrations` → Expected: `Done.`. `Data/Migrations/`에 파일이 생긴다.
- [ ] **Step 7: 적용 확인** — `dotnet run --project src/Booking.Api --launch-profile http`로 실행한 뒤 종료하고, `dotnet ef migrations list --project src/Booking.Api`를 실행한다. → Expected: `InitialCreate`가 나오고, 옆에 `(Pending)`이 없다.
- [ ] **Step 8: Commit** — `"feat(api): add DbContext, initial migration and resource seed"`

---

### Task 5: Api — 인증(Identity 쿠키), 오류 응답 기본 구성, 개발용 CORS

**Files:**
- Create: `src/Booking.Api/Auth/AuthEndpoints.cs`, `src/Booking.Api/Auth/KoreanIdentityErrorDescriber.cs`, `src/Booking.Shared/Dtos/AuthDtos.cs`, `src/Booking.Api/Common/ApiError.cs`, `src/Booking.Api/Common/Result.cs`, `src/Booking.Api/Common/ProblemResultExtensions.cs`, `src/Booking.Api/Booking.Api.http`
- Modify: `src/Booking.Api/Program.cs`, `src/Booking.Api/appsettings.Development.json`

**Interfaces:**
- Consumes: `AppDbContext` (Task 4)
- Produces:
  - Shared: `public sealed record MeDto(string Email, IReadOnlyList<string> Roles);`, `public sealed record CredentialsRequest(string Email, string Password);`
  - `public sealed record ApiError(int Status, string Code, string Message) { public static ApiError FromViolation(RuleViolation v, int status); }`
  - `Result<T>`: `T? Value`, `ApiError? Error`, `bool IsSuccess`, `static Ok(T)`, `static Fail(ApiError)`. 값이 없는 `Result`: `Error`, `IsSuccess`, `static Ok()`, `static Fail(ApiError)`
  - `public static ObjectResult ToProblem(this ControllerBase controller, ApiError error)`: `controller.ProblemDetailsFactory.CreateProblemDetails(HttpContext, error.Status, detail: error.Message)`로 만들고 `Extensions["code"] = error.Code`를 넣는다. 콘텐츠 형식은 `application/problem+json`
  - `public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)`: `/api/auth` 그룹
    - `MapIdentityApi<IdentityUser>()`
    - `POST /logout`: 본문 `{}` 필수(null이면 401), `SignOutAsync` 후 204, `RequireAuthorization`
    - `GET /me`: `MeDto`(이메일 클레임이 없으면 `Identity.Name`, 역할 클레임 목록), `RequireAuthorization`

- [ ] **Step 1: `Program.cs` 인증 구성** (공식 standalone-with-identity 예제 방식)
  - `AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies()`, `AddAuthorization()`
  - `AddIdentityCore<IdentityUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddApiEndpoints().AddErrorDescriber<KoreanIdentityErrorDescriber>()`
  - `ConfigureApplicationCookie`: `Events.OnRedirectToLogin`은 상태 401, `Events.OnRedirectToAccessDenied`는 상태 403으로 설정하고 리다이렉트하지 않는다. `Cookie.SameSite = Lax`
- [ ] **Step 2: 오류 응답 구성** — `AddProblemDetails()`. 파이프라인 순서: `UseExceptionHandler()` → `UseStatusCodePages()` → (Development에서만) `UseCors("DevClient")` → `UseAuthentication()` → `UseAuthorization()` → `MapControllers()` → `MapAuthEndpoints()`
- [ ] **Step 3: 개발용 CORS** — 정책 이름 `DevClient`. `WithOrigins(config["Cors:ClientOrigin"]).AllowAnyHeader().AllowAnyMethod().AllowCredentials()`. `appsettings.Development.json`에 `"Cors": { "ClientOrigin": "<Client launchSettings.json의 https applicationUrl>" }`를 넣는다.
- [ ] **Step 4: `KoreanIdentityErrorDescriber`** — 재정의할 메서드와 문구:

| 메서드 | 문구 |
|---|---|
| `DuplicateUserName`, `DuplicateEmail` | `이미 가입된 이메일입니다.` |
| `InvalidEmail`, `InvalidUserName` | `이메일 형식이 올바르지 않습니다.` |
| `PasswordTooShort(int length)` | `비밀번호는 {length}자 이상이어야 합니다.` |
| `PasswordRequiresNonAlphanumeric` | `비밀번호에 특수문자를 1개 이상 넣어 주세요.` |
| `PasswordRequiresDigit` | `비밀번호에 숫자를 1개 이상 넣어 주세요.` |
| `PasswordRequiresUpper` | `비밀번호에 영문 대문자를 1개 이상 넣어 주세요.` |
| `PasswordRequiresLower` | `비밀번호에 영문 소문자를 1개 이상 넣어 주세요.` |

`Code`는 기본 구현의 값을 그대로 쓴다(`base.X().Code`).

- [ ] **Step 5: `Booking.Api.http` 작성** — 변수 `@api`, `@email = user1@test.local`, `@password = Test1234!`. 요청: register, login(`?useCookies=true`), me, logout(본문 `{}`)
- [ ] **Step 6: curl로 확인** (`API`는 Api launchSettings.json의 http 주소)

```bash
dotnet run --project src/Booking.Api --launch-profile http &
curl -s -o /dev/null -w "%{http_code}\n" "$API/api/auth/me"                                      # 401
curl -s -X POST "$API/api/auth/register" -H "Content-Type: application/json" -d '{"email":"user1@test.local","password":"short"}'   # 400, errors에 한국어 문구
curl -s -o /dev/null -w "%{http_code}\n" -X POST "$API/api/auth/register" -H "Content-Type: application/json" -d '{"email":"user1@test.local","password":"Test1234!"}'  # 200
curl -s -c c.txt -o /dev/null -w "%{http_code}\n" -X POST "$API/api/auth/login?useCookies=true" -H "Content-Type: application/json" -d '{"email":"user1@test.local","password":"Test1234!"}'  # 200
curl -s -b c.txt "$API/api/auth/me"                                                              # {"email":"user1@test.local","roles":[]}
curl -s -b c.txt -o /dev/null -w "%{http_code}\n" -X POST "$API/api/auth/logout" -H "Content-Type: application/json" -d '{}'  # 204
```

Expected: 주석의 값과 같다. 401 응답 본문은 `application/problem+json`이다. 확인이 끝나면 서버를 끄고 `c.txt`를 지운다.

- [ ] **Step 7: Commit** — `"feat(api): add Identity cookie auth, problem details and dev CORS"`

---

### Task 6: Api — 자원 조회 API (목록·상세·하루 시간표)

**Files:**
- Create: `src/Booking.Shared/Dtos/ResourceDtos.cs`, `src/Booking.Api/Controllers/ResourcesController.cs`
- Modify: `src/Booking.Api/Booking.Api.http`

**Interfaces:**
- Consumes: `AppDbContext`, `KoreanTime`, `ToProblem`, `ApiError`
- Produces (Shared):
  - `public sealed record ResourceDto(int Id, string Name, ResourceType Type, int? Capacity, string? Location, bool IsActive);`
  - `public sealed record ScheduleItemDto(TimeOnly StartTime, TimeOnly EndTime, bool IsMine, int? ReservationId);`
  - `public sealed record ResourceScheduleDto(ResourceDto Resource, DateOnly Date, IReadOnlyList<ScheduleItemDto> Items);`
- Produces (API, `[ApiController] [Authorize] [Route("api/resources")]`):
  - `GET /api/resources?type=`: 활성 자원만, `Type` → `Name` 순. (`includeInactive`는 2단계)
  - `GET /api/resources/{id:int}`: 없으면 404 `NOT_FOUND`(`ResourceNotFound`). 비활성 자원도 돌려준다(예약 시도는 Task 7에서 409 `RESOURCE_INACTIVE`).
  - `GET /api/resources/{id:int}/schedule?date=`: `date`가 없으면 `KoreanTime.Today`. 비활성 자원도 시간표는 보여준다(404는 자원이 없을 때만). 해당 자원·날짜의 유효한 예약을 `StartTime` 순으로 돌려준다. `IsMine`은 `UserId == 현재 사용자`이고, `ReservationId`는 본인 예약일 때만 넣는다.

- [ ] **Step 1: DTO와 컨트롤러 구현.** 현재 사용자 Id는 `User.FindFirstValue(ClaimTypes.NameIdentifier)`로 구한다.
- [ ] **Step 2: `.http`에 요청 3개 추가**
- [ ] **Step 3: curl로 확인** (Task 5 Step 6처럼 로그인해서 쿠키 `c.txt` 사용)

```bash
curl -s -b c.txt "$API/api/resources"                       # 5개, 회의실 3개 다음 장비 2개
curl -s -b c.txt "$API/api/resources?type=2"                # 빔프로젝터, 노트북
curl -s -b c.txt -o /dev/null -w "%{http_code}\n" "$API/api/resources/999"   # 404, 본문 code = NOT_FOUND
curl -s -b c.txt "$API/api/resources/1/schedule?date=2026-12-31"             # items = []
curl -s -b c.txt -o /dev/null -w "%{http_code}\n" "$API/api/resources/1/schedule?date=abc"  # 400
```

- [ ] **Step 4: Commit** — `"feat(api): add resource list, detail and daily schedule endpoints"`

---

### Task 7: Api — 예약 생성 (규칙 검증 + 동시성 재시도)

**Files:**
- Create: `src/Booking.Shared/Dtos/ReservationDtos.cs`, `src/Booking.Api/Services/ReservationService.cs`, `src/Booking.Api/Controllers/ReservationsController.cs`
- Modify: `src/Booking.Api/Program.cs` (`AddScoped<ReservationService>()`), `src/Booking.Api/Booking.Api.http`

**Interfaces:**
- Consumes: `ReservationTimeRules`, `ReservationScheduleRules`, `ReservationOverlap`, `KoreanTime`, `Result<T>`, `ApiError`, `ToProblem`
- Produces (Shared):
  - `public sealed class CreateReservationRequest`: `[Range(1, int.MaxValue)] int ResourceId`, `DateOnly Date`, `TimeOnly StartTime`, `TimeOnly EndTime`, `[Required(ErrorMessage = "사용 목적을 입력해 주세요.")] [StringLength(200, ErrorMessage = "사용 목적은 200자 이하로 입력해 주세요.")] string Purpose = ""`. 화면 폼에서 값을 바꿔야 하므로 `get; set;` 속성으로 만든다.
  - `public sealed record ReservationDto(int Id, int ResourceId, string ResourceName, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string Purpose, bool IsCancelled);`
- Produces (API):
  - `ReservationService(AppDbContext db, TimeProvider time)`
  - `Task<Result<ReservationDto>> CreateAsync(string userId, CreateReservationRequest request, CancellationToken ct)`
  - `POST /api/reservations` → 성공 201 + `ReservationDto`, 실패 `ToProblem`

- [ ] **Step 1: `CreateAsync` 구현** — 스펙 4장의 순서를 그대로 따른다.

```
violation = ReservationTimeRules.Check(start, end)                       → 400
violation ??= ReservationScheduleRules.Check(date, start, KoreanTime.Now(time)) → 400
for attempt in 1..3:
    resource = Resources.SingleOrDefault(Id)          // 추적 상태로, 반드시 예약보다 먼저 읽는다
    null → 404 NOT_FOUND (ResourceNotFound)
    !resource.IsActive → 409 RESOURCE_INACTIVE
    sameDay = Reservations.AsNoTracking().Where(ResourceId, Date, CancelledAt == null)
    conflict = ReservationOverlap.FindConflict(sameDay, start, end) → 409 RESERVATION_OVERLAP (ConflictMessage)
    Reservations.Add(new 예약 { CreatedAt = time.GetUtcNow(), Purpose = request.Purpose.Trim() })
    resource.ReservationVersion = Guid.NewGuid()
    try SaveChangesAsync → Ok(dto)
    catch DbUpdateConcurrencyException → ChangeTracker.Clear(); 다음 시도
→ 409 CONCURRENT_UPDATE
```

- [ ] **Step 2: 컨트롤러 구현** — `[ApiController] [Authorize] [Route("api/reservations")]`. `POST`는 성공하면 `StatusCode(201, dto)`, 실패하면 `this.ToProblem(result.Error)`를 돌려준다.
- [ ] **Step 3: 테스트 실행** — `dotnet test` → 기존 단위 테스트가 모두 통과한다(회귀 확인).
- [ ] **Step 4: curl로 확인** (로그인 쿠키 사용. `D`는 내일 날짜 `yyyy-MM-dd`)

```bash
body() { echo "{\"resourceId\":1,\"date\":\"$D\",\"startTime\":\"$1\",\"endTime\":\"$2\",\"purpose\":\"$3\"}"; }
curl -s -b c.txt -w "\n%{http_code}\n" -X POST "$API/api/reservations" -H "Content-Type: application/json" -d "$(body 10:00:00 11:00:00 주간회의)"  # 201
curl -s -b c.txt -X POST "$API/api/reservations" -H "Content-Type: application/json" -d "$(body 10:30:00 11:30:00 회의)"   # 409, code RESERVATION_OVERLAP, detail "10:00~11:00에 이미 예약이 있습니다."
curl -s -b c.txt -w "\n%{http_code}\n" -X POST "$API/api/reservations" -H "Content-Type: application/json" -d "$(body 11:00:00 12:00:00 회의)"  # 201 (딱 붙음)
curl -s -b c.txt -X POST "$API/api/reservations" -H "Content-Type: application/json" -d "$(body 08:30:00 09:30:00 회의)"   # 400 OUTSIDE_BUSINESS_HOURS
curl -s -b c.txt -X POST "$API/api/reservations" -H "Content-Type: application/json" -d "$(body 13:00:00 14:00:00 '   ')"  # 400, errors.Purpose
curl -s -b c.txt -X POST "$API/api/reservations" -H "Content-Type: application/json" -d '{"resourceId":999,"date":"'$D'","startTime":"13:00:00","endTime":"14:00:00","purpose":"x"}'  # 404 NOT_FOUND
```

- [ ] **Step 5: Commit** — `"feat(api): create reservation with rule checks and optimistic concurrency"`

---

### Task 8: Api — 내 예약 목록과 취소(R8)

**Files:**
- Modify: `src/Booking.Api/Services/ReservationService.cs`, `src/Booking.Api/Controllers/ReservationsController.cs`, `src/Booking.Api/Booking.Api.http`

**Interfaces:**
- Produces:
  - `Task<IReadOnlyList<ReservationDto>> GetMineAsync(string userId, CancellationToken ct)`: `Date ≥ KoreanTime.Today`, 취소 포함, `Date` → `StartTime` 순
  - `Task<Result> CancelAsync(int reservationId, string userId, CancellationToken ct)`: 확인 순서는 404(`ReservationNotFound`) → 403 `FORBIDDEN`(`NotOwner`) → 409 `ALREADY_CANCELLED` → 409 `ALREADY_STARTED`(`Date.ToDateTime(StartTime) > KoreanTime.Now`가 아니면). 통과하면 `CancelledAt = time.GetUtcNow()`. 버전은 바꾸지 않는다. (관리자 예외는 2단계)
  - `GET /api/reservations/mine` → 200
  - `POST /api/reservations/{id:int}/cancel` → 204 또는 `ToProblem`

- [ ] **Step 1: 서비스와 컨트롤러 구현**
- [ ] **Step 2: curl로 확인** — 사용자 2명으로 확인한다. user1은 쿠키 `c.txt`, user2(`user2@test.local` / `Test1234!`)는 Task 5 Step 6과 같은 방법으로 가입·로그인해서 쿠키 `c2.txt`를 만든다. `<id>`는 `mine` 응답의 예약 Id다.

```bash
curl -s -b c.txt "$API/api/reservations/mine"                       # Task 7에서 만든 2건, isCancelled=false
curl -s -b c.txt -o /dev/null -w "%{http_code}\n" -X POST "$API/api/reservations/<id>/cancel"   # 204
curl -s -b c.txt -X POST "$API/api/reservations/<id>/cancel"         # 409 ALREADY_CANCELLED
curl -s -b c2.txt -X POST "$API/api/reservations/<user1의 다른 id>/cancel"   # 403 FORBIDDEN (user2 쿠키)
curl -s -b c.txt -o /dev/null -w "%{http_code}\n" -X POST "$API/api/reservations/99999/cancel" # 404
curl -s -b c.txt "$API/api/resources/1/schedule?date=$D"            # 취소한 예약은 빠지고, isMine=true, reservationId 있음
curl -s -b c2.txt "$API/api/resources/1/schedule?date=$D"           # 같은 예약이 isMine=false, reservationId=null, 이메일 없음
```

- [ ] **Step 3: Commit** — `"feat(api): list my reservations and cancel (R8)"`

---

### Task 9: Client — API 연결, 로그인 상태, 로그인·회원가입 화면

**Files:**
- Create: `src/Booking.Client/Services/CookieHandler.cs`, `Services/ApiResult.cs`, `Services/ApiClient.cs`, `Auth/CookieAuthenticationStateProvider.cs`, `Shared/RedirectToLogin.razor`, `Shared/ErrorAlert.razor`, `Pages/Login.razor`, `Pages/Register.razor`, `wwwroot/appsettings.Development.json`
- Modify: `Program.cs`, `App.razor`, `_Imports.razor`, `Layout/NavMenu.razor`, `Layout/MainLayout.razor`, `wwwroot/appsettings.json`(없으면 생성)
- Delete: `Pages/Counter.razor`, `Pages/Weather.razor`, `wwwroot/sample-data/`

**Interfaces:**
- Consumes: `/api/auth/*` (Task 5), `MeDto`, `CredentialsRequest`
- Produces:
  - `public sealed record ApiErrorInfo(int Status, string? Code, string Message, IReadOnlyDictionary<string, string[]>? FieldErrors);`
  - `ApiResult<T>`(`IsSuccess`, `T? Value`, `ApiErrorInfo? Error`)와 `ApiResult`(값 없음)
  - `CookieHandler : DelegatingHandler`: `SetBrowserRequestCredentials(BrowserRequestCredentials.Include)`, 헤더 `X-Requested-With: XMLHttpRequest`
  - `CookieAuthenticationStateProvider : AuthenticationStateProvider`
    - `GetAuthenticationStateAsync()`: `GET /api/auth/me`. 200이면 `Name`·`Email`·`Role` 클레임을 담은 인증 사용자, 그 밖에는 익명. 결과를 캐시한다.
    - `void NotifyAuthenticationChanged()`: 캐시를 지우고 상태 변경 알림
    - `void MarkSignedOut()`: 익명으로 바꾸고 알림
  - `ApiClient(HttpClient http, CookieAuthenticationStateProvider auth, NavigationManager nav)`: 이번 Task에서는 `LoginAsync(CredentialsRequest)`, `RegisterAsync(CredentialsRequest)`, `LogoutAsync()`를 만든다. 나머지 메서드는 Task 10~12에서 같은 규칙으로 추가한다.
    - 실패 응답 본문을 ProblemDetails로 읽는다: `detail` → `Message`, `code` → `Code`, `errors` → `FieldErrors`.
    - 네트워크 예외(`HttpRequestException`) → `Status 0`, `Message = "서버에 연결할 수 없습니다. 잠시 후 다시 시도해 주세요."`
    - 500 이상 → `Message = "잠시 후 다시 시도해 주세요."`
    - `/api/auth/*`가 아닌 요청이 401을 받으면 `auth.MarkSignedOut()` 후 `nav.NavigateTo("/login")`
  - `<ErrorAlert Error="ApiErrorInfo?" />`: null이면 아무것도 그리지 않는다. 아니면 `alert alert-danger` 안에 `Message`와 `FieldErrors`의 모든 문구를 표시한다.
  - 설정: `wwwroot/appsettings.json`은 `{ "ApiBaseAddress": "" }`, `appsettings.Development.json`은 `{ "ApiBaseAddress": "<Api launchSettings.json의 https applicationUrl>/" }`. 값이 비어 있으면 `builder.HostEnvironment.BaseAddress`를 쓴다.

- [ ] **Step 1: `Program.cs` 등록**
  - `AddTransient<CookieHandler>()`, `AddHttpClient("Api", c => c.BaseAddress = ...).AddHttpMessageHandler<CookieHandler>()`
  - `AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("Api"))`
  - `AddAuthorizationCore()`, `AddCascadingAuthenticationState()`
  - `AddScoped<CookieAuthenticationStateProvider>()`, `AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<CookieAuthenticationStateProvider>())`
  - `AddScoped<ApiClient>()`
- [ ] **Step 2: `App.razor`** — `RouteView`를 `AuthorizeRouteView`로 바꾼다. `NotAuthorized`는 인증되지 않았으면 `<RedirectToLogin />`(→ `/login`), 인증됐으면 `<p>권한이 없습니다.</p>`
- [ ] **Step 3: 로그인 화면 `/login`** — 이메일, 비밀번호, "로그인" 버튼(전송 중에는 비활성). 성공하면 `NotifyAuthenticationChanged()` 후 `/`로 이동. 실패 문구:
  - 401이고 `detail == "LockedOut"`: `로그인 시도가 너무 많습니다. 잠시 후 다시 시도해 주세요.`
  - 그 밖의 401: `이메일 또는 비밀번호가 올바르지 않습니다.`
  - "회원가입" 링크를 둔다.
- [ ] **Step 4: 회원가입 화면 `/register`** — 이메일, 비밀번호, 비밀번호 확인(불일치하면 `비밀번호가 서로 다릅니다.`, 제출 안 함). 성공하면 같은 값으로 자동 로그인한 뒤 `/`로 이동. 실패하면 `<ErrorAlert>`로 서버의 한국어 `FieldErrors`를 표시한다.
- [ ] **Step 5: 레이아웃** — `NavMenu`
  - 로그인 상태(`AuthorizeView`): "자원 목록"(`/`), "내 예약"(`/my`), 이메일, "로그아웃" 버튼(`LogoutAsync` → `MarkSignedOut` → `/login`)
  - 로그아웃 상태: "로그인", "회원가입"
  - 템플릿의 Counter와 Weather 메뉴는 지운다. `Home.razor`는 Task 10에서 `Resources.razor`로 바꾸기 전까지 `@attribute [Authorize]`만 붙여 둔다.
- [ ] **Step 6: 브라우저로 확인** — Api(`--launch-profile https`)와 Client(`dotnet run --project src/Booking.Client`)를 실행하고, Client 주소를 연다.
  1. `/`에 들어가면 `/login`으로 이동한다.
  2. 회원가입에서 비밀번호 `short`를 넣으면 한국어 오류가 보인다.
  3. 정상 가입 → 자동 로그인 → `/`, 메뉴에 이메일이 보인다.
  4. 로그아웃 → `/login`
  5. 틀린 비밀번호 → `이메일 또는 비밀번호가 올바르지 않습니다.`
  6. 개발자 도구 콘솔에 CORS 오류가 없다.
- [ ] **Step 7: Commit** — `"feat(client): add cookie auth state, api client, login and register pages"`

---

### Task 10: Client — 자원 목록과 하루 시간표

**Files:**
- Create: `src/Booking.Shared/ScheduleSlots.cs`, `src/Booking.Client/Pages/Resources.razor`, `src/Booking.Client/Pages/Schedule.razor`
- Delete: `src/Booking.Client/Pages/Home.razor`
- Modify: `src/Booking.Client/Services/ApiClient.cs`
- Test: `tests/Booking.Api.Tests/Unit/ScheduleSlotsTests.cs`

**Interfaces:**
- Consumes: `GET /api/resources`, `GET /api/resources/{id}/schedule` (Task 6)
- Produces:
  - Shared: `public enum SlotState { Free, Taken, Mine }`, `public sealed record SlotView(TimeOnly Start, TimeOnly End, SlotState State, int? ReservationId);`, `public static class ScheduleSlots { public static IReadOnlyList<SlotView> Build(IReadOnlyList<ScheduleItemDto> items); }`
    - `OpenTime`부터 `CloseTime`까지 `SlotMinutes` 간격으로 18칸을 만든다.
    - 칸 시작 시각이 예약 범위(`Start ≤ 칸 시작 < End`) 안이면 `Mine` 또는 `Taken`이고, `Mine`이면 `ReservationId`를 채운다.
  - `ApiClient.GetResourcesAsync(ResourceType? type) : Task<ApiResult<List<ResourceDto>>>`
  - `ApiClient.GetScheduleAsync(int resourceId, DateOnly date) : Task<ApiResult<ResourceScheduleDto>>` (날짜는 `yyyy-MM-dd` InvariantCulture)

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using Booking.Shared;

namespace Booking.Api.Tests.Unit;

public class ScheduleSlotsTests
{
    [Fact]
    public void Build_NoItems_Returns18FreeSlots()
    {
        var slots = ScheduleSlots.Build([]);
        Assert.Equal(18, slots.Count);
        Assert.Equal(new TimeOnly(9, 0), slots[0].Start);
        Assert.Equal(new TimeOnly(9, 30), slots[0].End);
        Assert.Equal(new TimeOnly(17, 30), slots[^1].Start);
        Assert.Equal(new TimeOnly(18, 0), slots[^1].End);
        Assert.All(slots, s => Assert.Equal(SlotState.Free, s.State));
    }

    [Fact]
    public void Build_MarksTakenAndMine()
    {
        var slots = ScheduleSlots.Build([
            new ScheduleItemDto(new(10, 0), new(11, 0), IsMine: false, ReservationId: null),
            new ScheduleItemDto(new(13, 0), new(13, 30), IsMine: true, ReservationId: 42),
        ]);
        SlotView At(int h, int m) => slots.Single(s => s.Start == new TimeOnly(h, m));
        Assert.Equal(SlotState.Taken, At(10, 0).State);
        Assert.Equal(SlotState.Taken, At(10, 30).State);
        Assert.Equal(SlotState.Free, At(11, 0).State);
        Assert.Equal(SlotState.Mine, At(13, 0).State);
        Assert.Equal(42, At(13, 0).ReservationId);
        Assert.Equal(SlotState.Free, At(13, 30).State);
    }
}
```

- [ ] **Step 2: 실패 확인** — `dotnet test --filter "FullyQualifiedName~ScheduleSlotsTests"` → 컴파일 실패
- [ ] **Step 3: `ScheduleSlots` 구현** → 같은 명령으로 2 Passed
- [ ] **Step 4: 자원 목록 `/`** (`@attribute [Authorize]`)
  - 필터 버튼: 전체 / 회의실 / 장비
  - 자원 카드: 이름, 종류(`회의실`/`장비`), 회의실이면 `N인`, 위치. 카드를 누르면 `/resources/{id}`
  - 오류는 `<ErrorAlert>`로 표시
- [ ] **Step 5: 하루 시간표 `/resources/{Id:int}`** (`@attribute [Authorize]`, `[SupplyParameterFromQuery] string? Date`)
  - `Date`를 `yyyy-MM-dd`로 해석하지 못하면 오늘(`DateOnly.FromDateTime(DateTime.Now)`)을 쓴다.
  - 날짜를 바꾸면 `?date=`로 이동한다.
  - 18칸 표: `09:00~09:30` 형식.
    - `Free`: "예약하기" 링크(`/reserve?resourceId={Id}&date={yyyy-MM-dd}&start={HH:mm}`)
    - `Taken`: "예약됨"(회색)
    - `Mine`: "내 예약"(강조)
  - 404 응답이면 `<ErrorAlert>`에 `자원을 찾을 수 없습니다.`와 함께 "목록으로" 링크를 표시한다.
- [ ] **Step 6: 브라우저로 확인**
  1. 목록에 5개가 보이고 필터가 동작한다.
  2. 회의실 A의 내일 시간표에 Task 7·8에서 만든 예약이 "내 예약"으로 보인다. 다른 계정으로 로그인하면 "예약됨"으로 보인다.
  3. `/resources/999` → `자원을 찾을 수 없습니다.`
  4. `/resources/1?date=abc` → 오늘 날짜 시간표
- [ ] **Step 7: Commit** — `"feat(client): add resource list and daily schedule pages"`

---

### Task 11: Client — 예약 만들기 화면

**Files:**
- Create: `src/Booking.Client/Pages/Reserve.razor`
- Modify: `src/Booking.Client/Services/ApiClient.cs`

**Interfaces:**
- Consumes: `CreateReservationRequest`, `ReservationTimeRules`, `ReservationPolicy`, `GET /api/resources/{id}`, `POST /api/reservations`
- Produces:
  - `ApiClient.GetResourceAsync(int id) : Task<ApiResult<ResourceDto>>`
  - `ApiClient.CreateReservationAsync(CreateReservationRequest request) : Task<ApiResult<ReservationDto>>`

- [ ] **Step 1: 화면 `/reserve`** (`@attribute [Authorize]`, 쿼리 `int? ResourceId`, `string? Date`, `string? Start`)
  - `ResourceId`가 없거나 자원 조회가 실패하면 `자원을 찾을 수 없습니다.`와 "목록으로" 링크만 보여준다.
  - 기본값:
    - 날짜는 쿼리 값을 해석하고, 해석하지 못하면 오늘
    - 시작은 쿼리 값이 09:00~17:30 사이 30분 단위면 그 값, 아니면 09:00
    - 종료는 시작 + 30분
  - 제목: `{자원 이름} 예약`
- [ ] **Step 2: 폼** — `EditForm` + `DataAnnotationsValidator`
  - `InputDate<DateOnly>`
  - 시작 `<select>`: 09:00~17:30, 종료 `<select>`: 09:30~18:00, 모두 30분 간격
  - 사용 목적 `InputText` + `ValidationMessage`
  - 값이 바뀔 때마다 `ReservationTimeRules.Check`의 `Message`를 시간 선택 아래에 표시한다. 위반이 있거나 전송 중이면 제출 버튼을 비활성화한다.
- [ ] **Step 3: 제출**
  - 성공: `/my`로 이동
  - 실패: 폼 위에 `<ErrorAlert>`로 서버 `detail`과 `FieldErrors`를 표시한다. 버튼은 다시 활성화한다.
- [ ] **Step 4: 브라우저로 확인**
  1. 시간표의 빈 칸 → 값이 채워진 폼 → 제출 → `/my`에 새 예약이 보인다.
  2. 같은 칸을 다시 예약 → `HH:mm~HH:mm에 이미 예약이 있습니다.`
  3. 종료를 시작보다 이르게 고르면 즉시 `종료 시각은 시작 시각보다 늦어야 합니다.`가 보이고 버튼이 비활성화된다.
  4. 오늘 지난 시각 칸 → `이미 지난 시각은 예약할 수 없습니다.`
  5. 사용 목적을 비우면 `사용 목적을 입력해 주세요.`
  6. `/reserve?resourceId=abc&start=25:00` → `자원을 찾을 수 없습니다.` / `/reserve?resourceId=1&start=25:00` → 시작 09:00
  7. 제출 버튼을 빠르게 두 번 눌러도 예약이 1건만 생긴다.
  8. 다른 탭에서 로그아웃한 뒤 제출 → `/login`으로 이동한다.
- [ ] **Step 5: Commit** — `"feat(client): add reservation form with shared time rules"`

---

### Task 12: Client — 내 예약 화면

**Files:**
- Create: `src/Booking.Client/Pages/MyReservations.razor`
- Modify: `src/Booking.Client/Services/ApiClient.cs`

**Interfaces:**
- Consumes: `GET /api/reservations/mine`, `POST /api/reservations/{id}/cancel` (Task 8)
- Produces: `ApiClient.GetMyReservationsAsync() : Task<ApiResult<List<ReservationDto>>>`, `ApiClient.CancelReservationAsync(int id) : Task<ApiResult>`

- [ ] **Step 1: 화면 `/my`** (`@attribute [Authorize]`)
  - 표: 날짜, 시간(`HH:mm~HH:mm`), 자원 이름, 사용 목적, 상태(`예약됨`/`취소됨`)
  - 취소되지 않은 예약에는 "취소" 버튼(전송 중에는 비활성). 성공하면 목록을 다시 불러온다. 실패하면 `<ErrorAlert>`
  - 예약이 없으면 `예정된 예약이 없습니다.`와 "자원 목록" 링크를 표시한다.
- [ ] **Step 2: 브라우저로 확인**
  1. 취소 → 상태가 `취소됨`이 되고, 시간표에서 해당 칸이 빈 칸이 된다.
  2. 이미 시작된 예약을 취소하면 `이미 시작된 예약은 취소할 수 없습니다.`가 나온다. 확인 방법: 오늘 곧 시작할 칸을 예약하고, 시작 시각이 지난 뒤 취소를 누른다.
- [ ] **Step 3: Commit** — `"feat(client): add my reservations page with cancel"`

---

### Task 13: README 초안, 전체 확인, GitHub 공개

**Files:**
- Create: `README.md`

- [ ] **Step 1: README 초안** — 들어갈 절:
  - 소개(한 문단)
  - 기술 스택과 공고 키워드 대응(스펙 0장 표)
  - 구조 그림(스펙 2장)
  - 예약 규칙 요약(R1~R8)
  - 개발 환경 실행 방법(Task 0 Step 1, Task 4 Step 1·2, 두 프로젝트 실행)
  - 테스트 실행(`dotnet test`)
  - 진행 단계(1단계 완료, 2·3단계 예정)
  - 수동 확인 체크리스트(Task 9~12의 브라우저 확인 항목)
  - 알려진 한계(스펙 11장)
  - 비밀 값이나 개인 정보는 넣지 않는다.
- [ ] **Step 2: 전체 확인** — Run: `dotnet build && dotnet test` → Expected: 경고 없이 빌드되고, 단위 테스트 32개가 모두 Passed. 브라우저에서 1단계 완료 조건 흐름을 처음부터 끝까지 한 번 실행한다.
- [ ] **Step 3: 비밀 값 점검** — Run: `git grep -n -i "password=" -- ':!*.md' ':!*.http'` → Expected: 결과 없음
- [ ] **Step 4: Commit** — `"docs: add README draft for stage 1"`
- [ ] **Step 5 (사용자 확인 필요): GitHub 공개** — 저장소 이름과 공개 여부를 사용자에게 확인한 뒤에만 진행한다. `gh repo create <이름> --public --source . --push` (또는 사용자가 만든 저장소에 `git remote add origin ...` + `git push -u origin main`). 이 단계 전에는 push하지 않는다.
