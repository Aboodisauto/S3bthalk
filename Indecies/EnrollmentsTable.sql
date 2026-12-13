CREATE NONCLUSTERED INDEX IX_Enrollments_CourseID
ON Enrollments (CourseID);

CREATE NONCLUSTERED INDEX IX_Enrollments_StudentID
ON Enrollments (StudentID);

CREATE NONCLUSTERED INDEX IX_Enrollments_CourseStudentID
ON Enrollments (CourseID,StudentID);