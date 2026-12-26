---
name: s3bthalk-api-feature
description: >-
  Step-by-step runbook for implementing, restoring, or modifying an API endpoint
  and service in S3bthalk across DataAccessLayer, ServiceLayer, and Web API.
  Use when adding controllers, services, DTOs, auth policies, audit events,
  or payment/course/lesson/student/staff/prepaid-code features.
---

# S3bthalk API Feature Runbook

Follow this end-to-end flow to keep every endpoint aligned with the project's
security, auditing, and 3-layer conventions.

## 1. Check DTOs & Validation

- Place DTOs in `S3bthalkServiceLayer/DTOs/<Feature>/`.
- Mirror database constraints with `DataAnnotations` (`[Required]`,
  `[StringLength]`, `[Range]`, `[RegularExpression]`, `[EmailAddress]`).
- For partial-update (PATCH) DTOs, keep fields nullable and treat `0` as the
  clear-to-null sentinel where established (`ValidityDays`, `RequiredExamId`,
  `MaxViews`, `CourseId`, `Type`).
- Rely on the globally registered `NullIfWhiteSpaceConverter` for trimming and
  normalizing blank strings to `null`.

## 2. Implement the Service

- Match the interface in `S3bthalkServiceLayer/Services/I<Feature>Service.cs`.
- Use primary-constructor DI with null guards on `S3bthalkDbContext`,
  `IAuditService` (when auditing), `ILogger<T>`, and any peer services.
- **Defense-in-depth authorization:** re-check `requestingStaffId` /
  `requestingStudentId` claims inside every service method and return
  `ServiceResult.Failure(403, ...)` when unauthorized.
- Follow the `dotnet-best-practices` and `s3bthalk-database-rules` skills for
  `AsNoTracking`, projections, pagination, `EnrollmentValidity`, transactions,
  `DbErrorHelper.Translate`, and `FailureLogger`.
- Emit audit events via `IAuditService.LogAsync` using constants from
  `AuditEventTypes` and `AuditOutcomes` in `DTOs/Audit/AuditEventDTO.cs`.
  Never include secrets, tokens, raw cards, or prepaid code numbers in `Details`.

## 3. Register DI & Add Controller Endpoint

- Register the service in `S3bthalk/Extensions/ServicesExtensions.cs`
  (`AddS3bthalkServices`).
- Add/update the controller in `S3bthalk/Controllers/`:
  - Remember the **fallback authorization policy** requires authentication on
    every endpoint unless decorated with `[AllowAnonymous]`.
  - Apply `[Authorize(Policy = "StudentOwnership")]` on owner-or-staff routes
    and name the route parameter **exactly** `studentId` (required by
    `OwnerShipHandler`).
  - Extract caller claims using `TokenService.PersonIdClaim`,
    `TokenService.StudentIdClaim`, `TokenService.StaffIdClaim`,
    `TokenService.StaffTypeClaim`.
  - Apply `[EnableRateLimiting(...)]` on public auth endpoints.
  - Return `(await service.MethodAsync(...)).ToActionResult()` (via
    `S3bthalk.Helpers.ServiceResultExtensions`).
  - Decorate actions with `[ProducesResponseType(...)]` matching every
    possible `ServiceResult` code (`200/400/401/403/404/409/429/500`).
- Remember `AuditMiddleware` wraps `UseAuthentication()`, `UseAuthorization()`,
  and `UseRateLimiter()` to automatically record `401`, `403`, `429`, and
  failed `POST /api/Courses/{courseId}/purchase` (`400`/`409`) responses.
  Development-only routes (such as `PaymentsDevController`) must return `404`
  outside the Development environment.

## 4. Verify

1. Build the solution:
   `dotnet build S3bthalk/S3bthalk.slnx`
2. If you changed any service/controller registration or route, check Swagger
   in Development (`dotnet run --project S3bthalk/S3bthalk.csproj --launch-profile http`,
   then open `/swagger` on `http://localhost:5221`).
3. Confirm `AuditLogs` receives expected events for auth denials and sensitive
   mutations.
4. Confirm `git status` shows no unintended deletions or committed secrets.

## Current Working-Tree Caveat (observed 2026-12-25)

Before building, note that several committed controllers and services are
currently deleted in the working tree while `ServicesExtensions.cs`, service
interfaces, and `README.md` still reference them (e.g. `AuditLogsController`,
`CoursesController`, `LessonsController`, `PrepaidCodesController`,
`StudentsController`, `AuditService`, `CourseService`, `LessonService`,
`PrepaidCodeService`, `StudentServices`), and `StudentController.cs` is an
incomplete stub. Uncommitted interfaces/DTOs also exist for `IStaffService`,
`IPaymentService`, `IExternalPaymentGateway`, and `PrepaidCodes` CRUD. Check
`git status` before compiling or modifying those areas.
