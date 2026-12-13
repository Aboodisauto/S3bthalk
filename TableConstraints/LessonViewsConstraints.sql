ALTER TABLE LessonViews
ADD CONSTRAINT LessonViews_UniqueLessonStudent UNIQUE (LessonID, StudentID),
CONSTRAINT LessonViews_CheckViewsCount CHECK (ViewCount > -1)