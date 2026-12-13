ALTER TABLE Exams
ADD CONSTRAINT Exams_UniqueLessonCourse UNIQUE (LessonID, CourseID)