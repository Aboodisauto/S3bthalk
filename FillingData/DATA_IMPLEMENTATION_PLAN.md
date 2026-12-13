# S3bthalkDB — Logical Data Implementation Plan

## 0. Current state (verified)
- Server: `localhost` (default instance, SQL Server 2025), DB: `S3bthalkDB`, Windows auth via `sqlcmd -S localhost -E -C -d S3bthalkDB`.
- **Done:** deleted all 30 faker `People` rows and reseeded `People` identity to 0 (next id = 1). Verified no FKs referenced them.
- Still seeded: `Governate` (27 Egyptian governorates, ids 1–27), `ExamTypes` (1 Homework, 2 Quiz, 3 Exam), `StaffTypes` (1 Teacher, 2 HighSecertary, 3 Secertary).
- Empty: every other business table (`Students`, `Staff`, `Centers`, `Courses`, `Lessons`, `Content`, `Enrollments`, `Exams`, `Questions`, `QuestionOptions`, `PrepaidCodes`, `StudentAttempts`, `StudentAnswers`, `LessonViews`) and all remaining lookup tables.
- No user views / procedures / triggers exist. All business logic is expressed through PK/FK/UNIQUE/CHECK constraints.

## 1. Ground rules
1. **Schema stays untouched** until the proposed constraints in section 6 are reviewed and approved.
2. Each phase runs inside an explicit `BEGIN TRAN` / `COMMIT`; on any error → `ROLLBACK`. Re-run is safe because the target tables start empty.
3. Always use explicit column lists — never `SELECT *` in inserts.
4. **Deterministic IDs:** for lookup tables with IDENTITY, insert with `SET IDENTITY_INSERT ... ON` using fixed ids (then reseed), so FK wiring is known in advance. For transactional tables, capture generated ids with `OUTPUT INSERTED.id INTO @ids`.
5. Never rely on implicit defaults that conflict with checks: `Students.WalletBalance` must be explicitly `> 0` (its default `0` violates `Students_CHECKBALANCE`).
6. Validate after each phase (section 5) before moving on.

## 2. Insert phases (strict order — each phase depends only on earlier ones)

| # | Table | Count (planned) | Key decisions |
|---|-------|-----------------|---------------|
| 0 | Lookup tables | ~3–9 each | `AcademicTracks` (General / Bachelours / Azhary), `Grades` (1–3 Preparatory, 4–6 Secondary, 7–9 High School), `ContentTypes` (Video / PDF / Image / Text — **manual ids**), `PrepaidCodesTypes` (Percentage Discount / Free Course — **manual ids**), `QuestionTypes` (MCQ / TrueFalse / Essay), `PaymentMethods` (Card / Vodafone Cash / Fawry / Orange Cash / Etisalat Cash — no Cash), `AttemptStatusTypes` (In Progress / Submitted / Graded). Fixed ids 1..n. |
| 1 | `People` | ~20–30 | Fresh Egyptian names, unique `Email`, `PhoneNumber`, `NationalNumber`; `GovernateID` within 1–27; bcrypt-shaped hash placeholder; `Image` = small base64 PNG or NULL. No reliance on the deleted faker rows. |
| 2 | `Centers` | ~3–4 | Unique `Name` and `Address` (both unique constraints); `Governate` FK valid; realistic phone ≤ 13 chars. |
| 3 | `Staff` | ~4–6 | `StaffType` ∈ {1,2,3}; `PersonID` from phase 1; mix of active/inactive; these people become `Courses.CreatedBy` and `Enrollments.ActivatedBy`. |
| 4 | `Courses` | ~8–10 | Unique `(Grade, Name)`; `Price > 0`; `AcademicTrack`/`Grade` from phase 0; `CreatedBy` from phase 3; `IsPublished` mix; `ValidityDays` set where expiry is wanted. |
| 5 | `Lessons` | ~3–5 per course | Unique `OrderIndex` per course (logical rule even without DB constraint); `RequiredExamID` = **NULL for now** (break the Lessons↔Exams cycle); `IsFreePreview` on first lesson of a course. |
| 6 | `Content` | ~2–4 per lesson | `ContentType` from phase 0; `OrderIndex` per lesson; non-null `ContentURL`, `Title`, `VideoDuration` (0 for non-video); `MaxViews` optional. |
| 7 | `Students` | ~15–20 | `PersonID` from phase 1 (people not used as staff); `Status` ∈ {active, pending_otp, banned}; `StudentType` ∈ {Online, Center}; `WalletBalance` **explicitly > 0**; `StudentCode` unique in practice; `Center` set for Center-type students; `Grade`/`AcademicTrack` valid. |
| 8 | `PrepaidCodes` | ~4–6 | **Manual ids** (no identity). `Type` from phase 0, `CourseID` optional (NULL = any course), `PercentegeDiscount` 0–100, `GiveFree`/`IsActive` flags. Codes are reusable by different students while `IsActive = 1`. |
| 9 | `Enrollments` | ~20–30 | At most one active enrollment per `(StudentID, CourseID)`; at most one redemption of a given code per student (`UQ_Enrollments_CodePerStudent`), but the same code is reused by other students; only active codes are assigned. `PaidAmount ≥ 0` (0 for `GiveFree` codes); `PaymentMethod` valid; `UsedCode`/`CodeID` consistent; `ActivatedBy` from staff; `ExpiresAt` derived from `Course.ValidityDays`; `IsActive` mix. |
| 10 | `Exams` | ~1–2 per course | `CourseID` **must match** `Lesson.CourseID`; `ExamType` ∈ {1,2,3}; `StartDate`/`ExpireDate` ordered; `PassingScore` ≤ 100; `MaxAttemtps > 0`; flags set. |
| 11 | `Questions` | ~5–8 per exam | Unique `(ExamID, OrderIndex)` and `OrderIndex > 0` (DB rules); `Marks > 0`; `QuestionType` from phase 0; `ExplanationText` and `ExplanationImageURL` are NOT NULL → supply placeholders. |
| 12 | `QuestionOptions` | 4 per MCQ / 2 per T-F; none for Essay | Exactly one `IsCorrect = 1` per question (logical rule; proposed constraint makes it enforced); `ImageURL` NOT NULL → placeholder. |
| 13 | `Lessons` (UPDATE) | — | Now set `RequiredExamID` to a phase-10 exam of the **same course** (unlock prerequisite chain). |
| 14 | `StudentAttempts` | ~2–4 per student | `Status` from phase 0; `SubmittedAt` set for submitted/graded rows; `TotalScore` only for submitted; `GradedByStaff` from staff for graded rows. |
| 15 | `StudentAnswers` | one per question of attempted exam | `SelectedOption` must belong to the same question; essay rows use `EssayText` (≤ 50 chars!) / `EssayImageURL`; `AwardedMarks` and `StaffFeedback` for graded rows. |
| 16 | `LessonViews` | one per (student, lesson) | Unique `(LessonID, StudentID)`; `ViewCount ≥ 0`; `LastViewedAt` within enrollment validity. |

## 3. Capturing generated ids
- For phases 0 and 8 use `SET IDENTITY_INSERT` (or direct ids for the two non-identity tables) so ids are predetermined.
- For phases 1–16 use table variables:
  ```sql
  DECLARE @newIds TABLE (id int);
  INSERT INTO People (FirstName, ...) OUTPUT INSERTED.id INTO @newIds VALUES (...);
  ```
  Multi-row inserts with `OUTPUT` are handled by `MERGE ... OUTPUT` when mapping many generated ids back to source rows; otherwise insert row-by-row from a staging table with an explicit `PersonID` mapping column.
- `sysdiagrams` is left untouched.

## 4. Data conventions (logical realism)
- Egyptian context: Arabic-or-English course names e.g. "Mathematics — 1st Secondary", "Physics", "Arabic Language"; governorates 1–27 already seeded.
- Dates: spread across 2025-01-01 → 2026-12-05 (today); `EnrolledAt`/`CreatedAt` left to their `getdate()` defaults where appropriate, overridden when historical chronology is needed.
- Email pattern `firstname.lastname<N>@example.com`; phone `+20xxxxxxxxxx` (≤ 13 for Centers/Students, ≤ 19 for People); national number 14 digits.
- `PasswordHash` = bcrypt-shaped 60-char string; `Image` = tiny base64 PNG or NULL.
- Placeholder URLs (`https://cdn.s3bthalk.example/...`) and `data:image/png;base64,...` for not-null image columns.

## 5. Validation after implementation
1. **FK integrity:** dynamic check over `sys.foreign_keys` — every child key must exist in the parent (expect 0 rows).
2. **Constraint spot-check:** `Price > 0`, `Marks > 0`, `OrderIndex > 0`, `WalletBalance > 0`, allowed `Status`/`StudentType` values.
3. **Business rules:** one correct option per question; exam lesson/course alignment; no duplicate active enrollment; no duplicate `(LessonID, StudentID)`; one answer per `(AttemptID, QuestionID)`.
4. **Chronology:** `SubmittedAt ≥ StartedAt`, `ExpireDate > StartDate`, `ExpiresAt ≥ EnrolledAt`.
5. **Row counts vs. plan** in section 2, plus a final summary query per table.

## 6. Constraint status
- **APPLIED (approved by user, verified):** P1 `Students_CHECKBALANCE >= 0`; P2 `Courses.Price >= 0`, `CK_Courses_ValidityDays`, `CK_Exams_Duration`, `CK_Exams_MaxAttempts`; P3 `UQ_QuestionOptions_OneCorrect` (filtered `IsCorrect=1`); P4 `IX_StudentAnswers_AttemptQuestion` made unique; P5 unique `Students.StudentCode`, `Staff.PersonID`, `Lessons(CourseID, OrderIndex)`, `Content(LessonID, OrderIndex)`; P7 `CK_Exams_Dates`, `CK_Exams_PassingScore`, `CK_PrepaidCodes_Percent`; P8 `StudentAnswers.EssayText` widened to `nvarchar(500)` and `QuestionOptions.ImageURL` / `Questions.ExplanationText` / `Questions.ExplanationImageURL` made nullable.
- **P6 REVISED & APPLIED (user decision):** codes are reusable across different students but a student may redeem a given code only once. Implemented as `UQ_Enrollments_CodePerStudent ON Enrollments(CodeID, StudentID) WHERE CodeID IS NOT NULL` plus `CK_Enrollments_CodeUsage` tying `UsedCode` to `CodeID`. Availability of a code for reuse is governed by `PrepaidCodes.IsActive` (application rule — no DB constraint can reference that table from `Enrollments` without a trigger).
- **NOT APPLIED / open for discussion:** P9 (one in-progress attempt per student/exam), P10 (cross-table integrity via triggers/composite FKs). The data generator will respect P9/P10 rules logically even without DB enforcement.

## 7. Execution checklist
- [x] Approval/rejection of section 6 proposals; approved ones applied transactionally and verified.
- [ ] Confirm planned counts/theme with user.
- [ ] Execute phases 0–16 with per-phase validation.
- [x] Run final validation suite; report row counts and any anomalies.
- [x] Keep a rollback script (delete in reverse order + reseed identities).

## 8. Execution result (completed 2026-12-05)
- Full backup taken and verified: `S3bthalkDB_PreFill_20261205_173833340.bak` in this folder.
- Population script: `02_populate.sql`; verification script: `03_verify.sql`. One transaction, committed successfully; no tables dropped or truncated.
- Final rows: AcademicTracks 3, AttemptStatusTypes 3, Centers 3, Content 54, ContentTypes 4, Courses 9, Enrollments 24, Exams 10, ExamTypes 3, Governate 27, Grades 9, Lessons 27, LessonViews 66, PaymentMethods 5, People 24, PrepaidCodes 5, PrepaidCodesTypes 2, QuestionOptions 160, Questions 50, QuestionTypes 3, Staff 6, StaffTypes 3, StudentAnswers 95, StudentAttempts 22, Students 18.
- Verification: 0 FK violations; all 22 business-rule checks = 0 bad rows (correct options, exam/course alignment, code redemption, paid amounts, attempt/answer consistency, chronology, student states, enrollment status).
