USE [S3bthalkDB];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @GovernateId int;
DECLARE @GradeId int;
DECLARE @AcademicTrackId int;
DECLARE @PaymentMethodId int;
DECLARE @Person1Id int;
DECLARE @Person2Id int;
DECLARE @Person3Id int;
DECLARE @Person4Id int;
DECLARE @Student1Id int;
DECLARE @Student2Id int;
DECLARE @Student3Id int;
DECLARE @Student4Id int;
DECLARE @CourseId int;
DECLARE @OtherCourseId int;

SELECT TOP (1) @GovernateId = [Id]
FROM [dbo].[Governate]
WHERE [GovernateName] = N'API Test Region'
ORDER BY [Id];

IF @GovernateId IS NULL
BEGIN
	INSERT INTO [dbo].[Governate] ([GovernateName])
	VALUES (N'API Test Region');
	SET @GovernateId = CONVERT(int, SCOPE_IDENTITY());
END;

SELECT TOP (1) @GradeId = [Id]
FROM [dbo].[Grades]
WHERE [GradeName] = N'API Test Grade'
ORDER BY [Id];

IF @GradeId IS NULL
BEGIN
	INSERT INTO [dbo].[Grades] ([GradeName])
	VALUES (N'API Test Grade');
	SET @GradeId = CONVERT(int, SCOPE_IDENTITY());
END;

SELECT TOP (1) @AcademicTrackId = [Id]
FROM [dbo].[AcademicTracks]
WHERE [TrackName] = N'API Test Track'
ORDER BY [Id];

IF @AcademicTrackId IS NULL
BEGIN
	INSERT INTO [dbo].[AcademicTracks] ([TrackName])
	VALUES (N'API Test Track');
	SET @AcademicTrackId = CONVERT(int, SCOPE_IDENTITY());
END;

SELECT TOP (1) @PaymentMethodId = [Id]
FROM [dbo].[PaymentMethods]
WHERE [MethodName] = N'API Test Payment'
ORDER BY [Id];

IF @PaymentMethodId IS NULL
BEGIN
	INSERT INTO [dbo].[PaymentMethods] ([MethodName])
	VALUES (N'API Test Payment');
	SET @PaymentMethodId = CONVERT(int, SCOPE_IDENTITY());
END;

INSERT INTO [dbo].[People]
	([FirstName], [SecondName], [ThirdName], [LastName], [PhoneNumber], [Email], [PasswordHash], [GovernateID], [NationalNumber])
SELECT seed.[FirstName], seed.[SecondName], seed.[ThirdName], seed.[LastName], seed.[PhoneNumber], seed.[Email], seed.[PasswordHash], @GovernateId, seed.[NationalNumber]
FROM (VALUES
	(N'Maya', N'Noor', N'A.', N'Hassan', N'+201000000001', N'maya.noor.api-test@example.test', N'TEST-NOT-A-VALID-HASH', N'API-TEST-10001'),
	(N'Omar', N'Adel', N'B.', N'Fathy', N'+201000000002', N'omar.adel.api-test@example.test', N'TEST-NOT-A-VALID-HASH', N'API-TEST-10002'),
	(N'Lina', N'Samir', N'C.', N'Kamal', N'+201000000003', N'lina.samir.api-test@example.test', N'TEST-NOT-A-VALID-HASH', N'API-TEST-10003'),
	(N'Youssef', N'Karim', N'D.', N'Nabil', N'+201000000004', N'youssef.karim.api-test@example.test', N'TEST-NOT-A-VALID-HASH', N'API-TEST-10004')
) AS seed ([FirstName], [SecondName], [ThirdName], [LastName], [PhoneNumber], [Email], [PasswordHash], [NationalNumber])
WHERE NOT EXISTS
(
	SELECT 1
	FROM [dbo].[People] AS existing
	WHERE existing.[Email] = seed.[Email]
);

SELECT @Person1Id = [Id] FROM [dbo].[People] WHERE [Email] = N'maya.noor.api-test@example.test';
SELECT @Person2Id = [Id] FROM [dbo].[People] WHERE [Email] = N'omar.adel.api-test@example.test';
SELECT @Person3Id = [Id] FROM [dbo].[People] WHERE [Email] = N'lina.samir.api-test@example.test';
SELECT @Person4Id = [Id] FROM [dbo].[People] WHERE [Email] = N'youssef.karim.api-test@example.test';

INSERT INTO [dbo].[Students]
	([PersonID], [ParentPhoneNumber], [Grade], [AcademicTrack], [WalletBalance], [Status], [StudentCode], [CreatedAt], [StudentType], [Center])
SELECT seed.[PersonId], seed.[ParentPhoneNumber], @GradeId, @AcademicTrackId, seed.[WalletBalance], N'Active', seed.[StudentCode], GETDATE(), N'Regular', NULL
FROM (VALUES
	(@Person1Id, N'+201100000001', CAST(100.00 AS decimal(10, 2)), N'API-TEST-STU-001'),
	(@Person2Id, N'+201100000002', CAST(50.00 AS decimal(10, 2)), N'API-TEST-STU-002'),
	(@Person3Id, N'+201100000003', CAST(0.00 AS decimal(10, 2)), N'API-TEST-STU-003'),
	(@Person4Id, N'+201100000004', CAST(25.00 AS decimal(10, 2)), N'API-TEST-STU-004')
) AS seed ([PersonId], [ParentPhoneNumber], [WalletBalance], [StudentCode])
WHERE NOT EXISTS
(
	SELECT 1
	FROM [dbo].[Students] AS existing
	WHERE existing.[StudentCode] = seed.[StudentCode]
);

SELECT @Student1Id = [Id] FROM [dbo].[Students] WHERE [StudentCode] = N'API-TEST-STU-001';
SELECT @Student2Id = [Id] FROM [dbo].[Students] WHERE [StudentCode] = N'API-TEST-STU-002';
SELECT @Student3Id = [Id] FROM [dbo].[Students] WHERE [StudentCode] = N'API-TEST-STU-003';
SELECT @Student4Id = [Id] FROM [dbo].[Students] WHERE [StudentCode] = N'API-TEST-STU-004';

INSERT INTO [dbo].[Courses]
	([Name], [Description], [Grade], [AcademicTrack], [Price], [IsPublished], [CreatedBy], [ValidityDays])
SELECT seed.[Name], seed.[Description], @GradeId, @AcademicTrackId, seed.[Price], 1, 1, 365
FROM (VALUES
	(N'API Test Student List Course', N'Course for testing active student listing.', CAST(150.00 AS decimal(10, 2))),
	(N'API Test Other Course', N'Separate course for filtering tests.', CAST(100.00 AS decimal(10, 2)))
) AS seed ([Name], [Description], [Price])
WHERE NOT EXISTS
(
	SELECT 1
	FROM [dbo].[Courses] AS existing
	WHERE existing.[Grade] = @GradeId
	  AND existing.[Name] = seed.[Name]
);

SELECT @CourseId = [Id]
FROM [dbo].[Courses]
WHERE [Grade] = @GradeId AND [Name] = N'API Test Student List Course';

SELECT @OtherCourseId = [Id]
FROM [dbo].[Courses]
WHERE [Grade] = @GradeId AND [Name] = N'API Test Other Course';

INSERT INTO [dbo].[Enrollments]
	([StudentID], [CourseID], [EnrolledAt], [ExpiresAt], [PaidAmount], [PaymentMethod], [IsActive], [ActivatedBy], [UsedCode], [CodeID])
SELECT seed.[StudentId], seed.[CourseId], GETDATE(), DATEADD(day, 365, GETDATE()), seed.[PaidAmount], @PaymentMethodId, seed.[IsActive], NULL, 0, NULL
FROM (VALUES
	(@Student1Id, @CourseId, CAST(150.00 AS decimal(10, 2)), CAST(1 AS bit)),
	(@Student2Id, @CourseId, CAST(150.00 AS decimal(10, 2)), CAST(1 AS bit)),
	(@Student3Id, @CourseId, CAST(0.00 AS decimal(10, 2)), CAST(0 AS bit)),
	(@Student4Id, @OtherCourseId, CAST(100.00 AS decimal(10, 2)), CAST(1 AS bit))
) AS seed ([StudentId], [CourseId], [PaidAmount], [IsActive])
WHERE NOT EXISTS
(
	SELECT 1
	FROM [dbo].[Enrollments] AS existing
	WHERE existing.[StudentID] = seed.[StudentId]
	  AND existing.[CourseID] = seed.[CourseId]
	  AND existing.[IsActive] = seed.[IsActive]
);

COMMIT TRANSACTION;

SELECT @CourseId AS [TestCourseId],
	   N'/api/Students/all/' + CONVERT(nvarchar(20), @CourseId) AS [SuggestedRequestPath];

SELECT student.[StudentCode], person.[Email], enrollment.[IsActive]
FROM [dbo].[Enrollments] AS enrollment
JOIN [dbo].[Students] AS student ON student.[Id] = enrollment.[StudentID]
JOIN [dbo].[People] AS person ON person.[Id] = student.[PersonID]
WHERE enrollment.[CourseID] = @CourseId
ORDER BY student.[StudentCode];
