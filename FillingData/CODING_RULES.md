# Standing coding rules for the S3bthalk project

These apply to **every** code request in this project, regardless of the prompt.

1. **Optimum EF Core queries** — fastest execution and smallest memory footprint: project only needed columns, no tracking for read-only paths, `AnyAsync` instead of loading entities, batch/one-round-trip where possible, pagination, no lazy-loading surprises, no client-side evaluation.
2. **Correct business logic bound to the database constraints** — respect every PK/FK/UNIQUE/CHECK/filtered index in `S3bthalkDB` (see `DATA_IMPLEMENTATION_PLAN.md`). Validate before hitting the DB, but never rely on validation alone: catch `DbUpdateException` for constraint violations and translate to proper 4xx results.
3. **Efficient error handling + monitoring through logging** — `ILogger<T>` in every service, structured log templates. Log rejected/business failures at Information, ordinary write failures at Error, and **critical infrastructure failures (database server crash/unreachable, timeouts, deadlocks, severe SQL errors) at `LogCritical` with the exception**. Never swallow exceptions silently and never leak stack traces to the client via `ServiceResult`. ASP.NET's rate limiter handles spam — do not build a custom spam counter.
4. **Clean, self-explanatory code with a few comments before every service function** — short summary of intent, inputs, outputs and important business decisions directly above each method.
5. **Maximum use of data structures for performance without sacrificing readability** — choose the right collection for the job (HashSet/Dictionary/Lookup for lookups and de-dup, arrays/span for tight loops, etc.), but keep names clear and code simple enough for any developer to edit.
6. **Validation attributes mirroring DB constraints** — every request DTO carries DataAnnotations matching the column lengths, formats, allowed values and required-ness of the underlying SQL columns (e.g. Egyptian phone regex, 14-digit national id, exact status/type values, max string lengths).

## Observed project conventions (match these)
- Services live in `S3bthalkServiceLayer\Services`; DTOs in `DTOs\People` and `DTOs\Students`; helpers in `Helpers`; entities/DbContext in `S3bthalDataAccessLayer\Models`; controllers in `S3bthalk\Controllers`.
- All service methods return `ServiceResult` / `ServiceResult<T>` from `S3bthalkServiceLayer\Results.cs` with `Success(...)` / `Failure(code, message)`.
- Interfaces: `IPersonService`, `IStudentService` (currently empty/internal).
- Primary constructors in services (`class PersonService(S3bthalkDbContext context, ILogger<PersonService> logger)`), namespace with braces, file-scoped namespace in models/Results.
- `StringExtensions.IfNotEmpty` used for partial updates; `NullIfWhiteSpaceConverter` on JSON options.
- Nullable reference types enabled, `net10.0`, BCrypt.Net-Next for password hashing.
