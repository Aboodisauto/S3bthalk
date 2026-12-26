---
name: dotnet-best-practices
description: >-
  Enforces S3bthalk's .NET 10 / C# coding standards, primary-constructor DI,
  optimal EF Core querying, XML documentation, structured logging, and
  ServiceResult error handling. Use when creating, editing, or reviewing C#
  code in S3bthalk, S3bthalkServiceLayer, or S3bthalDataAccessLayer.
---

# S3bthalk .NET/C# Best Practices

Grounded in the project's included `FillingData/SKILLS.md`,
`FillingData/CODING_RULES.md`, and the actual codebase (`.NET 10`, nullable
reference types enabled, implicit usings enabled, BCrypt.Net-Next, EF Core 10).

## Layering & Structure

- Dependencies flow strictly one way:
  `S3bthalk` (API) → `S3bthalkServiceLayer` → `S3bthalDataAccessLayer`.
- Place files in the established folders:
  - Entities & DbContext: `S3bthalDataAccessLayer/Models/`
  - Service interfaces & implementations: `S3bthalkServiceLayer/Services/`
  - Request/response DTOs: `S3bthalkServiceLayer/DTOs/<Feature>/`
  - Shared helpers: `S3bthalkServiceLayer/Helpers/`
  - Controllers: `S3bthalk/Controllers/`
  - Middleware, Policies, DI extensions, API helpers: `S3bthalk/{Middleware,Policies,Extensions,Helpers}/`
- Match namespace style: file-scoped namespaces in models and `Results.cs`;
  braced namespaces in services, DTOs, helpers, and controllers.
- Note on `Controllers/AuthController.cs` and `Controllers/StudentController.cs`:
  they use `namespace S3bthalkDataAccess.Controllers` — preserve existing
  namespaces when editing them.

## Documentation & Comments

- Add XML documentation comments (`///`) for public interfaces, classes,
  records, methods, and properties, including `<param>`, `<returns>`, and
  `<exception>` tags.
- Above every service method, include concise comments explaining intent,
  inputs, outputs, and key business decisions.

## Dependency Injection & Patterns

- Use primary-constructor DI in services and controllers, guarding injected
  dependencies with `ArgumentNullException` (or `?? throw new
  ArgumentNullException(nameof(...))`).
- Prefix service interfaces with `I` (e.g. `IAuthService`, `ICourseService`,
  `ILessonService`, `IStudentService`, `IStaffService`,
  `IPrepaidCodeService`, `IPaymentService`, `IExternalPaymentGateway`,
  `IAuditService`).
- Register services in `S3bthalk/Extensions/ServicesExtensions.cs`
  (`AddS3bthalkServices`) with `AddScoped` (and `IAuthorizationHandler` as
  singleton in `Program.cs`).
- Bind strongly-typed settings (e.g. `JwtSettings`) with `services.Configure<T>`.
- Do **not** pull in unused template packages mentioned in the original
  `FillingData/SKILLS.md` (such as Semantic Kernel, `ResourceManager` `.resx`
  files, `CommandHandler<TOptions>`, or MSTest/Moq) unless the user explicitly
  requests them.

## Optimal EF Core Queries

- Use `AsNoTracking()` on every read-only query.
- Project directly into DTOs or anonymous types selecting only needed columns
  (never load whole entity graphs for reads or lookups).
- Use `AnyAsync()` for existence checks instead of loading entities.
- Paginate list endpoints (default `page = 1`, `pageSize = 50`, max `200`).
- Prefer single round-trips and batched operations (`ExecuteDelete` /
  `ExecuteUpdate`) over loops; never trigger lazy loading or client-side
  evaluation.
- Always pass and forward `CancellationToken` on async EF/IO calls.
- Choose appropriate data structures (`HashSet`, `Dictionary`, lookups, spans)
  where they improve performance without hurting readability.

## Async, Error Handling & Logging

- Return `ServiceResult` or `ServiceResult<T>` (`S3bthalkServiceLayer.Common`)
  from all service methods. Never leak stack traces or raw SQL errors to
  clients.
- Translate `DbUpdateException` via `DbErrorHelper.Translate` (`2601`/`2627` →
  `409`, `547` → `400`, other → `500`).
- Log with `ILogger<T>` and `FailureLogger`:
  - Business rejections (validation, missing ref, duplicate) →
    `FailureLogger.ReportRejection` (`LogInformation`).
  - Ordinary write/unexpected failures → `FailureLogger.ReportFailure`
    (`LogError`).
  - Critical infrastructure errors (`OutOfMemoryException`, SQL class ≥ 20, or
    SQL numbers `-2, -1, 53, 1205, 4060, 9002`) → automatically escalated to
    `LogCritical` by `FailureLogger`.
- Always rethrow `OperationCanceledException`.
- Never swallow exceptions silently (the sole exception is `AuditService.LogAsync`,
  which logs and swallows so audit failures never break the audited request).
- Never implement custom spam counters — use ASP.NET Core's rate limiter.

## Validation & Security

- Mirror SQL column lengths, nullability, formats, and CHECK rules with
  `DataAnnotations` on every request DTO (e.g. Egyptian phone regex
  `^(\+20|0)1\d{9}$`, 14-digit national number `^\d{14}$`, email max 50,
  password 8–100 chars).
- Keep partial-update semantics consistent using `StringExtensions.IfNotEmpty`
  (NOT NULL columns), `StringExtensions.IfNotEmptyOrNull` (nullable columns),
  and `NullIfWhiteSpaceConverter` (registered globally in JSON options).
- Hash passwords with BCrypt (`BCrypt.Net-Next`) and burn a dummy BCrypt check
  when an email is unknown to avoid account-enumeration timing leaks.
- Never log or persist raw passwords, JWTs, refresh tokens, prepaid code numbers,
  or full card numbers.
- Note: `S3bthalkDbContext.OnConfiguring` currently has a scaffolded fallback
  connection string and `appsettings.json` holds secrets — do not copy those
  secrets into new code, tests, docs, or skills.
