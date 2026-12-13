SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
BEGIN TRAN;

-- ============================================================
-- PHASE 0: lookup tables (fixed ids; identity tables use IDENTITY_INSERT)
-- ============================================================
SET IDENTITY_INSERT dbo.AcademicTracks ON;
INSERT INTO dbo.AcademicTracks (id, TrackName) VALUES
 (1,N'General'),(2,N'Bachelours'),(3,N'Azhary');
SET IDENTITY_INSERT dbo.AcademicTracks OFF;

SET IDENTITY_INSERT dbo.Grades ON;
INSERT INTO dbo.Grades (id, GradeName) VALUES
 (1,N'Preparatory I'),(2,N'Preparatory II'),(3,N'Preparatory III'),
 (4,N'Secondary I'),(5,N'Secondary II'),(6,N'Secondary III'),
 (7,N'High School I'),(8,N'High School II'),(9,N'High School III');
SET IDENTITY_INSERT dbo.Grades OFF;

INSERT INTO dbo.ContentTypes (id, TypeName) VALUES
 (1,N'Video'),(2,N'PDF'),(3,N'Image'),(4,N'Text');

INSERT INTO dbo.PrepaidCodesTypes (id, TypeName) VALUES
 (1,N'Percentage Discount'),(2,N'Free Course');

SET IDENTITY_INSERT dbo.QuestionTypes ON;
INSERT INTO dbo.QuestionTypes (id, TypeName) VALUES
 (1,N'MCQ'),(2,N'True/False'),(3,N'Essay');
SET IDENTITY_INSERT dbo.QuestionTypes OFF;

SET IDENTITY_INSERT dbo.PaymentMethods ON;
INSERT INTO dbo.PaymentMethods (id, MethodName) VALUES
 (1,N'Card'),(2,N'Vodafone Cash'),(3,N'Fawry'),(4,N'Orange Cash'),(5,N'Etisalat Cash');
SET IDENTITY_INSERT dbo.PaymentMethods OFF;

SET IDENTITY_INSERT dbo.AttemptStatusTypes ON;
INSERT INTO dbo.AttemptStatusTypes (id, StatusName) VALUES
 (1,N'In Progress'),(2,N'Submitted'),(3,N'Graded');
SET IDENTITY_INSERT dbo.AttemptStatusTypes OFF;

-- ============================================================
-- PHASE 1: People (ids 1-6 staff, 7-24 students)
-- ============================================================
SET IDENTITY_INSERT dbo.People ON;
INSERT INTO dbo.People
 (id,FirstName,SecondName,ThirdName,LastName,Address,PhoneNumber,Email,PasswordHash,BirthDate,Image,NationalNumber,GovernateID)
SELECT v.n, v.fn, v.sn, v.tn, v.ln,
       N'Street ' + CAST(v.n AS nvarchar(10)) + N', Egypt',
       N'+20' + RIGHT(N'0000000000' + CAST(1000000000 + v.n AS nvarchar(20)),10),
       N'user' + CAST(v.n AS nvarchar(10)) + N'.s3bthalk@example.com',
       N'$2a$04$' + REPLICATE(N'a',53),
       DATEADD(year, -CASE WHEN v.n <= 6 THEN 30 + v.n ELSE 18 + v.n END, CAST('2026-01-01' AS datetime)),
       NULL,
       RIGHT(N'00000000000000' + CAST(29001010000000 + v.n AS nvarchar(20)),14),
       1 + (v.n - 1) % 27
FROM (VALUES
 (1,N'Ahmed',N'Mohamed',N'Abdelrahman',N'Hassan'),
 (2,N'Sara',N'Mahmoud',N'Ahmed',N'El-Sayed'),
 (3,N'Mostafa',N'Ahmed',N'Mohamed',N'Nabil'),
 (4,N'Fatma',N'Hassan',N'Ali',N'Mahmoud'),
 (5,N'Mohamed',N'Ali',N'Hassan',N'Fathy'),
 (6,N'Karim',N'Mahmoud',N'Ahmed',N'Zaki'),
 (7,N'Omar',N'Ahmed',N'Fathy',N'Mohamed'),
 (8,N'Mariam',N'Hassan',N'Ali',N'Mahmoud'),
 (9,N'Youssef',N'Ahmed',N'Nabil',N'Hassan'),
 (10,N'Aisha',N'Mohamed',N'Ali',N'Said'),
 (11,N'Mahmoud',N'Ahmed',N'Fathy',N'Abdelrahman'),
 (12,N'Zeinab',N'Hassan',N'Mohamed',N'Ali'),
 (13,N'Ali',N'Mahmoud',N'Ahmed',N'Nabil'),
 (14,N'Reem',N'Ahmed',N'Hassan',N'Fathy'),
 (15,N'Khaled',N'Mohamed',N'Ali',N'Mahmoud'),
 (16,N'Nour',N'Hassan',N'Ahmed',N'Zaki'),
 (17,N'Abdelrahman',N'Mahmoud',N'Fathy',N'Ali'),
 (18,N'Hana',N'Ahmed',N'Mohamed',N'Nabil'),
 (19,N'Ibrahim',N'Hassan',N'Ali',N'Mahmoud'),
 (20,N'Salma',N'Mohamed',N'Ahmed',N'Fathy'),
 (21,N'Eslam',N'Mahmoud',N'Hassan',N'Zaki'),
 (22,N'Doaa',N'Ahmed',N'Ali',N'Nabil'),
 (23,N'Tarek',N'Mohamed',N'Hassan',N'Fathy'),
 (24,N'Radwa',N'Mahmoud',N'Ahmed',N'Zaki')
) AS v(n,fn,sn,tn,ln);
SET IDENTITY_INSERT dbo.People OFF;

-- ============================================================
-- PHASE 2: Centers
-- ============================================================
SET IDENTITY_INSERT dbo.Centers ON;
INSERT INTO dbo.Centers (id,Name,Address,PhoneNumber,Governate) VALUES
 (1,N'Cairo Learning Center',N'10 Tahrir St, Cairo',N'+20100000001',1),
 (2,N'Giza Learning Center',N'5 Pyramid St, Giza',N'+20100000002',14),
 (3,N'Alexandria Learning Center',N'7 Corniche St, Alexandria',N'+20100000003',2);
SET IDENTITY_INSERT dbo.Centers OFF;

-- ============================================================
-- PHASE 3: Staff
-- ============================================================
SET IDENTITY_INSERT dbo.Staff ON;
INSERT INTO dbo.Staff (id,StaffType,PersonID,IsActive) VALUES
 (1,1,1,1),(2,1,2,1),(3,2,3,1),(4,2,4,1),(5,3,5,1),(6,3,6,0);
SET IDENTITY_INSERT dbo.Staff OFF;

-- ============================================================
-- PHASE 4: Courses (CreatedBy = People.id of staff members)
-- ============================================================
SET IDENTITY_INSERT dbo.Courses ON;
INSERT INTO dbo.Courses
 (id,Name,Description,Grade,AcademicTrack,ThumbnailURL,Price,IsPublished,CreatedBy,CreatedAt,ValidityDays)
VALUES
 (1,N'Mathematics - Secondary I',N'Core mathematics for the first secondary grade.',4,1,N'https://cdn.s3bthalk.example/courses/1/thumb.jpg',150.00,1,1,'2025-01-15T10:00:00',365),
 (2,N'Physics - Secondary I',N'Mechanics and basics of physics.',4,2,N'https://cdn.s3bthalk.example/courses/2/thumb.jpg',200.00,1,2,'2025-01-20T10:00:00',365),
 (3,N'Chemistry - Secondary I',N'Introduction to chemical concepts.',4,2,N'https://cdn.s3bthalk.example/courses/3/thumb.jpg',180.00,1,3,'2025-02-01T10:00:00',365),
 (4,N'Arabic Language - Secondary I',N'Arabic grammar and literature fundamentals.',4,1,N'https://cdn.s3bthalk.example/courses/4/thumb.jpg',120.00,1,4,'2025-02-10T10:00:00',365),
 (5,N'English Language - Secondary II',N'English reading, writing and grammar.',5,1,N'https://cdn.s3bthalk.example/courses/5/thumb.jpg',160.00,1,5,'2025-03-01T10:00:00',365),
 (6,N'Biology - Secondary II',N'Cell biology and human systems.',5,2,N'https://cdn.s3bthalk.example/courses/6/thumb.jpg',220.00,1,1,'2025-03-15T10:00:00',365),
 (7,N'History - High School I',N'Modern history curriculum.',7,3,N'https://cdn.s3bthalk.example/courses/7/thumb.jpg',140.00,1,2,'2025-04-01T10:00:00',365),
 (8,N'Economics - High School II',N'Micro and macro economics basics.',8,1,N'https://cdn.s3bthalk.example/courses/8/thumb.jpg',170.00,1,3,'2025-04-15T10:00:00',365),
 (9,N'Mathematics - High School III',N'Advanced mathematics (draft).',9,2,NULL,250.00,0,4,'2025-05-01T10:00:00',NULL);
SET IDENTITY_INSERT dbo.Courses OFF;

-- ============================================================
-- PHASE 5: Lessons (3 per course, RequiredExamID left NULL)
-- ============================================================
SET IDENTITY_INSERT dbo.Lessons ON;
INSERT INTO dbo.Lessons (id,LessonName,LessonDescription,CourseID,OrderIndex,IsFreePreview,RequiredExamID,MaxViews)
SELECT (c.id - 1) * 3 + o.i,
       N'Lesson ' + CAST(o.i AS nvarchar(2)) + N': ' + c.Name,
       N'Lesson ' + CAST(o.i AS nvarchar(2)) + N' of ' + c.Name,
       c.id, o.i, CASE WHEN o.i = 1 THEN 1 ELSE 0 END, NULL,
       CASE WHEN o.i = 1 THEN 10 ELSE NULL END
FROM dbo.Courses c
CROSS JOIN (VALUES (1),(2),(3)) AS o(i);
SET IDENTITY_INSERT dbo.Lessons OFF;

-- ============================================================
-- PHASE 6: Content (Video + PDF per lesson)
-- ============================================================
SET IDENTITY_INSERT dbo.Content ON;
INSERT INTO dbo.Content (id,LessonID,ContentType,ContentURL,Title,OrderIndex,VideoDuration,MaxViews)
SELECT (l.id - 1) * 2 + t.i,
       l.id, t.i,
       N'https://cdn.s3bthalk.example/lessons/' + CAST(l.id AS nvarchar(10))
         + CASE WHEN t.i = 1 THEN N'/video.mp4' ELSE N'/notes.pdf' END,
       N'Lesson ' + CAST(l.id AS nvarchar(10)) + CASE WHEN t.i = 1 THEN N' - Video' ELSE N' - PDF Notes' END,
       t.i,
       CASE WHEN t.i = 1 THEN 600 + (l.id % 6) * 60 ELSE 0 END,
       CASE WHEN t.i = 1 THEN 10 ELSE NULL END
FROM dbo.Lessons l
CROSS JOIN (VALUES (1),(2)) AS t(i);
SET IDENTITY_INSERT dbo.Content OFF;

-- ============================================================
-- PHASE 7: Students
-- ============================================================
SET IDENTITY_INSERT dbo.Students ON;
INSERT INTO dbo.Students
 (id,PersonID,ParentPhoneNumber,Grade,AcademicTrack,WalletBalance,Status,StudentCode,CreatedAt,StudentType,Center)
SELECT v.n, v.n + 6,
       N'+20' + RIGHT(N'0000000000' + CAST(2000000000 + v.n AS nvarchar(20)),10),
       v.grade, v.track, CAST(100 + v.n * 10 AS decimal(10,2)), v.status,
       N'STU-2026-' + RIGHT(N'000' + CAST(v.n AS nvarchar(10)),3),
       DATEADD(day, v.n * 7, CAST('2025-09-01T09:00:00' AS datetime)),
       CASE WHEN v.n <= 6 THEN N'Center' ELSE N'Online' END,
       CASE WHEN v.n <= 6 THEN 1 + (v.n - 1) % 3 ELSE NULL END
FROM (VALUES
 (1,4,1,N'active'),(2,4,1,N'active'),(3,4,2,N'active'),(4,4,2,N'active'),
 (5,4,1,N'active'),(6,4,3,N'active'),(7,5,1,N'active'),(8,5,2,N'active'),
 (9,5,1,N'active'),(10,5,3,N'active'),(11,5,2,N'active'),(12,7,3,N'active'),
 (13,7,1,N'pending_otp'),(14,7,2,N'pending_otp'),(15,8,1,N'active'),
 (16,6,2,N'banned'),(17,6,3,N'banned'),(18,8,1,N'active')
) AS v(n,grade,track,status);
SET IDENTITY_INSERT dbo.Students OFF;

-- ============================================================
-- PHASE 8: PrepaidCodes (manual ids; code 5 inactive and never used)
-- ============================================================
INSERT INTO dbo.PrepaidCodes (id,CodeName,CodeNumber,CourseID,Type,PercentegeDiscount,GiveFree,IsActive) VALUES
 (1,N'Welcome 20 percent',N'WELCOME20',NULL,1,20,0,1),
 (2,N'Math 50 percent',N'MATH50',1,1,50,0,1),
 (3,N'Free Chemistry',N'FREEMATH',3,2,100,1,1),
 (4,N'Physics 30 percent',N'PHYSICS30',2,1,30,0,1),
 (5,N'Old 10 percent',N'OLD10',NULL,1,10,0,0);

-- ============================================================
-- PHASE 9: Enrollments (24 rows; code reuse across students,
--         at most one redemption per student/code)
-- ============================================================
SET IDENTITY_INSERT dbo.Enrollments ON;
INSERT INTO dbo.Enrollments
 (id,StudentID,CourseID,EnrolledAt,ExpiresAt,PaidAmount,PaymentMethod,IsActive,ActivatedBy,UsedCode,CodeID)
SELECT v.n, v.student, v.course,
       CASE WHEN v.enrolled IS NULL
            THEN DATEADD(day, v.n * 3, CAST('2025-12-01T09:00:00' AS datetime))
            ELSE v.enrolled END,
       CASE WHEN c.ValidityDays IS NULL THEN NULL
            ELSE DATEADD(day, c.ValidityDays,
                 CASE WHEN v.enrolled IS NULL
                      THEN DATEADD(day, v.n * 3, CAST('2025-12-01T09:00:00' AS datetime))
                      ELSE v.enrolled END) END,
       CAST(0 AS decimal(10,2)),
       1 + (v.n - 1) % 5,
       CASE WHEN v.n IN (21,22) THEN 0 ELSE 1 END,
       1 + (v.n - 1) % 5,
       CASE WHEN v.code IS NULL THEN 0 ELSE 1 END,
       v.code
FROM (VALUES
 (1,1,1,2,NULL),(2,1,2,1,NULL),(3,2,1,2,NULL),(4,2,3,NULL,NULL),
 (5,3,1,2,NULL),(6,3,4,NULL,NULL),(7,4,2,4,NULL),(8,4,3,3,NULL),
 (9,5,2,4,NULL),(10,5,4,1,NULL),(11,6,3,3,NULL),(12,6,4,1,NULL),
 (13,7,5,1,NULL),(14,7,6,NULL,NULL),(15,8,5,1,NULL),(16,8,6,NULL,NULL),
 (17,9,5,NULL,NULL),(18,9,7,1,NULL),(19,10,6,NULL,NULL),(20,11,6,1,NULL),
 (21,11,7,NULL,CAST('2025-01-15T10:00:00' AS datetime)),
 (22,12,7,NULL,CAST('2025-01-15T10:00:00' AS datetime)),
 (23,15,8,1,NULL),(24,18,8,1,NULL)
) AS v(n,student,course,code,enrolled)
JOIN dbo.Courses c ON c.id = v.course;
SET IDENTITY_INSERT dbo.Enrollments OFF;

UPDATE e
SET PaidAmount = CASE
      WHEN pc.GiveFree = 1 THEN CAST(0 AS decimal(10,2))
      WHEN pc.id IS NOT NULL THEN CAST(c.Price * (1 - pc.PercentegeDiscount / 100.0) AS decimal(10,2))
      ELSE c.Price END
FROM dbo.Enrollments e
JOIN dbo.Courses c ON c.id = e.CourseID
LEFT JOIN dbo.PrepaidCodes pc ON pc.id = e.CodeID;

-- ============================================================
-- PHASE 10: Exams (LessonID and CourseID always from the same course)
-- ============================================================
SET IDENTITY_INSERT dbo.Exams ON;
INSERT INTO dbo.Exams
 (id,Name,LessonID,StartDate,ExpireDate,IsAvaliable,CourseID,ExamType,DurationMinutes,PassingScore,MaxAttemtps,ShuffleQuestions,ShowAnswerAfter)
VALUES
 (1,N'Mathematics Midterm',1,'2026-01-10T00:00:00','2026-06-10T00:00:00',1,1,2,60,60.00,3,1,1),
 (2,N'Physics Quiz 1',4,'2026-02-01T00:00:00','2026-06-30T00:00:00',1,2,2,45,60.00,3,1,1),
 (3,N'Chemistry Homework',7,'2026-02-15T00:00:00','2026-07-15T00:00:00',1,3,1,NULL,50.00,5,0,1),
 (4,N'Arabic Quiz',10,'2026-03-01T00:00:00','2026-07-31T00:00:00',1,4,2,40,60.00,3,0,1),
 (5,N'English Final',13,'2026-04-01T00:00:00','2026-08-31T00:00:00',1,5,3,90,70.00,2,1,0),
 (6,N'Biology Quiz',16,'2026-04-15T00:00:00','2026-09-15T00:00:00',1,6,2,45,60.00,3,1,1),
 (7,N'History Assignment',19,'2026-05-01T00:00:00','2026-10-01T00:00:00',1,7,1,NULL,50.00,5,0,1),
 (8,N'Economics Final',22,'2026-05-15T00:00:00','2026-10-31T00:00:00',1,8,3,90,70.00,2,1,0),
 (9,N'Mathematics Final',3,'2026-06-01T00:00:00','2026-11-30T00:00:00',1,1,3,120,70.00,2,1,0),
 (10,N'Math III Placement',25,'2026-07-01T00:00:00','2026-12-31T00:00:00',1,9,3,90,60.00,3,1,1);
SET IDENTITY_INSERT dbo.Exams OFF;

-- ============================================================
-- PHASE 11: Questions (5 per exam: 4 MCQ + 1 Essay, 20 marks each)
-- ============================================================
SET IDENTITY_INSERT dbo.Questions ON;
INSERT INTO dbo.Questions
 (id,ExamID,QuestionText,QuestionImageURL,QuestionType,Marks,OrderIndex,ExplanationText,ExplanationImageURL)
SELECT (e.id - 1) * 5 + o.i, e.id,
       N'Question ' + CAST(o.i AS nvarchar(2)) + N' for ' + e.Name,
       NULL,
       CASE WHEN o.i = 5 THEN 3 ELSE 1 END,
       CAST(20 AS decimal(5,2)), o.i,
       N'Review the related lesson for the full explanation.',
       NULL
FROM dbo.Exams e
CROSS JOIN (VALUES (1),(2),(3),(4),(5)) AS o(i);
SET IDENTITY_INSERT dbo.Questions OFF;

-- ============================================================
-- PHASE 12: QuestionOptions (4 per MCQ, exactly one correct)
-- ============================================================
SET IDENTITY_INSERT dbo.QuestionOptions ON;
INSERT INTO dbo.QuestionOptions (id,QuestionID,ExamID,IsCorrect,Text,ImageURL)
SELECT (q.id - 1) * 4 + o.i, q.id, q.ExamID,
       CASE WHEN o.i = 1 THEN 1 ELSE 0 END,
       N'Option ' + CAST(o.i AS nvarchar(2)) + N' for Q' + CAST(q.id AS nvarchar(10)),
       NULL
FROM dbo.Questions q
CROSS JOIN (VALUES (1),(2),(3),(4)) AS o(i)
WHERE q.QuestionType = 1;
SET IDENTITY_INSERT dbo.QuestionOptions OFF;

-- ============================================================
-- PHASE 13: backfill Lessons.RequiredExamID from same-course exam
-- ============================================================
UPDATE l
SET RequiredExamID = e.id
FROM dbo.Lessons l
JOIN dbo.Exams e ON e.CourseID = l.CourseID
WHERE l.OrderIndex = 3
  AND e.id = (SELECT MIN(e2.id) FROM dbo.Exams e2 WHERE e2.CourseID = l.CourseID);

-- ============================================================
-- PHASE 14: StudentAttempts (5 in progress, 10 submitted, 7 graded)
-- ============================================================
SET IDENTITY_INSERT dbo.StudentAttempts ON;
INSERT INTO dbo.StudentAttempts (id,StudentID,ExamID,StartedAt,SubmittedAt,Status,TotalScore,GradedByStaff)
SELECT v.n, v.student, v.exam, v.started,
       CASE WHEN v.status = 1 THEN NULL ELSE DATEADD(minute,45,v.started) END,
       v.status, NULL,
       CASE WHEN v.status = 3 THEN 1 + (v.n - 1) % 5 ELSE NULL END
FROM (VALUES
 (1,1,1,1,CAST('2026-02-01T10:00:00' AS datetime)),
 (2,4,2,1,CAST('2026-02-20T11:00:00' AS datetime)),
 (3,7,5,1,CAST('2026-04-15T09:30:00' AS datetime)),
 (4,9,7,1,CAST('2026-06-08T12:00:00' AS datetime)),
 (5,15,8,1,CAST('2026-06-09T13:00:00' AS datetime)),
 (6,1,9,2,CAST('2026-06-15T10:00:00' AS datetime)),
 (7,2,1,2,CAST('2026-03-05T10:00:00' AS datetime)),
 (8,3,4,2,CAST('2026-03-20T11:00:00' AS datetime)),
 (9,4,3,2,CAST('2026-05-02T09:00:00' AS datetime)),
 (10,5,2,2,CAST('2026-04-12T10:00:00' AS datetime)),
 (11,6,3,2,CAST('2026-05-20T11:00:00' AS datetime)),
 (12,7,6,2,CAST('2026-05-15T12:00:00' AS datetime)),
 (13,8,5,2,CAST('2026-05-10T10:00:00' AS datetime)),
 (14,10,6,2,CAST('2026-06-01T09:00:00' AS datetime)),
 (15,11,6,2,CAST('2026-06-10T10:00:00' AS datetime)),
 (16,3,1,3,CAST('2026-04-10T10:00:00' AS datetime)),
 (17,5,4,3,CAST('2026-05-05T10:00:00' AS datetime)),
 (18,6,4,3,CAST('2026-06-01T11:00:00' AS datetime)),
 (19,8,6,3,CAST('2026-07-01T10:00:00' AS datetime)),
 (20,9,5,3,CAST('2026-06-20T10:00:00' AS datetime)),
 (21,18,8,3,CAST('2026-07-10T10:00:00' AS datetime)),
 (22,2,3,3,CAST('2026-06-02T10:00:00' AS datetime))
) AS v(n,student,exam,status,started);
SET IDENTITY_INSERT dbo.StudentAttempts OFF;

-- ============================================================
-- PHASE 15: StudentAnswers (one per attempt/question; option belongs to question)
-- ============================================================
SET IDENTITY_INSERT dbo.StudentAnswers ON;
WITH answers AS (
 SELECT ROW_NUMBER() OVER (ORDER BY a.id, q.id) AS newid,
        a.id AS AttemptID, a.Status,
        q.id AS QuestionID, q.QuestionType, q.Marks, q.OrderIndex,
        CASE WHEN q.QuestionType = 1
             THEN (q.id - 1) * 4 + 1 + ((a.id + q.OrderIndex) % 4)
             ELSE NULL END AS SelectedOption,
        CASE WHEN q.QuestionType = 3
             THEN N'Written answer for attempt ' + CAST(a.id AS nvarchar(10))
             ELSE NULL END AS EssayText,
        CASE
          WHEN a.Status = 1 THEN NULL
          WHEN q.QuestionType = 1
               THEN CASE WHEN ((a.id + q.OrderIndex) % 4) = 0
                         THEN q.Marks ELSE CAST(0 AS decimal(5,2)) END
          WHEN a.Status = 3 THEN CAST(10 + (a.id % 3) * 5 AS decimal(5,2))
          ELSE NULL END AS AwardedMarks,
        CASE WHEN a.Status = 3 AND q.QuestionType = 3
             THEN N'Reviewed by staff.' ELSE NULL END AS StaffFeedback
 FROM dbo.StudentAttempts a
 JOIN dbo.Questions q ON q.ExamID = a.ExamID
 WHERE a.Status <> 1 OR q.OrderIndex <= 2
)
INSERT INTO dbo.StudentAnswers
 (id,AttemptID,QuestionID,SelectedOption,EssayText,EssayImageURL,AwardedMarks,StaffFeedback)
SELECT newid,AttemptID,QuestionID,SelectedOption,EssayText,NULL,AwardedMarks,StaffFeedback
FROM answers;
SET IDENTITY_INSERT dbo.StudentAnswers OFF;

UPDATE a
SET TotalScore = x.Score
FROM dbo.StudentAttempts a
JOIN (SELECT AttemptID, SUM(AwardedMarks) AS Score
      FROM dbo.StudentAnswers GROUP BY AttemptID) x ON x.AttemptID = a.id
WHERE a.Status IN (2,3);

-- ============================================================
-- PHASE 16: LessonViews (every lesson of each actively enrolled course)
-- ============================================================
SET IDENTITY_INSERT dbo.LessonViews ON;
INSERT INTO dbo.LessonViews (id,LessonID,StudentID,ViewCount,LastViewedAt)
SELECT ROW_NUMBER() OVER (ORDER BY e.id, l.id), l.id, e.StudentID,
       1 + ((e.id + l.id) % 10),
       DATEADD(day, l.OrderIndex, DATEADD(day, 20, e.EnrolledAt))
FROM dbo.Enrollments e
JOIN dbo.Lessons l ON l.CourseID = e.CourseID
WHERE e.IsActive = 1;
SET IDENTITY_INSERT dbo.LessonViews OFF;

-- ============================================================
-- Reseed all identity columns to MAX(id)
-- ============================================================
DECLARE @name sysname, @max int, @sql nvarchar(max);
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
 SELECT t.name FROM sys.tables t
 JOIN sys.identity_columns ic ON ic.object_id = t.object_id AND ic.name = N'id';
OPEN cur;
FETCH NEXT FROM cur INTO @name;
WHILE @@FETCH_STATUS = 0
BEGIN
 SET @sql = N'SELECT @m = ISNULL(MAX(id),0) FROM dbo.' + QUOTENAME(@name) + N';';
 EXEC sp_executesql @sql, N'@m int OUTPUT', @m = @max OUTPUT;
 SET @sql = N'DBCC CHECKIDENT(N''dbo.' + @name + N''', RESEED, ' + CAST(@max AS nvarchar(20)) + N') WITH NO_INFOMSGS;';
 EXEC sp_executesql @sql;
 FETCH NEXT FROM cur INTO @name;
END
CLOSE cur;
DEALLOCATE cur;

COMMIT;
PRINT 'POPULATION COMPLETED AND COMMITTED.';
END TRY
BEGIN CATCH
 IF @@TRANCOUNT > 0 ROLLBACK;
 PRINT 'FAILED - ALL CHANGES ROLLED BACK: ' + ERROR_MESSAGE();
 THROW;
END CATCH;
