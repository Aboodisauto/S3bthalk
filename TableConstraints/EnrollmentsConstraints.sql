CREATE UNIQUE NONCLUSTERED INDEX IX_Enrollments_UniqueActiveStudentCourse
ON dbo.Enrollments (StudentID, CourseID)
WHERE IsActive = 1;