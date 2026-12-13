SET NOCOUNT ON;
PRINT '=== ROW COUNTS ===';
SELECT t.name AS [Table], SUM(p.rows) AS [Rows]
FROM sys.tables t JOIN sys.partitions p ON p.object_id=t.object_id AND p.index_id IN (0,1)
WHERE t.name <> 'sysdiagrams'
GROUP BY t.name ORDER BY t.name;

PRINT '=== FK INTEGRITY (all violations expected 0) ===';
DECLARE @fkName sysname, @parent sysname, @parentCol sysname, @ref sysname, @refCol sysname, @cnt int, @sql nvarchar(max);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR
SELECT fk.name, OBJECT_NAME(fk.parent_object_id),
 (SELECT TOP 1 cc.name FROM sys.foreign_key_columns fkc JOIN sys.columns cc ON cc.object_id=fkc.parent_object_id AND cc.column_id=fkc.parent_column_id WHERE fkc.constraint_object_id=fk.object_id),
 OBJECT_NAME(fk.referenced_object_id),
 (SELECT TOP 1 rc.name FROM sys.foreign_key_columns fkc JOIN sys.columns rc ON rc.object_id=fkc.referenced_object_id AND rc.column_id=fkc.referenced_column_id WHERE fkc.constraint_object_id=fk.object_id)
FROM sys.foreign_keys fk;
OPEN c;
FETCH NEXT FROM c INTO @fkName,@parent,@parentCol,@ref,@refCol;
WHILE @@FETCH_STATUS = 0
BEGIN
 SET @sql = N'SELECT @c = COUNT(*) FROM dbo.'+QUOTENAME(@parent)+N' ch LEFT JOIN dbo.'+QUOTENAME(@ref)+N' p ON ch.'+QUOTENAME(@parentCol)+N'=p.'+QUOTENAME(@refCol)+N' WHERE ch.'+QUOTENAME(@parentCol)+N' IS NOT NULL AND p.'+QUOTENAME(@refCol)+N' IS NULL;';
 EXEC sp_executesql @sql, N'@c int OUTPUT', @c=@cnt OUTPUT;
 IF @cnt > 0 PRINT 'VIOLATION ' + @fkName + ': ' + CAST(@cnt AS varchar(20));
 FETCH NEXT FROM c INTO @fkName,@parent,@parentCol,@ref,@refCol;
END
CLOSE c; DEALLOCATE c;
PRINT 'FK scan complete (no VIOLATION lines = clean).';

PRINT '=== BUSINESS RULE CHECKS (BadRows must be 0) ===';
SELECT 'MCQ with != 1 correct option' AS [Check], COUNT(*) AS BadRows
 FROM dbo.Questions q WHERE q.QuestionType=1
  AND (SELECT COUNT(*) FROM dbo.QuestionOptions o WHERE o.QuestionID=q.id AND o.IsCorrect=1) <> 1
UNION ALL
SELECT 'Options attached to non-MCQ question', COUNT(*)
 FROM dbo.QuestionOptions o JOIN dbo.Questions q ON q.id=o.QuestionID WHERE q.QuestionType<>1
UNION ALL
SELECT 'Exam lesson belongs to different course', COUNT(*)
 FROM dbo.Exams e JOIN dbo.Lessons l ON l.id=e.LessonID WHERE l.CourseID<>e.CourseID
UNION ALL
SELECT 'Lesson prerequisite exam from other course', COUNT(*)
 FROM dbo.Lessons l JOIN dbo.Exams e ON e.id=l.RequiredExamID WHERE e.CourseID<>l.CourseID
UNION ALL
SELECT 'Selected option belongs to other question', COUNT(*)
 FROM dbo.StudentAnswers a JOIN dbo.QuestionOptions o ON o.id=a.SelectedOption WHERE o.QuestionID<>a.QuestionID
UNION ALL
SELECT 'Answer for question not in attempt exam', COUNT(*)
 FROM dbo.StudentAnswers a JOIN dbo.StudentAttempts sa ON sa.id=a.AttemptID JOIN dbo.Questions q ON q.id=a.QuestionID WHERE q.ExamID<>sa.ExamID
UNION ALL
SELECT 'Inactive prepaid code used', COUNT(*)
 FROM dbo.Enrollments e JOIN dbo.PrepaidCodes pc ON pc.id=e.CodeID WHERE pc.IsActive=0
UNION ALL
SELECT 'Course-specific code used on wrong course', COUNT(*)
 FROM dbo.Enrollments e JOIN dbo.PrepaidCodes pc ON pc.id=e.CodeID WHERE pc.CourseID IS NOT NULL AND pc.CourseID<>e.CourseID
UNION ALL
SELECT 'Student redeemed same code twice', COUNT(*)
 FROM (SELECT StudentID,CodeID FROM dbo.Enrollments WHERE CodeID IS NOT NULL GROUP BY StudentID,CodeID HAVING COUNT(*)>1) x
UNION ALL
SELECT 'UsedCode inconsistent with CodeID', COUNT(*)
 FROM dbo.Enrollments WHERE (CodeID IS NULL AND UsedCode<>0) OR (CodeID IS NOT NULL AND UsedCode<>1)
UNION ALL
SELECT 'PaidAmount does not match price/discount', COUNT(*)
 FROM dbo.Enrollments e JOIN dbo.Courses c ON c.id=e.CourseID LEFT JOIN dbo.PrepaidCodes pc ON pc.id=e.CodeID
 WHERE e.PaidAmount <> CASE WHEN pc.GiveFree=1 THEN CAST(0 AS decimal(10,2))
   WHEN pc.id IS NOT NULL THEN CAST(c.Price*(1-pc.PercentegeDiscount/100.0) AS decimal(10,2)) ELSE c.Price END
UNION ALL
SELECT 'Attempt status field inconsistency', COUNT(*)
 FROM dbo.StudentAttempts
 WHERE (Status=1 AND (SubmittedAt IS NOT NULL OR TotalScore IS NOT NULL OR GradedByStaff IS NOT NULL))
    OR (Status=2 AND (SubmittedAt IS NULL OR TotalScore IS NULL OR GradedByStaff IS NOT NULL))
    OR (Status=3 AND (SubmittedAt IS NULL OR TotalScore IS NULL OR GradedByStaff IS NULL))
UNION ALL
SELECT 'Submitted attempt score != sum of awarded marks', COUNT(*)
 FROM dbo.StudentAttempts a
 WHERE a.Status IN (2,3) AND ISNULL(a.TotalScore,-1) <> ISNULL((SELECT SUM(s.AwardedMarks) FROM dbo.StudentAnswers s WHERE s.AttemptID=a.id),-1)
UNION ALL
SELECT 'Attempt started outside exam window', COUNT(*)
 FROM dbo.StudentAttempts a JOIN dbo.Exams e ON e.id=a.ExamID
 WHERE a.StartedAt<e.StartDate OR a.StartedAt>e.ExpireDate
UNION ALL
SELECT 'Attempt after enrollment expiry', COUNT(*)
 FROM dbo.StudentAttempts a JOIN dbo.Enrollments en ON en.StudentID=a.StudentID
 JOIN dbo.Exams e ON e.id=a.ExamID AND en.CourseID=e.CourseID
 WHERE en.IsActive=1 AND a.StartedAt > ISNULL(en.ExpiresAt,'9999-12-31')
UNION ALL
SELECT 'Submitted before started', COUNT(*)
 FROM dbo.StudentAttempts WHERE SubmittedAt IS NOT NULL AND SubmittedAt<StartedAt
UNION ALL
SELECT 'Exam expiry not after start', COUNT(*)
 FROM dbo.Exams WHERE ExpireDate<=StartDate
UNION ALL
SELECT 'Enrollment expiry before enrollment', COUNT(*)
 FROM dbo.Enrollments WHERE ExpiresAt IS NOT NULL AND ExpiresAt<EnrolledAt
UNION ALL
SELECT 'Lesson view outside enrollment window', COUNT(*)
 FROM dbo.LessonViews v JOIN dbo.Enrollments e ON e.StudentID=v.StudentID
 JOIN dbo.Lessons l ON l.id=v.LessonID AND l.CourseID=e.CourseID
 WHERE v.LastViewedAt > ISNULL(e.ExpiresAt,'9999-12-31')
UNION ALL
SELECT 'Banned/pending student with active enrollment', COUNT(*)
 FROM dbo.Enrollments e JOIN dbo.Students s ON s.id=e.StudentID
 WHERE e.IsActive=1 AND s.Status<>'active'
UNION ALL
SELECT 'Center-type student without center', COUNT(*)
 FROM dbo.Students WHERE StudentType=N'Center' AND Center IS NULL
UNION ALL
SELECT 'Online-type student with center', COUNT(*)
 FROM dbo.Students WHERE StudentType=N'Online' AND Center IS NOT NULL
UNION ALL
SELECT 'Unpublished course with enrollment', COUNT(*)
 FROM dbo.Enrollments e JOIN dbo.Courses c ON c.id=e.CourseID WHERE c.IsPublished=0;

PRINT '=== SAMPLE REPORT: student enrollments and attempts ===';
SELECT TOP 15 s.StudentCode, p.FirstName, c.Name AS Course, e.IsActive,
       pc.CodeNumber AS RedeemedCode, e.PaidAmount,
       (SELECT COUNT(*) FROM dbo.StudentAttempts a JOIN dbo.Exams x ON x.id=a.ExamID
        WHERE a.StudentID=s.id AND x.CourseID=c.id) AS Attempts
FROM dbo.Students s JOIN dbo.People p ON p.id=s.PersonID
JOIN dbo.Enrollments e ON e.StudentID=s.id JOIN dbo.Courses c ON c.id=e.CourseID
LEFT JOIN dbo.PrepaidCodes pc ON pc.id=e.CodeID
ORDER BY s.id, e.id;
