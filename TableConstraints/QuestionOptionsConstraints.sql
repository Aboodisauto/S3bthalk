ALTER TABLE QuestionOptions
ADD CONSTRAINT QuestionOptions_UQQuestionIDExamID UNIQUE (QuestionID ,ExamID)