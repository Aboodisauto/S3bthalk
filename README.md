# S3bthalk

A learning-platform API for students, courses, lessons and learning content (videos, PDFs, images and text), built with **ASP.NET Core (.NET 10)** and **EF Core / SQL Server** in a clean 3-layer architecture — with JWT authentication, ownership-based authorization, enrollment validity enforcement, and a persistent security audit log.

> Database-first project: the EF Core model is scaffolded from an existing SQL Server database (`S3bthalkDB`). There are no EF migrations — schema lives in the database and is changed with SQL scripts kept locally by the project owner.

---

## Table of contents

- [Features](#features)
- [Tech stack](#tech-stack)
- [Project structure](#project-structure)
- [Getting started](#getting-started)
- [Authentication & authorization](#authentication--authorization)
- [The enrollment validity rule](#the-enrollment-validity-rule)
- [API reference](#api-reference)
- [Audit logging](#audit-logging)
- [Error model](#error-model)
- [Development summary](#development-summary)
- [Conventions](#conventions)
- [Known limitations & roadmap](#known-limitations--roadmap)

---

## Features

- **Authentication** — BCrypt password hashing, JWT access tokens, persisted refresh tokens, per-IP rate limiting on login/register.
- **Student accounts** — self-registration, staff roster per course, staff find-student summary with enrollments, owner/staff profile reads, transactional account deletion.
- **Courses** — staff catalogue of all courses, student browsing of published courses, a student's active enrolled courses, enrollment/access checks, self-purchase with wallet + optional prepaid code, staff partial updates (PATCH), and soft deletion (deactivation).
- **Prepaid codes** — student-only pre-purchase check: exists? free (100%) or percentage discount? for which course? already used by you?
- **Lessons & learning content** — slim course-contents preview, gated content URLs (valid enrollment + prerequisite exam), lesson view recording with `MaxViews` enforcement, staff lesson create/update/delete.
- **Security audit trail** — every login attempt, authorization denial, anonymous hit on a protected endpoint and rate-limited request is persisted in `AuditLogs` and reviewable via a staff-only endpoint.

## Tech stack

| Layer | Technology |
|---|---|
| API | ASP.NET Core Web API (.NET 10), Swagger/OpenAPI (Development only) |
| Auth | JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`), BCrypt.Net-Next |
| Data | EF Core 10 + SQL Server (`Microsoft.EntityFrameworkCore.SqlServer`) |
| Language | C# (nullable reference types, primary constructors, XML documentation) |

## Project structure

```
S3bthalk/
├── S3bthalk/                     # API (Web SDK)
│   ├── Controllers/              # Auth, Students, Courses, Lessons, PrepaidCodes, AuditLogs
│   ├── Middleware/               # AuditMiddleware (401/403/429 capture)
│   ├── Policies/                 # StudentOwnership authorization policy
│   ├── Extensions/               # DI registrations (AddS3bthalkServices)
│   └── Helpers/                  # ServiceResult → HTTP mapping, JSON options
├── S3bthalkServiceLayer/         # Business logic
│   ├── Services/                 # AuthService, StudentServices, CourseService, LessonService, AuditService, TokenService
│   ├── DTOs/                     # Auth, Students, Courses, Lessons, PrepaidCodes, Audit
│   └── Helpers/                  # DbErrorHelper, FailureLogger, EnrollmentValidity, StringExtensions
└── S3bthalDataAccessLayer/       # EF Core entities + DbContext (database-first)
    └── Models/
```

Dependencies flow one way: **API → ServiceLayer → DataAccessLayer**.

## Getting started

### Prerequisites

- .NET 10 SDK
- SQL Server with a provisioned `S3bthalkDB` database matching the EF model (this repo is database-first; the database itself is not shipped in the repository)

### Configuration

In `S3bthalk/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "S3bthalkDB": "server=.;database=S3bthalkDB;Integrated Security=True"
  },
  "Jwt": {
    "SecretKey": "<at least 32 bytes — HS256 requirement>",
    "Issuer": "S3bthalk",
    "Audience": "S3bthalkClients",
    "ExpiryMinutes": 480
  }
}
```

If your database predates the audit feature, create the audit table once:

```sql
CREATE TABLE dbo.AuditLogs (
    id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
    CreatedAt datetime NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT (GETDATE()),
    EventType nvarchar(50) NOT NULL,
    Outcome nvarchar(20) NOT NULL,
    StatusCode int NOT NULL,
    Reason nvarchar(200) NULL,
    ActorPersonId int NULL, ActorEmail nvarchar(50) NULL, TargetEmail nvarchar(50) NULL,
    TargetType nvarchar(100) NULL, TargetId int NULL,
    SourceIp nvarchar(45) NULL, UserAgent nvarchar(500) NULL,
    HttpMethod nvarchar(10) NOT NULL, RequestPath nvarchar(500) NOT NULL,
    Details nvarchar(1000) NULL
);
CREATE NONCLUSTERED INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs (CreatedAt DESC);
CREATE NONCLUSTERED INDEX IX_AuditLogs_EventType_CreatedAt ON dbo.AuditLogs (EventType, CreatedAt DESC);
CREATE NONCLUSTERED INDEX IX_AuditLogs_Actor_CreatedAt ON dbo.AuditLogs (ActorPersonId, CreatedAt DESC);
CREATE NONCLUSTERED INDEX IX_AuditLogs_TargetEmail_CreatedAt ON dbo.AuditLogs (TargetEmail, CreatedAt DESC);
CREATE NONCLUSTERED INDEX IX_AuditLogs_SourceIp_CreatedAt ON dbo.AuditLogs (SourceIp, CreatedAt DESC);
```

### Run

```bash
dotnet restore S3bthalk/S3bthalk.slnx
dotnet build S3bthalk/S3bthalk.slnx
dotnet run --project S3bthalk/S3bthalk.csproj --launch-profile http   # http://localhost:5221
```

### CI (GitHub Actions)

`.github/workflows/build.yml` runs on every push/PR to `main` (Windows runner, .NET 10): restore → Release build → publish, uploading the publish output as the `publish-output` artifact (7-day retention). There is **no deploy job yet** — add one (Azure App Service / VPS over SSH / Docker + GHCR) once a hosting target is chosen, with the target's credentials as repository secrets (connection string + JWT secret belong in host configuration/secrets, not in `appsettings.json`).

Swagger UI is available in Development at `/swagger`. Launch the app **from the `S3bthalk/` project folder** so `appsettings.json` is found.

---

## Authentication & authorization

- `POST /api/Auth/login` returns a signed JWT plus a persisted opaque refresh token (7-day lifetime in `RefreshTokens`), the expiry, and the resolved `studentId` / `staffId`.
- JWT claims: `sub`/`PersonId`, `email`, `jti`, and — when applicable — `StudentId`, `StaffId`, `StaffType`, and a `Student`/`Staff` role.
- A **fallback authorization policy** requires an authenticated user on every endpoint unless marked `[AllowAnonymous]` (only `login` and `register`).
- **`StudentOwnership` policy**: staff may act on any student; a student only when the route `studentId` matches their claim. Fails closed. Services re-check ownership/staff independently (defense in depth).
- **Rate limiting**: login and register are limited to 10 requests/minute per source IP (fixed window) → `429`.
- Inactive staff accounts are rejected at login. Login failure responses are generic (`Invalid email or password`) so they never reveal whether an email exists, while the audit log records the detailed reason.

## The enrollment validity rule

One rule is shared by every access decision (`EnrollmentValidity` helper):

> **Computed expiry = `EnrolledAt + Courses.ValidityDays`.** If `ValidityDays` is null, the stored `Enrollments.ExpiresAt` is used; if that is null too, the enrollment **never expires**.

An enrollment grants access when the student is `active`, the course is published, the enrollment flag `IsActive` is set, and the computed expiry has not passed. When an access check finds an **expired** enrollment, it lazily deactivates it (`Enrollments.IsActive = false`, idempotent conditional update) — reversibly-denied states (banned student, unpublished course) never flip the flag. All timestamps are the database's naive local `datetime` values, so comparisons use `DateTime.Now`.

---

## API reference

**Base:** `/api` · **Auth header:** `Authorization: Bearer <token>` (except login/register) · **Errors:** plain-text message with the mapped status (see [Error model](#error-model)).

### Auth

| Method & route | Access | Description |
|---|---|---|
| `POST /api/Auth/login` | Public, rate-limited | `{ email, password }` → access token, refresh token, `expiresAt`, `studentId`, `staffId`. Generic `401` on any credential failure. |
| `POST /api/Auth/register` | Public, rate-limited | Registers a student (person + profile, status `pending_otp`, wallet 0) and returns the created student's information. Phones are Egyptian (`+20…`/`01…`, normalized to `+20…`), national number is 14 digits, email/phone/national number unique (→ `409`). Student code is derived from the new person id (e.g. `STU-26-000049`). No tokens are issued — log in afterwards. |

```jsonc
// POST /api/Auth/register
{
  "firstName": "Mona", "lastName": "Ali",
  "email": "mona@example.com", "password": "TestPass123!",
  "phoneNumber": "01001234567", "nationalNumber": "30101010000123",
  "governateId": 1, "parentPhoneNumber": "01007654321",
  "grade": 4, "academicTrack": 1
}
// → 200 StudentDataDTO { studentId, studentCode: "STU-26-000049", status: "pending_otp",
//                        studentType: "Online", walletBalance: 0, fullName, email, gradeName, … }
```

### Students

| Method & route | Access | Description |
|---|---|---|
| `GET /api/Students/all/{courseId}?page&pageSize` | Staff | Active students of a course (student `active` + enrollment active + within validity), paged (default 1/50, max 200). `404` unknown course. |
| `GET /api/Students/find/{studentId}` | Staff | Summary of an **active** student with all enrollments and each enrollment's computed validity. `404` unknown, `409` not active. |
| `GET /api/Students/find?studentCode=` | Staff | Same summary, looked up by unique student code. |
| `GET /api/Students/{studentId}` | Owner or staff | The student's own profile data only (no enrollments, no national number). |
| `DELETE /api/Students/{studentId}` | Owner or staff | Deletes the student with attempts/answers, lesson views and enrollments in one transaction; the person row goes too when nothing else references it. |

### Courses

| Method & route | Access | Description |
|---|---|---|
| `GET /api/Courses/all?page&pageSize` | Staff | **All** courses, published or not (full summaries incl. `isPublished`), ordered by grade/name, paged. |
| `GET /api/Courses/published?page&pageSize&name&gradeId&academicTrackId&minPrice&maxPrice&releasedFrom&releasedTo&sortBy` | Student or staff | Published catalogue for browsing, with optional filters (name contains, grade, academic track, price range, release-date range over `CreatedAt`) and ordering (`name` default / `price` / `newest` / `oldest`). Cards carry `courseId, name, thumbnailUrl, price, validityDays` (`null` = valid forever), grade/track ids + names and `createdAt`, paged. Invalid ranges/ordering → `400`. |
| `GET /api/Courses/{courseId}` | Student (published only) or staff (any) | Course details page: full course info plus `lessonsCount`/`freePreviewLessonsCount` and, for student callers, their `isEnrolled`/`hasAccess` (drives Buy vs Open). Unpublished course for a student → `404`. |
| `GET /api/Courses/student/{studentId}` | Owner or staff | Published courses the student is actively enrolled in and within validity, with computed expiry and remaining days. Non-active student → `409`. |
| `GET /api/Courses/student/{studentId}/access/{courseId}` | Owner or staff | The single enrollment check. Always `200` with `isEnrolled` + `enrollmentId` (a currently valid, flagged-active unexpired enrollment exists — use for Buy/Enrolled UI toggles; expired-only history → `isEnrolled: false`) and `hasAccess` + `reason` (`Active`, `StudentNotActive`, `CourseInactive`, `NotEnrolled`, `EnrollmentInactive`, `Expired`) for "can I learn now?", plus expiry/remaining-days when enrolled. Unknown student/course → `404`. |
| `POST /api/Courses/{courseId}/purchase` | Student (self only) | Buy a published course: `{ paymentMethodId, prepaidCodeNumber? }`. An optional prepaid code discounts first (percentage or free, course-bound codes only for their course, once per student), the remainder is deducted from the student's wallet and the active enrollment created — atomically in one transaction. Already validly enrolled → `409` (no double charge); expired enrollments are deactivated in-transaction so repurchase works. Returns a receipt (paid amount, remaining wallet balance, computed expiry). Staff tokens → `403`. |
| `PATCH /api/Courses/{courseId}` | Staff | Partial update (omitted/blank = unchanged; `validityDays: 0` clears the window to "never expires"). Unknown grade/track → `400`, duplicate (grade, name) → `409`. Returns the updated summary. |
| `DELETE /api/Courses/{courseId}` | Staff | Soft delete: sets `IsPublished = false`. Enrollments/lessons are preserved; the course leaves active lists and fails access checks. Idempotent. |

```jsonc
// GET /api/Courses/student/7/access/1
{ "studentId": 7, "courseId": 1, "courseName": "Mathematics - Secondary I",
  "isEnrolled": true, "enrollmentId": 42,
  "hasAccess": true, "reason": "Active",
  "enrolledAt": "2026-09-01T10:00:00", "expiresAt": "2027-09-01T10:00:00",
  "validityDays": 365, "remainingDays": 300 }
```

### Prepaid codes

| Method & route | Access | Description |
|---|---|---|
| `POST /api/PrepaidCodes/check` | Logged-in student only (staff → `403`, anonymous → `401`) | Read-only pre-purchase check: `{ codeNumber, courseId? }` → `exists`, `isValid`, `reason` (`Valid` / `NotFound` / `Inactive` / `WrongCourse` / `AlreadyRedeemed`), human-readable `message`, `isFree`, `discountPercentage`, code type name, and the course scope (`courseId`/`courseName`, null = any course). A missing code is a successful `200` with `exists: false`. |

**How check + purchase work together:** checking never redeems anything — it just predicts. Purchase re-validates everything (existence, active, course scope, not yet redeemed by you) and is the only operation that records usage, by inserting the enrollment with `CodeID` + `UsedCode = true` in the purchase transaction. There is no counter column on `PrepaidCodes`: "times used" is the count of enrollment rows carrying that `CodeID`. Codes stay active and reusable across students, but each student may redeem a given code once — after a successful purchase, checking it again returns `reason: "AlreadyRedeemed"` with message *"This prepaid code is already used by you."* Because checking holds no reservation, purchase remains the source of truth (e.g. insufficient wallet balance is only detected there).

### Payments — fake gateway (Development only)

No real payment provider is wired in yet. `FakePaymentGateway` (`IExternalPaymentGateway`) simulates charges deterministically so browse → pay → buy → enroll can be tested end to end; Production will bind Paymob/Kashier/Fawry behind the same interface.

| Method & route | Access | Description |
|---|---|---|
| `POST /api/PaymentsDev/charge` | Student (self only), **Development environment only** (else `404`) | Body `{ amount, cardNumber? }`. On fake success the amount is credited to the wallet (atomic update + audit `FakePaymentCredited`); returns `{ provider: "Fake", providerRef, succeeded, status, failureReason, amount, walletBalanceAfter }`. Declines are `200` with `succeeded: false`. Omit the card for success. |
| `GET /api/PaymentsDev/test-cards` | Authenticated, Development only | Lists the deterministic test cards: success `4242 4242 4242 4242`, declined `4000 0000 0000 0002` (`card_declined`), insufficient funds `4000 0000 0000 9995` (`insufficient_funds`), plus the fake webhook signature. |

### Lookups & staff wallet credits

| Method & route | Access | Description |
|---|---|---|
| `GET /api/Lookups/grades` / `academic-tracks` / `payment-methods` | Authenticated | Seeded lookup lists as flat `{ id, name }` pairs in id order — for catalogue filter dropdowns and the purchase `paymentMethodId` picker. |
| `POST /api/Staff/students/{studentId}/wallet-credit` | Staff | Credit a student's wallet by id: `{ amount, reason? }` → receipt with balances before/after; atomic conditional update + audit `StaffWalletCredited`. |
| `POST /api/Staff/students/by-code/{studentCode}/wallet-credit` | Staff | Same credit, locating the student by unique student code (`STU-26-000049`, case-insensitive). Unknown code → `404`. |

### Lessons & learning content

| Method & route | Access | Description |
|---|---|---|
| `GET /api/Lessons/course/{courseId}` | Staff; enrolled student = all lessons, non-enrolled = free previews only | **Preview** of a course's contents: lesson name/order/free-preview flag and each content's title, type name and video duration. No URLs, descriptions or limits. Staff and students whose enrollment currently grants access see all lessons; a student who is not (validly) enrolled in a published course sees only its free-preview lessons (pre-purchase browse); a non-active student → `403`, unpublished course → `404`. |
| `GET /api/Lessons/{lessonId}/contents` | Gated (see below) | The actual contents with URLs, in order — what the learner watches/downloads. |
| `POST /api/Lessons/{lessonId}/view` | Student with access | Records one view (increments `LessonViews`), enforcing the lesson's `MaxViews` → `409` when reached. Returns the counter and remaining views. |
| `POST /api/Lessons/course/{courseId}` | Staff | Add a lesson; order auto-assigned after the last lesson when omitted, duplicate order → `409`, prerequisite exam must belong to the same course → `400`. Returns a summary built from the saved entity (no re-query). |
| `PATCH /api/Lessons/{lessonId}` | Staff | Partial update (`requiredExamId: 0` / `maxViews: 0` clear those fields). |
| `DELETE /api/Lessons/{lessonId}` | Staff | Remove a lesson with its contents and views. Refused (`409`) while the lesson still has exams. |

**Content access gate** (course lesson listing, contents + view): enrollment is checked first — staff bypass it; a student with a currently valid enrollment proceeds (and then the lesson's **prerequisite exam, when set, must be passed** — graded attempt scoring at least the exam's passing score); a student without a valid enrollment may still list and open the **free-preview lessons of a published course** (contents included, views recorded like any lesson view), and is denied (`403`) for every other lesson. Expired enrollments encountered during a check are lazily deactivated.

```jsonc
// GET /api/Lessons/2/contents  (student with valid access)
[ { "contentId": 3, "title": "Lesson 2 - Video", "contentTypeId": 1, "contentTypeName": "Video",
    "contentUrl": "https://cdn.example/lessons/2/video.mp4", "orderIndex": 1, "videoDuration": 720, "maxViews": null },
  { "contentId": 4, "title": "Lesson 2 - PDF Notes", "contentTypeId": 2, "contentTypeName": "PDF",
    "contentUrl": "https://cdn.example/lessons/2/notes.pdf", "orderIndex": 2, "videoDuration": null, "maxViews": null } ]
```

### Audit log review

| Method & route | Access | Description |
|---|---|---|
| `GET /api/AuditLogs?eventType&actorPersonId&targetEmail&sourceIp&from&to&page&pageSize` | Staff | Newest-first page of security events. Filters combine with AND. |

## Audit logging

Every security-relevant event is persisted in `AuditLogs`: `LoginSucceeded`, `LoginFailed` (reasons: `WrongPassword`, `UnknownEmail`, `InactiveStaff`), `StudentRegistered`, `AuthenticationFailed` (401s), `AuthorizationDenied` (403s, including the policy name), and `RateLimited` (429s) — with actor id/email snapshot, targeted email, addressed resource, source IP, user-agent, method, path and HTTP status. Passwords and tokens are never stored. Audit writes are best-effort: a failed insert is logged and swallowed so it can never break the audited request.

Useful review queries:

```sql
-- Brute-force suspects: many failures from one IP in the last hour
SELECT SourceIp, COUNT(*) AS Failures FROM dbo.AuditLogs
WHERE EventType = N'LoginFailed' AND CreatedAt >= DATEADD(hour, -1, GETDATE())
GROUP BY SourceIp HAVING COUNT(*) >= 5 ORDER BY Failures DESC;

-- Repeated failures against one account
SELECT TargetEmail, COUNT(*) AS Failures FROM dbo.AuditLogs
WHERE EventType = N'LoginFailed' AND CreatedAt >= DATEADD(hour, -24, GETDATE())
GROUP BY TargetEmail HAVING COUNT(*) >= 5 ORDER BY Failures DESC;
```

## Error model

Services return `ServiceResult`/`ServiceResult<T>`; controllers map codes uniformly:

| Code | Meaning |
|---|---|
| 400 | Validation failed (DTO annotations, unknown lookup ids, invalid paging) |
| 401 | Missing/invalid credentials or token |
| 403 | Authenticated but not allowed (non-staff, non-owner, no lesson access) |
| 404 | Student / course / lesson not found |
| 409 | Conflict (duplicate unique value, non-active student on find, view limit, lesson has exams) |
| 429 | Rate limited (login/register bursts) |
| 500 | Internal error (details logged server-side only; DB constraint violations are translated to 400/409) |

## Development summary

Built incrementally, in order:

1. **Auth foundation** — JWT + BCrypt login with persisted refresh tokens and the `StudentOwnership` policy, restoring a compiling skeleton (services/policies were missing) and fixing an undersized JWT secret.
2. **Student endpoints** — course roster, find-student summary, owner profile, transactional delete.
3. **Course endpoints** — active enrolled courses, enrollment access check with lazy expiry deactivation, PATCH updates, soft delete.
4. **Audit logging** — persistent trail for logins, denials and throttling, plus login/register rate limiting and a staff review endpoint.
5. **Lesson endpoints** — slim course preview, staff lesson CRUD.
6. **Registration & learning flow** — student self-registration, gated lesson contents, prerequisite-exam gating, and view counting with `MaxViews` enforcement.
7. **Course catalogue & purchase** — staff all-courses list, student published-course browsing, and self-purchase (wallet deduction + optional prepaid code, atomically with enrollment creation; repurchase after expiry supported).
8. **Prepaid-code check & enrollment check** — student-only code inspection (free vs. discount, already-used detection with a plain-language message) and a simple `isEnrolled` lookup by student + course.

Every step was verified live against the database with temporary users before cleanup.

## Conventions

- Optimal EF queries: projections of only needed columns, `AsNoTracking` on reads, `AnyAsync` probes, pagination, batched `ExecuteDelete`, no client-side evaluation surprises.
- DTO validation (DataAnnotations) mirrors database column lengths, formats and CHECK constraints; uniqueness/FK problems are also pre-validated and translated from `DbUpdateException` (2601/2627 → 409, 547 → 400).
- Structured logging with `ILogger<T>`: business rejections at Information, write failures at Error, infrastructure failures (DB down/timeout/deadlock) at Critical via `FailureLogger`.
- XML documentation on public APIs; primary-constructor DI with null guards; services registered in `Extensions/ServicesExtensions.cs` as they are implemented, one bit at a time.

## Known limitations & roadmap

- No content CRUD yet — lesson contents are seeded/managed in SQL; `Content.MaxViews` is returned as metadata but not enforced (there is no per-content view tracking table; lesson-level `MaxViews` is enforced).
- No refresh-token exchange/logout endpoint yet (login issues and stores refresh tokens).
- Not yet built: exams/questions/attempts endpoints, people/staff management, and prepaid-code creation/management (codes are seeded in SQL).
- No wallet top-up endpoint yet — new students start with a 0 balance and cannot purchase until funds are added by another channel.
- CORS is present in configuration but not yet wired in the pipeline.
- Secrets currently live in `appsettings.json` (and the scaffolded DbContext carries a hard-coded fallback connection string) — move to environment variables/user-secrets before any public deployment.
- No automated test project yet; verification is done with live integration tests against the database.
