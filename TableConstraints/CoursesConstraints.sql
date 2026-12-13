ALTER TABLE Courses
ADD CONSTRAINT Courses_UniqueNameGrade UNIQUE (Grade, Name)