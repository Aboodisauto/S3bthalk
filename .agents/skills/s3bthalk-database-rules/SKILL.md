---
name: s3bthalk-database-rules
description: >-
  Documents S3bthalkDB's database-first schema rules, constraints, lookup IDs,
  indexes, AuditLogs schema, and EnrollmentValidity calculations. Use when
  writing EF Core queries, DTO validation, data mutations, transactions, or
  SQL scripts against S3bthalkDB.
---

# S3bthalkDB Schema & Domain Rules

`S3bthalk` is **database-first** (SQL Server `S3bthalkDB`, no EF Core
migrations). The EF model lives in `S3bthalDataAccessLayer/Models/`. Local SQL
scripts and backups (`Database/`, `FillingData/`, `Indecies/`,
`TableConstraints/`, `*.bak`) are git-ignored.

## Core Business Rules & Constraints

1. **Enrollment validity (`EnrollmentValidity` helper)**
   - Computed expiry = `EnrolledAt + Courses.ValidityDays`.
   - If `Courses.ValidityDays` is `null`, fall back to `Enrollments.ExpiresAt`;
     if that is also `null`, the enrollment **never expires**.
   - Use `DateTime.Now` (naive local DB `datetime`, not UTC) for comparisons.
   - An enrollment grants access only when: student `Status == "active"`,
     course `IsPublished == true`, `Enrollments.IsActive == true`, and computed
     expiry has not passed.
   - Expired enrollments encountered during access/purchase checks are lazily
     deactivated (`IsActive = false`) with an idempotent conditional update;
     reversible states (banned student, unpublished course) never flip the flag.
2. **People**
   - Unique: `Email`, `PhoneNumber`, `NationalNumber` (14 digits).
   - Phone numbers stored normalized as `+201xxxxxxxxx` (`01...` → `+201...`).
   - `Email` and name columns: max 50 chars; `Address`: max 100 chars.
3. **Students**
   - `Status` ∈ `{'active', 'banned', 'pending_otp'}` (new self-registrations
     start as `pending_otp`, `StudentType = "Online"`, `WalletBalance = 0m`).
   - `StudentType` ∈ `{'Online', 'Center'}` (`Center` set for center students).
   - `StudentCode` is unique (derived at registration as `STU-{yy}-{personId:D6}`).
   - `WalletBalance >= 0` in the live DB (constraint P1 in
     `FillingData/DATA_IMPLEMENTATION_PLAN.md`; note the older local file
     `TableConstraints/StudentsConstraint.sql` still shows `> 0`).
4. **Staff & Centers**
   - `Staff.PersonID` is unique; inactive staff accounts cannot log in.
   - `Centers.Name` and `Centers.Address` are unique.
5. **Courses, Lessons & Content**
   - `Courses`: unique `(Grade, Name)`, `Price >= 0`, `ValidityDays` nullable
     (`0` in PATCH clears to `null`). Soft delete sets `IsPublished = false`.
   - `Lessons`: unique `(CourseID, OrderIndex)`; `RequiredExamID` (when set)
     must belong to the **same course**. Cannot delete a lesson while it has
     exams (`409`).
   - `Content`: unique `(LessonID, OrderIndex)`.
   - `LessonViews`: unique `(LessonID, StudentID)`, `ViewCount >= 0`.
6. **Enrollments & PrepaidCodes**
   - Filtered unique index `IX_Enrollments_UniqueActiveStudentCourse` on
     `(StudentID, CourseID) WHERE IsActive = 1`.
   - `PrepaidCodes` has **no identity** on `id` (assign `max(id) + 1` in code)
     and no DB unique index on the code number (enforce uniqueness in service).
   - Codes are reusable across students while `IsActive = 1`, but each student
     may redeem a given code once (`UQ_Enrollments_CodePerStudent` on
     `(CodeID, StudentID) WHERE CodeID IS NOT NULL`, plus `CK_Enrollments_CodeUsage`
     tying `UsedCode` to `CodeID`).
   - No redemption counter column: count `Enrollments` rows with that `CodeID`.
   - Never-redeemed codes can be hard-deleted; redeemed codes are deactivated.
7. **Exams, Questions & Attempts**
   - `Exams`: unique `(LessonID, CourseID)`, `Exam.CourseID` must match
     `Lesson.CourseID`, `ExpireDate > StartDate`, `PassingScore <= 100`,
     `MaxAttemtps > 0` (note column spelling), positive duration.
   - `Questions`: unique `(ExamID, OrderIndex)`, `OrderIndex > 0`, `Marks > 0`.
   - `QuestionOptions`: filtered unique `UQ_QuestionOptions_OneCorrect`
     (`IsCorrect = 1`).
   - `StudentAttempts`: `SubmittedAt >= StartedAt`, `GradedByStaff` set when graded.
   - `StudentAnswers`: unique `(AttemptID, QuestionID)`; `EssayText` widened to
     `nvarchar(500)`.
8. **RefreshTokens**
   - One row per `PersonId`: remove existing token before inserting a new one
     (7-day lifetime, `TokenService.RefreshTokenLifetime`).
9. **AuditLogs** (`Database/AuditLogs.sql`)
   - Plain `int` actor/target IDs (no FKs) so logs survive deletions; snapshots
     `ActorEmail` / `TargetEmail`.
   - Key column limits: `EventType` 50, `Outcome` 20, `Reason` 200,
     `ActorEmail`/`TargetEmail` 50, `TargetType` 100, `SourceIp` 45,
     `UserAgent` 500, `HttpMethod` 10, `RequestPath` 500, `Details` 1000.
   - Indexed descending by `CreatedAt`, `(EventType, CreatedAt)`,
     `(ActorPersonId, CreatedAt)`, `(TargetEmail, CreatedAt)`,
     `(SourceIp, CreatedAt)`.

## Reference Lookup IDs (from `DATA_IMPLEMENTATION_PLAN.md`)

- `AcademicTracks`: 1 General, 2 Bachelours, 3 Azhary
- `Grades`: 1–3 Preparatory, 4–6 Secondary, 7–9 High School
- `ContentTypes` (manual IDs): 1 Video, 2 PDF, 3 Image, 4 Text
- `PrepaidCodesTypes` (manual IDs): 1 Percentage Discount, 2 Free Course
- `QuestionTypes`: 1 MCQ, 2 TrueFalse, 3 Essay
- `PaymentMethods`: 1 Card, 2 Vodafone Cash, 3 Fawry, 4 Orange Cash, 5 Etisalat Cash
- `AttemptStatusTypes`: 1 In Progress, 2 Submitted, 3 Graded
- `ExamTypes`: 1 Homework, 2 Quiz, 3 Exam
- `StaffTypes`: 1 Teacher, 2 HighSecertary, 3 Secertary
- `Governate`: 27 Egyptian governorates (IDs 1–27)

## Safe Write & Transaction Checklist

- Validate business rules and foreign keys before writing, **and** wrap writes
  in `try { ... } catch (DbUpdateException ex) { return DbErrorHelper.Translate(...); }`.
- Use explicit database transactions for multi-table operations (registration,
  course purchase, student deletion, lesson deletion).
- Use `OUTPUT INSERTED.id` or explicit column lists in SQL scripts; never use
  `SELECT *` in inserts.
- When running against the local DB, verify FK integrity, unique/check
  constraints, chronology, and row counts (see `FillingData/03_verify.sql`).
