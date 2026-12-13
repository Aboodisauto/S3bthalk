CREATE NONCLUSTERED INDEX IX_StudentAnswers_AttemptID
ON StudentAnswers (AttemptID);

CREATE NONCLUSTERED INDEX IX_StudentAnswers_AttemptQuestion
ON StudentAnswers (AttemptID,QuestionID);