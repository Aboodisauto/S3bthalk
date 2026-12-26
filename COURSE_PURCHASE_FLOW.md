# Course Purchase Flow — Design & API Reference

End-to-end flow for a student browsing the published-course catalogue (with filters), opening a course's details page, trying its free-preview lessons, optionally redeeming a prepaid code, topping up the wallet with a (dummy) card payment, and finally purchasing the course. After purchase the student lands back in the learning flow described in [`STUDENT_LEARNING_FLOW.md`](STUDENT_LEARNING_FLOW.md).

> [!IMPORTANT]
> **Readiness note (updated 2026-12-26):** The full purchase journey below is implemented end to end and was verified live against the database: login/register, catalogue browsing with filters (`GET /api/Courses/published?name&gradeId&academicTrackId&minPrice&maxPrice&releasedFrom&releasedTo&sortBy`), lookup lists (`GET /api/Lookups/*`), the course details page (`GET /api/Courses/{courseId}`), free-preview browsing for non-enrolled students (list + contents of free-preview lessons in published courses), the enrollment access check, prepaid-code check, the Development-only dummy charge (`POST /api/PaymentsDev/charge` + test cards), staff wallet credits by student id **or student code** (`POST /api/Staff/students/{studentId}/wallet-credit`, `POST /api/Staff/students/by-code/{studentCode}/wallet-credit`), and the purchase itself (`POST /api/Courses/{courseId}/purchase`). Remaining gaps are listed in §6 (production payments, charge idempotency, account activation, structured error codes).

---

## 1. End-to-End Flow Diagram

```mermaid
flowchart TD
    Start(["Student opens app"]) --> Login["POST /api/Auth/login\n(401 / 429 on failure)"]
    Login -->|"200 AuthResponseDTO"| Browse["Courses page:\nGET /api/Courses/published\n(filters: name, release date,\nprice range, grade, track)"]
    Browse --> Pick{"Student picks\na course?"}
    Pick -->|"No"| Browse
    Pick -->|"Yes"| Details["Course details page:\nGET /api/Courses/{courseId}\n(full info + isEnrolled / hasAccess)"]

    Details --> Enrolled{"Already\nenrolled?"}
    Enrolled -- "Yes" --> Learning["Open course (learning flow):\nGET /api/Lessons/course/{courseId}\n→ view lessons → contents"]
    Enrolled -- "No" --> FreePreview["Browse free previews only:\npreviews list + free-lesson contents\n(no enrollment required)"]

    FreePreview --> Buy["Buy button"]
    Buy --> Prepaid{"Has a\nprepaid code?"}
    Prepaid -- "Yes" --> CheckCode["POST /api/PrepaidCodes/check\n{codeNumber, courseId}"]
    CheckCode --> CodeOk{"Code valid\nfor this course?"}
    CodeOk -- "No (NotFound / Inactive /\nWrongCourse / AlreadyRedeemed)" --> ShowCodeErr["Show check message\n(check never redeems)"]
    ShowCodeErr --> Buy
    CodeOk -- "Yes" --> AmountDue["Amount due =\nprice − code discount\n(free code ⇒ 0)"]
    Prepaid -- "No" --> AmountDueFull["Amount due = full price"]

    AmountDue --> Free{"Amount due\n== 0?"}
    AmountDueFull --> Free
    Free -- "Yes (100% code)" --> Purchase
    Free -- "No" --> Wallet{"Wallet balance\ncovers due?"}
    Wallet -- "Yes" --> Purchase["POST /api/Courses/{courseId}/purchase\n{paymentMethodId, prepaidCodeNumber?}\n(wallet deduction + enrollment, atomic)"]
    Wallet -- "No" --> Charge["Top up first (dummy gateway, Dev only):\nPOST /api/PaymentsDev/charge\n{amount: due, cardNumber?}"]

    Charge --> CardOk{"Fake gateway\napproves card?"}
    CardOk -- "No (card_declined /\ninsufficient_funds)" --> ShowDecline["Show decline reason\n(amount NOT credited)"]
    ShowDecline --> Purchase2["Retry with another card /\nsuccess card"]
    CardOk -- "Yes" --> Credited["Wallet credited\n(FakePaymentCredited audit)"]
    Credited --> Purchase
    Purchase2 --> CardOk

    Purchase --> PurchaseOk{"Purchase result"}
    PurchaseOk -- "200 receipt\nCoursePurchaseResultDTO" --> MyCourses["Course appears in:\nGET /api/Courses/student/{studentId}\n→ start learning"]
    PurchaseOk -- "409 already enrolled /\ninsufficient wallet / code reused" --> ShowPurchaseErr["Show message\n(PurchaseFailed audit)"]
    ShowPurchaseErr --> Buy
```

---

## 2. API Sequence Diagram

```mermaid
sequenceDiagram
    autonumber
    actor Student as Student (Client / UI)
    participant API as S3bthalk Web API
    participant MW as AuditMiddleware & RateLimiter
    participant Svc as Service Layer
    participant GW as FakePaymentGateway (Dev only)
    participant DB as S3bthalkDB (SQL Server)

    Student->>API: GET /api/Courses/published?name=&gradeId=&academicTrackId=&minPrice=&maxPrice=&releasedFrom=&releasedTo=
    API->>Svc: GetPublishedCoursesAsync (filters + paging)
    Svc->>DB: Published courses matching filters, newest/price sorted
    Svc-->>Student: 200 PublishedCourseDTO[]

    Student->>API: GET /api/Courses/{courseId} (+ access check for the caller)
    API->>Svc: GetCourseDetailsAsync
    Svc->>DB: Course info (students: published only) + enrollment state
    Svc-->>Student: 200 CourseDetailsDTO (price, validity, grade, track, isEnrolled, hasAccess)

    Note over Student,DB: Not enrolled yet — free previews only
    Student->>API: GET /api/Lessons/course/{courseId}
    API->>Svc: GetLessonsByCourseAsync (non-enrolled ⇒ free previews only)
    Svc-->>Student: 200 LessonPreviewDTO[] (IsFreePreview = true only, no URLs)
    Student->>API: GET /api/Lessons/{freeLessonId}/contents
    API->>Svc: GetLessonContentsAsync (free-preview lesson ⇒ allowed)
    Svc-->>Student: 200 LessonContentDTO[] (URLs)

    Note over Student,DB: Optional prepaid code — checking never redeems
    Student->>API: POST /api/PrepaidCodes/check { codeNumber, courseId }
    API->>Svc: CheckPrepaidCodeAsync
    Svc->>DB: Code exists? active? course scope? already redeemed by this student?
    Svc-->>Student: 200 { isValid, isFree, discountPercentage, reason, message }
    Note over Student,DB: Invalid checks are audit-logged (PrepaidCodeCheckFailed)

    Note over Student,GW: Top up the wallet with the dummy gateway (Development only)
    Student->>GW: POST /api/PaymentsDev/charge { amount: amountDue, cardNumber? }
    GW-->>API: Succeeded / Declined (card_declined | insufficient_funds)
    alt Declined
        API-->>Student: 200 { succeeded: false, failureReason } (nothing credited)
    else Succeeded
        API->>DB: Atomic wallet credit (WalletBalance += amountDue)
        API->>DB: AuditLogs (FakePaymentCredited)
        API-->>Student: 200 { succeeded: true, walletBalanceAfter }
    end

    Note over Student,DB: Purchase — server re-validates everything; the check above is only a prediction
    Student->>API: POST /api/Courses/{courseId}/purchase { paymentMethodId, prepaidCodeNumber? }
    API->>Svc: PurchaseCourseAsync
    Svc->>DB: Student active? course published? code valid & unused by student? wallet covers discounted price?
    Svc->>DB: In one transaction: deactivate expired enrollment (if any), deduct wallet, insert enrollment (CodeID + UsedCode when a code was redeemed)
    Svc->>DB: AuditLogs (CoursePurchased)
    Svc-->>Student: 200 CoursePurchaseResultDTO { paidAmount, remainingWalletBalance, expiresAt }

    Student->>API: GET /api/Courses/student/{studentId}
    Svc-->>Student: 200 EnrolledCourseDTO[] (the purchased course now appears)
```

> **Note on the prepaid-code check:** checking is read-only and holds no reservation — it predicts what purchase will do. Purchase re-validates existence, active flag, course scope and once-per-student redemption, and is the only operation that records usage (the enrollment row carries `CodeID` + `UsedCode = true`). Because of that, a wallet shortfall is only definitively detected at purchase time.

---

## 3. Endpoints Required for This Flow

**Base URL (Development HTTP profile):** `http://localhost:5221`
**Auth Header (all endpoints except login/register):** `Authorization: Bearer <accessToken>`

| Step | Method & Route | Auth / Policy | Request | Success Response (`200`) | Common Errors | Status |
|---|---|---|---|---|---|---|
| 0. Login | `POST /api/Auth/login` | Public, rate-limited (10/min/IP) | `LoginRequestDTO` (`email`, `password`) | `AuthResponseDTO` (`studentId`, `accessToken`, `refreshToken`, `expiresAt`) | `401`, `429` | ✅ Implemented |
| 0b. *(Optional)* My profile / wallet | `GET /api/Students/{studentId}` | `StudentOwnership` (owner or staff) | — | `StudentDataDTO` (incl. `walletBalance`) | `401`, `403`, `404` | ✅ Implemented |
| 1. Browse published courses with filters | `GET /api/Courses/published?page&pageSize&name&gradeId&academicTrackId&minPrice&maxPrice&releasedFrom&releasedTo&sortBy` | Student or staff | Query filters (all optional): `name` contains, `gradeId`, `academicTrackId`, `minPrice`/`maxPrice`, `releasedFrom`/`releasedTo` date range over `Courses.CreatedAt`; `sortBy` = `name` (default) / `price` / `newest` / `oldest` | `PublishedCourseDTO[]` (incl. `gradeId`, `gradeName`, `academicTrackId`, `academicTrackName`, `createdAt`) | `400` invalid paging/filter values or ordering, `401`, `403` | ✅ Implemented |
| 1b. *(Supporting)* Filter/payment lookups | `GET /api/Lookups/grades`, `GET /api/Lookups/academic-tracks`, `GET /api/Lookups/payment-methods` | Authenticated (any) | — | `LookupItemDTO[]` (`id`, `name`) in seed order | `401` | ✅ Implemented |
| 2. Course details page | `GET /api/Courses/{courseId}` | Authenticated; students only see **published** courses (staff see any) | — | `CourseDetailsDTO` (full course fields + `lessonsCount`, `freePreviewLessonsCount`, `isEnrolled`, `hasAccess`) | `401`, `403`, `404` unknown (or unpublished for students) | ✅ Implemented |
| 2b. *(Optional)* Enrollment state for the Buy button | `GET /api/Courses/student/{studentId}/access/{courseId}` | `StudentOwnership` (owner or staff) | — | `EnrollmentAccessCheckDTO` (`isEnrolled`, `enrollmentId`, `hasAccess`, `reason`, `expiresAt`, `remainingDays`) | `401`, `403`, `404` | ✅ Implemented (fold into Step 2 if desired) |
| 3a. Free-preview lessons list | `GET /api/Lessons/course/{courseId}` | Authenticated; **non-enrolled student ⇒ free previews only**; enrolled student/staff ⇒ all lessons | — | `LessonPreviewDTO[]` (names, order, `isFreePreview`, slim content metadata — **no URLs**) | `401`, `403` student not active, `404` unknown (or unpublished for students) course | ✅ Implemented |
| 3b. Free-preview lesson contents | `GET /api/Lessons/{lessonId}/contents` | Staff, enrolled student (prereq passed), **or any student when the lesson `IsFreePreview`** | — | `LessonContentDTO[]` (ordered, with `contentUrl`) | `401`, `403` no access / prereq failed, `404` unknown lesson | ✅ Implemented (free-preview views are recorded like any lesson view — see §6) |
| 4. Prepaid-code check (optional, pre-purchase) | `POST /api/PrepaidCodes/check` | Logged-in student only (staff → `403`) | `CheckPrepaidCodeRequestDTO` (`codeNumber`, `courseId?`) | `PrepaidCodeCheckResultDTO` (`exists`, `isValid`, `reason`, `message`, `isFree`, `discountPercentage`, course scope) — a missing code is `200` with `exists: false` | `400` missing code, `401`, `403` | ✅ Implemented |
| 5. Dummy card charge / wallet top-up (Dev only) | `POST /api/PaymentsDev/charge` | Student (self only), **Development only** (else `404`) | `FakeChargeRequestDTO` (`amount`, `cardNumber?`) | `FakeChargeResultDTO` (`provider`, `providerRef`, `succeeded`, `status`, `failureReason`, `amount`, `walletBalanceAfter`) — declines are `200` with `succeeded: false` | `400`, `401`, `403`, `404` outside Development / unknown student, `409` wallet overflow | ✅ Implemented |
| 5b. Dummy test cards | `GET /api/PaymentsDev/test-cards` | Authenticated, Development only | — | Test-card list + fake webhook signature | `401`, `404` outside Development | ✅ Implemented |
| 5c. Staff wallet credit *(alternative funding — e.g. cash received at the center)* | `POST /api/Staff/students/{studentId}/wallet-credit` **or** `POST /api/Staff/students/by-code/{studentCode}/wallet-credit` | Staff only | `AddWalletBalanceRequestDTO` (`amount`, `reason?`) | `WalletCreditResultDTO` (`studentId`, `amountCredited`, `balanceBefore`, `balanceAfter`, `creditedByStaffId`) | `400` non-positive amount, `401`, `403` non-staff, `404` unknown student / code, `409` wallet overflow | ✅ Implemented (both lookups) |
| 6. Purchase the course | `POST /api/Courses/{courseId}/purchase` | Student (self only; staff → `403`) | `PurchaseCourseRequestDTO` (`paymentMethodId`, `prepaidCodeNumber?`) | `CoursePurchaseResultDTO` (receipt: `originalPrice`, `paidAmount`, `remainingWalletBalance`, computed `expiresAt`) | `400` invalid payment method/code, `401`, `403`, `404`, `409` already enrolled / not active / unpublished / insufficient wallet / code already redeemed | ✅ Implemented |
| 7. My active courses (after purchase) | `GET /api/Courses/student/{studentId}` | `StudentOwnership` (owner or staff) | — | `EnrolledCourseDTO[]` (active, published, unexpired) | `401`, `403`, `404`, `409` student not active | ✅ Implemented |

### Pricing rule (Steps 4 → 5 → 6)

```text
discount   = prepaidCode.GiveFree || PercentegeDiscount >= 100 ? 100% : PercentegeDiscount%
amountDue  = round(Courses.Price * (100 − discount) / 100, 2, AwayFromZero)   // 0 for free codes
charge     = amountDue, topped up only when the wallet balance is below amountDue   (Step 5, dummy gateway)
paidAmount = amountDue, deducted from the wallet inside the purchase transaction    (Step 6, server re-validated)
```

- **100% code ⇒ `amountDue = 0`:** skip the charge step entirely; purchase deducts nothing and still creates the enrollment (recording the redeemed code).
- **Percentage code ⇒ charge only the discounted remainder**, not the full catalogue price.
- **Staff-funded wallets (Step 5c):** staff can credit any student's wallet directly — by `studentId` or by `studentCode` (e.g. `STU-26-000049`), both fully audit-logged (`StaffWalletCredited` with balances before/after) — so a student whose wallet was topped up at the center skips the card step entirely and purchases straight from the topped-up balance.
- The server never trusts the client's amount: purchase recomputes `paidAmount` from the course price and the code, exactly as in the formula above.

### Key shared rule — Enrollment Validity (`EnrollmentValidity`)

```text
computedExpiresAt = (Courses.ValidityDays != null)
    ? Enrollments.EnrolledAt + Courses.ValidityDays
    : Enrollments.ExpiresAt          // null => never expires
```

Access is granted **only** when the student is `active`, the course is published, the enrollment `IsActive`, and the computed expiry has not passed. A purchase for an expired-but-still-flagged enrollment deactivates that old row inside the purchase transaction so repurchase proceeds; `banned`/`pending_otp` students and unpublished courses are rejected with `409` and never create an enrollment.

---

## 4. Key Response Shapes

```jsonc
// 1. GET /api/Courses/published?... -> 200 PublishedCourseDTO[]
[
  {
    "courseId": 1,
    "name": "Mathematics - Secondary I",
    "thumbnailUrl": "https://cdn.example/courses/1.png",
    "price": 250.00,
    "validityDays": 365,
    "gradeId": 4,
    "gradeName": "1st Secondary",
    "academicTrackId": 1,
    "academicTrackName": "General",
    "createdAt": "2026-08-01T09:00:00"
  }
]

// 2. GET /api/Courses/{courseId} -> 200 CourseDetailsDTO
{
  "courseId": 1,
  "name": "Mathematics - Secondary I",
  "description": "Algebra, geometry and trigonometry for the first secondary year.",
  "thumbnailUrl": "https://cdn.example/courses/1.png",
  "gradeId": 4,
  "gradeName": "1st Secondary",
  "academicTrackId": 1,
  "academicTrackName": "General",
  "price": 250.00,
  "validityDays": 365,
  "createdAt": "2026-08-01T09:00:00",
  "lessonsCount": 24,
  "freePreviewLessonsCount": 3,
  "isEnrolled": false,
  "hasAccess": false
}

// 3a. GET /api/Lessons/course/1 (not enrolled) -> 200 LessonPreviewDTO[]  (free previews only, no URLs)
[
  {
    "lessonId": 11,
    "lessonName": "Course Introduction",
    "orderIndex": 1,
    "isFreePreview": true,
    "contents": [
      { "contentId": 31, "title": "Welcome Video", "contentTypeName": "Video", "videoDuration": 180 }
    ]
  }
]

// 4. POST /api/PrepaidCodes/check -> 200 PrepaidCodeCheckResultDTO
{
  "codeNumber": "STUD30",
  "exists": true,
  "isValid": true,
  "reason": "Valid",
  "message": "This prepaid code gives 30% off.",
  "isFree": false,
  "discountPercentage": 30,
  "codeTypeName": "Percentage Discount",
  "courseId": null,
  "courseName": null
}

// 5. POST /api/PaymentsDev/charge (amount = amountDue after discount) -> 200 FakeChargeResultDTO
{
  "provider": "Fake",
  "providerRef": "fake_s_9f2c…",
  "succeeded": true,
  "status": "Succeeded",
  "failureReason": null,
  "amount": 175.00,
  "walletBalanceAfter": 175.00
}

// 6. POST /api/Courses/1/purchase -> 200 CoursePurchaseResultDTO
{
  "enrollmentId": 42,
  "studentId": 7,
  "courseId": 1,
  "courseName": "Mathematics - Secondary I",
  "enrolledAt": "2026-12-26T10:00:00",
  "expiresAt": "2027-12-26T10:00:00",
  "validityDays": 365,
  "originalPrice": 250.00,
  "paidAmount": 175.00,
  "paymentMethodName": "Card",
  "usedPrepaidCode": true,
  "remainingWalletBalance": 0.00
}
```

---

## 5. Runnable PowerShell Commands (Windows)

```powershell
$base = "http://localhost:5221"

# 0. Login
$login = Invoke-RestMethod -Method Post -Uri "$base/api/Auth/login" `
  -ContentType "application/json" `
  -Body (@{ email = "student@example.com"; password = "YourPassword123!" } | ConvertTo-Json)
$studentId = $login.studentId
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

# 1. Browse published courses (filters are all optional; sortBy = name|price|newest|oldest).
#    Filter option lists for the dropdowns: GET /api/Lookups/grades, /academic-tracks, /payment-methods.
$courses = Invoke-RestMethod -Method Get -Uri "$base/api/Courses/published?page=1&pageSize=50&sortBy=newest" -Headers $headers
$courses | Format-Table courseId, name, price, gradeName, academicTrackName, createdAt
$courseId = $courses[0].courseId

# 2. Course details page (full info + lesson counts + your isEnrolled/hasAccess)
$details = Invoke-RestMethod -Method Get -Uri "$base/api/Courses/$courseId" -Headers $headers
$details | Format-List name, price, lessonsCount, freePreviewLessonsCount, isEnrolled, hasAccess

# 2b. Already enrolled? (drives Buy vs Open button)
$access = Invoke-RestMethod -Method Get -Uri "$base/api/Courses/student/$studentId/access/$courseId" -Headers $headers
$access | Format-List isEnrolled, hasAccess, reason, expiresAt, remainingDays

# 3a/3b. Free previews while not enrolled: the list contains free-preview lessons only,
#        and a free-preview lesson's contents are open; paid lessons stay locked (403).
$previews = Invoke-RestMethod -Method Get -Uri "$base/api/Lessons/course/$courseId" -Headers $headers
$freeContents = Invoke-RestMethod -Method Get -Uri "$base/api/Lessons/$($previews[0].lessonId)/contents" -Headers $headers

# 4. Prepaid-code check (optional; never redeems) — omit this step to pay the full price
$check = Invoke-RestMethod -Method Post -Uri "$base/api/PrepaidCodes/check" -Headers $headers `
  -ContentType "application/json" `
  -Body (@{ codeNumber = "STUD30"; courseId = $courseId } | ConvertTo-Json)
$check | Format-List exists, isValid, isFree, discountPercentage, reason, message

# Price the student (and the dummy charge below) must cover:
#   amountDue = price, or price * (100 - discountPercentage) / 100 when the check is valid (0 when isFree).
$amountDue = if ($check.isValid) {
  if ($check.isFree) { 0 } else { [Math]::Round($courses[0].price * (100 - $check.discountPercentage) / 100, 2) }
} else { $courses[0].price }

# 5. Dummy card charge — top up the wallet with exactly amountDue (skip when amountDue is 0).
#    Test cards: 4242 4242 4242 4242 = success · 4000 0000 0000 0002 = card_declined · 4000 0000 0000 9995 = insufficient_funds
if ($amountDue -gt 0) {
  $charge = Invoke-RestMethod -Method Post -Uri "$base/api/PaymentsDev/charge" -Headers $headers `
    -ContentType "application/json" `
    -Body (@{ amount = $amountDue; cardNumber = "4242 4242 4242 4242" } | ConvertTo-Json)
  $charge | Format-List provider, succeeded, status, failureReason, walletBalanceAfter
  if (-not $charge.succeeded) { throw "Card declined: $($charge.failureReason)" }
}

# 5c. (Staff alternative funding) credit the wallet directly by student id OR student code.
#     Needs a STAFF token (login again as staff and swap the Authorization header), e.g.:
# $byCode = Invoke-RestMethod -Method Post -Uri "$base/api/Staff/students/by-code/STU-26-000049/wallet-credit" `
#   -Headers $staffHeaders -ContentType "application/json" `
#   -Body (@{ amount = $amountDue; reason = "Cash received at center" } | ConvertTo-Json)
# $byCode | Format-List studentId, amountCredited, balanceBefore, balanceAfter

# 6. Purchase (server re-validates the code and the discounted price; wallet is deducted atomically)
$prepaidCodeNumber = if ($check.isValid) { "STUD30" } else { $null }
$purchaseBody = @{ paymentMethodId = 1 }
if ($prepaidCodeNumber) { $purchaseBody.prepaidCodeNumber = $prepaidCodeNumber }
$receipt = Invoke-RestMethod -Method Post -Uri "$base/api/Courses/$courseId/purchase" -Headers $headers `
  -ContentType "application/json" -Body ($purchaseBody | ConvertTo-Json)
$receipt | Format-List enrollmentId, originalPrice, paidAmount, expiresAt, remainingWalletBalance

# 7. The purchased course now appears in the student's active courses → continue in STUDENT_LEARNING_FLOW.md
$mine = Invoke-RestMethod -Method Get -Uri "$base/api/Courses/student/$studentId" -Headers $headers
$mine | Format-Table courseId, name, remainingDays, expiresAt
```

---

## 6. Design Gaps & Recommended Enhancements

1. **Catalogue filters — implemented:** `GET /api/Courses/published` now accepts `name` (contains), `gradeId`, `academicTrackId`, `minPrice`/`maxPrice`, a release-date range over `Courses.CreatedAt`, and `sortBy` (`name`/`price`/`newest`/`oldest`); `PublishedCourseDTO` carries grade/track names and `createdAt`, and `GET /api/Lookups/grades|academic-tracks|payment-methods` feeds the dropdowns. Remaining nicety: there is still no dedicated publish-date column — `CreatedAt` doubles as the release date; add a `PublishedAt` column (set when a course is published) and filter/sort on it if the business ever needs "release date" to differ from creation date.
2. **Course details endpoint — implemented:** `GET /api/Courses/{courseId}` returns `CourseDetailsDTO` (full info + lesson counts + the caller's `isEnrolled`/`hasAccess`); staff see any course, students only published ones (`404` otherwise).
3. **Free-preview gate — implemented:** non-enrolled students may list and open the free-preview lessons of a published course; all other lessons stay locked until purchase (staff/enrolled see everything, prerequisite-exam rule unchanged for enrolled students). Decision taken: watching a free preview records a lesson view like any other lesson (and a `MaxViews` set on that free lesson still applies) — keep free-preview lessons' `MaxViews` null unless that counting is intended.
4. **Production payments:** the dummy gateway is Development-only by design. Before any real money moves, bind a real provider (Paymob/Kashier/Fawry) to `IExternalPaymentGateway`, credit wallets **only** from a verified webhook (`VerifyWebhookAsync`), keep raw card data off our servers (hosted checkout/tokenization), and delete/disable the `PaymentsDev` surface in production (it already 404s outside Development).
5. **Charge idempotency:** purchase itself is safe against double-charge (a second attempt is `409` already-enrolled), but a double-submitted dummy/real charge would credit the wallet twice. Reusing one merchant reference per buy-button attempt (and recording it before crediting) makes charge retries safe; today the fake gateway mints a fresh `providerRef` per call.
6. **Student activation prerequisite:** purchase rejects non-active students (`pending_otp`, `banned`) with `409`. Self-registration exists, but there is no OTP/activation endpoint yet, so a freshly registered student cannot complete this flow until staff (or a future OTP flow) activates the account.
7. **Structured purchase error codes:** failures are plain-text messages (invalid code, wrong-course code, insufficient wallet, already enrolled — all `400`/`409`). A machine-readable `reason` code per failure would let the UI route the student to the right recovery (fix the code, top up the wallet, or open the course) without string matching. The audit side is already covered: failed purchases are recorded as `PurchaseFailed` by `AuditMiddleware`, successful ones as `CoursePurchased` by the purchase service.
