# Student Learning Flow — Design & API Reference

End-to-end flow for a student logging into the **S3bthalk** homepage, loading their active enrolled courses, opening a course's lessons, and entering an active lesson to view its content (with view-limit tracking).

> [!IMPORTANT]
> **Readiness note (verified 2026-12-26):** All endpoints below are implemented and registered — `AuthController`, `CoursesController`, `LessonsController`, `AuditLogsController`, `StudentsController`, `PrepaidCodesController`, plus `StaffController` and the Development-only `PaymentsDevController`. The solution builds clean (0 errors/warnings) and every route above was confirmed live in Swagger (`http://localhost:5221/swagger`) with a probe login (generic `401`, audit-logged as `LoginFailed`). Steps 1–5 can be run against the live API as-is. Note: the single access check (`GET /api/Courses/student/{studentId}/access/{courseId}`) now also returns `isEnrolled`/`enrollmentId` (the old separate `/enrolled/{courseId}` endpoint was merged into it). Non-enrolled students can browse the free-preview lessons (list + contents) of published courses before purchase — see [`COURSE_PURCHASE_FLOW.md`](COURSE_PURCHASE_FLOW.md) — while every other lesson requires a valid enrollment.

---

## 1. End-to-End Flow Diagram

```mermaid
flowchart TD
    Start(["Student opens app"]) --> Login["POST /api/Auth/login\n(email, password)"]
    Login --> LoginOk{"Valid credentials?"}
    LoginOk -- "No (401 / 429)" --> ShowLoginErr["Show generic error\n(AuditLogs records reason)"]
    ShowLoginErr --> Login
    LoginOk -- "Yes (200 AuthResponseDTO)" --> StoreToken["Store accessToken & studentId\nSend Bearer token on all calls"]

    StoreToken --> Home["Homepage: GET /api/Courses/student/{studentId}"]
    Home --> StudentState{"Student status\n== active?"}
    StudentState -- "No (409)" --> AccountNotice["Show pending_otp / banned notice"]
    StudentState -- "Yes (200 EnrolledCourseDTO[])" --> HasCourses{"Any active\nenrolled courses?"}
    HasCourses -- "No (empty list)" --> Browse["Direct to GET /api/Courses/published\n(Browse / Buy course flow)"]
    HasCourses -- "Yes" --> CourseList["Render active course cards\n(name, thumbnail, remainingDays)"]

    CourseList --> ClickCourse["Student clicks a course"]
    ClickCourse --> GetLessons["GET /api/Lessons/course/{courseId}"]
    GetLessons --> AccessGate{"Enrollment valid?\n(student active, course published,\nIsActive=1, unexpired)"}
    AccessGate -- "No (403)" --> DenyCourse["Show access denied\n(lazy-deactivates if expired)"]
    AccessGate -- "Yes (200 LessonPreviewDTO[])" --> LessonList["Render ordered lessons\n& content metadata (no URLs)"]

    LessonList --> ClickLesson["Student clicks a lesson"]
    ClickLesson --> ViewCheck["POST /api/Lessons/{lessonId}/view\n(enforce MaxViews first)"]
    ViewCheck --> LessonGate{"Valid enrollment &\nprereq exam passed?"}
    LessonGate -- "No (403)" --> DenyLesson["Prompt to enroll or\npass prerequisite exam"]
    LessonGate -- "Yes" --> LimitCheck{"Within lesson\nMaxViews?"}
    LimitCheck -- "No (409)" --> LimitReached["Show view-limit reached message"]
    LimitCheck -- "Yes (200 LessonViewDTO)" --> GetContents["GET /api/Lessons/{lessonId}/contents"]
    GetContents --> RenderPlayer["200 LessonContentDTO[]\nRender Video / PDF / Image / Text URLs\n+ remainingViews badge"]
```

---

## 2. API Sequence Diagram

```mermaid
sequenceDiagram
    autonumber
    actor Student as Student (Client / UI)
    participant API as S3bthalk Web API
    participant MW as AuditMiddleware & RateLimiter
    participant Auth as Auth / Ownership Policy
    participant Svc as Service Layer
    participant DB as S3bthalkDB (SQL Server)

    Student->>MW: POST /api/Auth/login { email, password }
    MW->>Svc: LoginAsync (<=10 req/min/IP)
    Svc->>DB: Query People/Student/Staff + save RefreshToken
    Svc->>DB: AuditLogs (LoginSucceeded / LoginFailed)
    Svc-->>Student: 200 { studentId, accessToken, refreshToken, expiresAt }

    Note over Student,API: Subsequent calls include Authorization: Bearer <accessToken>

    Student->>API: GET /api/Courses/student/{studentId}
    API->>Auth: Verify JWT + StudentOwnership (route studentId == claim)
    Auth->>Svc: GetActiveEnrolledCoursesAsync
    Svc->>DB: Check student active; fetch published + active + unexpired enrollments
    Svc-->>Student: 200 EnrolledCourseDTO[]

    Student->>API: GET /api/Lessons/course/{courseId}
    API->>Auth: Verify JWT
    Auth->>Svc: GetLessonsByCourseAsync
    Svc->>DB: Check EnrollmentValidity (lazy IsActive=0 if expired)
    Svc->>DB: Project slim LessonPreviewDTO[] (no URLs)
    Svc-->>Student: 200 LessonPreviewDTO[]

    Student->>API: POST /api/Lessons/{lessonId}/view
    API->>Auth: Verify JWT (student role)
    Auth->>Svc: RecordLessonViewAsync
    Svc->>DB: Check EnrollmentValidity + prerequisite exam passed
    Svc->>DB: Check & increment LessonViews vs Lessons.MaxViews
    Svc-->>Student: 200 LessonViewDTO { viewCount, maxViews, remainingViews }

    Student->>API: GET /api/Lessons/{lessonId}/contents
    API->>Auth: Verify JWT
    Auth->>Svc: GetLessonContentsAsync
    Svc->>DB: Re-check EnrollmentValidity + prerequisite exam passed
    Svc->>DB: Project ordered LessonContentDTO[] (with ContentUrl)
    Svc-->>Student: 200 LessonContentDTO[]
```

> **Note on ordering Step 4 & Step 5:**
> - **Record view first** (`POST /view` → `GET /contents`): recommended when you want to **strictly stop** a student from seeing content URLs once `MaxViews` is exhausted.
> - **Fetch contents first** (`GET /contents` → `POST /view`): better if you only want to decrement a view after the student actually receives/plays the content (for example, on video play rather than page open). Note that in that order, the API still returns URLs on `GET /contents` even if `MaxViews` is already reached — the UI must hide/block playback when `POST /view` returns `409`.

---

## 3. Endpoints Required for This Flow

**Base URL (Development HTTP profile):** `http://localhost:5221`  
**Auth Header (all endpoints except login):** `Authorization: Bearer <accessToken>`

| Step | Method & Route | Auth / Policy | Request Body | Success Response (`200`) | Common Errors |
|---|---|---|---|---|---|
| 1. Login | `POST /api/Auth/login` | Public, rate-limited (10/min/IP) | `LoginRequestDTO` (`email`, `password`) | `AuthResponseDTO` (`studentId`, `staffId`, `accessToken`, `refreshToken`, `expiresAt`) | `401` invalid credentials, `429` rate limit |
| 2. Homepage active courses | `GET /api/Courses/student/{studentId}` | `StudentOwnership` (owner or staff) | — | `EnrolledCourseDTO[]` (active, published, unexpired) | `401`, `403`, `404` unknown student, `409` student not active |
| 2b. *(Optional)* Single-course check | `GET /api/Courses/student/{studentId}/access/{courseId}` | `StudentOwnership` (owner or staff) | — | `EnrollmentAccessCheckDTO` (`isEnrolled`, `enrollmentId`, `hasAccess`, `reason`, `expiresAt`, `remainingDays`) | `401`, `403`, `404` unknown student/course |
| 3. Course lessons preview | `GET /api/Lessons/course/{courseId}` | Authenticated; enrolled student/staff see all, non-enrolled see **free previews only** | — | `LessonPreviewDTO[]` (names, order, `isFreePreview`, slim content metadata — **no URLs**) | `401`, `403` student not active, `404` unknown/unpublished course |
| 4. Record lesson view | `POST /api/Lessons/{lessonId}/view` | Authenticated student with access | — | `LessonViewDTO` (`viewCount`, `lastViewedAt`, `maxViews`, `remainingViews`) | `401`, `403` no access / prereq failed / not student, `404`, `409` `MaxViews` reached |
| 5. Get lesson content | `GET /api/Lessons/{lessonId}/contents` | Authenticated (student with access, staff, or any student for a free-preview lesson) | — | `LessonContentDTO[]` (`contentId`, `title`, `contentTypeName`, `contentUrl`, `orderIndex`, `videoDuration`, `maxViews`) | `401`, `403` no access / prereq failed, `404` unknown lesson |

### Key Shared Rule — Enrollment Validity (`EnrollmentValidity`)

```text
computedExpiresAt = (Courses.ValidityDays != null)
    ? Enrollments.EnrolledAt + Courses.ValidityDays
    : Enrollments.ExpiresAt          // null => never expires
```

Access is granted **only** when:
1. `Students.Status == "active"`
2. `Courses.IsPublished == true`
3. `Enrollments.IsActive == true`
4. `computedExpiresAt == null || computedExpiresAt >= DateTime.Now`

If a check discovers an **expired** enrollment, the backend lazily sets `Enrollments.IsActive = false` (idempotent conditional update). Reversible states (`banned`, `pending_otp`, unpublished course) never flip `IsActive`.

---

## 4. Key Response Shapes

```jsonc
// 1. POST /api/Auth/login -> 200 AuthResponseDTO
{
  "studentId": 7,
  "staffId": null,
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "refreshToken": "...",
  "expiresAt": "2026-12-26T06:30:00Z"
}

// 2. GET /api/Courses/student/7 -> 200 EnrolledCourseDTO[]
[
  {
    "enrollmentId": 42,
    "courseId": 1,
    "name": "Mathematics - Secondary I",
    "description": "...",
    "thumbnailUrl": "https://cdn.example/courses/1.png",
    "gradeName": "1st Secondary",
    "academicTrackName": "General",
    "price": 250.00,
    "validityDays": 365,
    "enrolledAt": "2026-09-01T10:00:00",
    "expiresAt": "2027-09-01T10:00:00",
    "remainingDays": 250,
    "isCurrentlyValid": true
  }
]

// 3. GET /api/Lessons/course/1 -> 200 LessonPreviewDTO[] (no URLs)
[
  {
    "lessonId": 2,
    "lessonName": "Quadratic Equations",
    "orderIndex": 2,
    "isFreePreview": false,
    "contents": [
      { "contentId": 3, "title": "Lecture Video", "contentTypeName": "Video", "videoDuration": 720 },
      { "contentId": 4, "title": "Notes PDF", "contentTypeName": "PDF", "videoDuration": null }
    ]
  }
]

// 4. POST /api/Lessons/2/view -> 200 LessonViewDTO
{
  "lessonViewId": 18,
  "lessonId": 2,
  "studentId": 7,
  "viewCount": 1,
  "lastViewedAt": "2026-12-25T22:35:00",
  "maxViews": 5,
  "remainingViews": 4
}

// 5. GET /api/Lessons/2/contents -> 200 LessonContentDTO[]
[
  {
    "contentId": 3,
    "title": "Lecture Video",
    "contentTypeId": 1,
    "contentTypeName": "Video",
    "contentUrl": "https://cdn.example/lessons/2/video.mp4",
    "orderIndex": 1,
    "videoDuration": 720,
    "maxViews": null
  }
]
```

---

## 5. Runnable PowerShell Commands (Windows)

```powershell
$base = "http://localhost:5221"

# 1. Login
$login = Invoke-RestMethod -Method Post -Uri "$base/api/Auth/login" `
  -ContentType "application/json" `
  -Body (@{ email = "student@example.com"; password = "YourPassword123!" } | ConvertTo-Json)

$studentId = $login.studentId
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

# 2. Homepage: get all active enrolled courses
$courses = Invoke-RestMethod -Method Get -Uri "$base/api/Courses/student/$studentId" -Headers $headers
$courses | Format-Table courseId, name, remainingDays, expiresAt

# 3. Click a course: get its lessons (preview only, no URLs)
$courseId = $courses[0].courseId
$lessons = Invoke-RestMethod -Method Get -Uri "$base/api/Lessons/course/$courseId" -Headers $headers
$lessons | Format-Table lessonId, orderIndex, lessonName, isFreePreview

# 4. Enter an active lesson: record view (enforces MaxViews)
$lessonId = $lessons[0].lessonId
$view = Invoke-RestMethod -Method Post -Uri "$base/api/Lessons/$lessonId/view" -Headers $headers
$view

# 5. Fetch the lesson's gated content URLs
$contents = Invoke-RestMethod -Method Get -Uri "$base/api/Lessons/$lessonId/contents" -Headers $headers
$contents | Format-Table contentId, orderIndex, contentTypeName, title, contentUrl
```

---

## 6. Design Gaps & Recommended Enhancements

1. **Pre-click lock & view-count badges:** `LessonPreviewDTO` currently omits `requiredExamId`, `hasPassedRequiredExam`, `maxViews`, and `currentViewCount`. Adding those lets the course page show a 🔒 icon for exam-locked lessons and remaining views before the student clicks (and avoids unnecessary `403`/`409` round-trips).
2. **Double-check / view-counting trade-off:** Currently `POST /api/Lessons/{lessonId}/view` always increments `ViewCount` by 1. If a student refreshes the page or replays the same lesson immediately, they consume another view. Consider whether the frontend calls `/view` only on explicit "Start Lesson" or if the backend should apply a short idempotency/session window.
3. **Structured `403` error codes:** Both "enrollment expired" and "prerequisite exam not passed" return `403` plain text. Adding a machine-readable code (or consistent message contract) helps the frontend route users to either "Renew course" or "Take prerequisite exam".
4. **Refresh-token rotation:** Login returns a `refreshToken`, so adding `POST /api/Auth/refresh` prevents students from being kicked back to login mid-lesson when their JWT expires.
5. **Per-content `MaxViews`:** `LessonContentDTO.maxViews` is returned as metadata, but only lesson-level `Lessons.MaxViews` is enforced (there is no per-content view tracking table).
6. **Non-enrolled fallback:** If `GET /api/Courses/student/{studentId}` returns an empty list, guide the student to `GET /api/Courses/published` to browse and buy courses (`POST /api/Courses/{courseId}/purchase`).
