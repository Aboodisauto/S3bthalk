CREATE NONCLUSTERED INDEX IX_StudentAttempts_StudentID
ON StudentAttempts (StudentID);

CREATE NONCLUSTERED INDEX IX_StudentAttempts_StudentExamID
ON StudentAttempts (StudentID,ExamID);

CREATE NONCLUSTERED INDEX IX_StudentAttempts_ExamID
ON StudentAttempts (ExamID);
