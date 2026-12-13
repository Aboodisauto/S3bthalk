using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace S3bthalkDataAccess.Models;

public partial class S3bthalkDbContext : DbContext
{
    public S3bthalkDbContext()
    {
    }

    public S3bthalkDbContext(DbContextOptions<S3bthalkDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AcademicTrack> AcademicTracks { get; set; }

    public virtual DbSet<AuditLog> AuditLogs { get; set; }

    public virtual DbSet<AttemptStatusType> AttemptStatusTypes { get; set; }

    public virtual DbSet<Center> Centers { get; set; }

    public virtual DbSet<Content> Contents { get; set; }

    public virtual DbSet<ContentType> ContentTypes { get; set; }

    public virtual DbSet<Course> Courses { get; set; }

    public virtual DbSet<Enrollment> Enrollments { get; set; }

    public virtual DbSet<Exam> Exams { get; set; }

    public virtual DbSet<ExamType> ExamTypes { get; set; }

    public virtual DbSet<Governate> Governates { get; set; }

    public virtual DbSet<Grade> Grades { get; set; }

    public virtual DbSet<Lesson> Lessons { get; set; }

    public virtual DbSet<LessonView> LessonViews { get; set; }

    public virtual DbSet<PaymentMethod> PaymentMethods { get; set; }

    public virtual DbSet<Person> People { get; set; }

    public virtual DbSet<PrepaidCode> PrepaidCodes { get; set; }

    public virtual DbSet<PrepaidCodesType> PrepaidCodesTypes { get; set; }

    public virtual DbSet<Question> Questions { get; set; }

    public virtual DbSet<QuestionOption> QuestionOptions { get; set; }

    public virtual DbSet<QuestionType> QuestionTypes { get; set; }

    public virtual DbSet<RefreshToken> RefreshTokens { get; set; }

    public virtual DbSet<Staff> Staff { get; set; }

    public virtual DbSet<StaffType> StaffTypes { get; set; }

    public virtual DbSet<Student> Students { get; set; }

    public virtual DbSet<StudentAnswer> StudentAnswers { get; set; }

    public virtual DbSet<StudentAttempt> StudentAttempts { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Server=.;Database=S3bthalkDB;User Id=sa;Password=123456;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AcademicTrack>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TrackName).HasMaxLength(50);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasIndex(e => e.CreatedAt, "IX_AuditLogs_CreatedAt").IsDescending();

            entity.HasIndex(e => new { e.EventType, e.CreatedAt }, "IX_AuditLogs_EventType_CreatedAt").IsDescending(false, true);

            entity.HasIndex(e => new { e.ActorPersonId, e.CreatedAt }, "IX_AuditLogs_Actor_CreatedAt").IsDescending(false, true);

            entity.HasIndex(e => new { e.TargetEmail, e.CreatedAt }, "IX_AuditLogs_TargetEmail_CreatedAt").IsDescending(false, true);

            entity.HasIndex(e => new { e.SourceIp, e.CreatedAt }, "IX_AuditLogs_SourceIp_CreatedAt").IsDescending(false, true);

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_AuditLogs_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.ActorEmail).HasMaxLength(50);
            entity.Property(e => e.Details).HasMaxLength(1000);
            entity.Property(e => e.EventType).HasMaxLength(50);
            entity.Property(e => e.HttpMethod).HasMaxLength(10);
            entity.Property(e => e.Outcome).HasMaxLength(20);
            entity.Property(e => e.Reason).HasMaxLength(200);
            entity.Property(e => e.RequestPath).HasMaxLength(500);
            entity.Property(e => e.SourceIp).HasMaxLength(45);
            entity.Property(e => e.TargetEmail).HasMaxLength(50);
            entity.Property(e => e.TargetType).HasMaxLength(100);
            entity.Property(e => e.UserAgent).HasMaxLength(500);
        });

        modelBuilder.Entity<AttemptStatusType>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.StatusName).HasMaxLength(50);
        });

        modelBuilder.Entity<Center>(entity =>
        {
            entity.HasIndex(e => e.Address, "Centers_UniqueAddress").IsUnique();

            entity.HasIndex(e => e.Name, "Centers_UniqueName").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Address).HasMaxLength(120);
            entity.Property(e => e.Name).HasMaxLength(50);
            entity.Property(e => e.PhoneNumber).HasMaxLength(13);

            entity.HasOne(d => d.GovernateNavigation).WithMany(p => p.Centers)
                .HasForeignKey(d => d.Governate)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Centers_Governate");
        });

        modelBuilder.Entity<Content>(entity =>
        {
            entity.ToTable("Content");

            entity.HasIndex(e => e.LessonId, "IX_Content_LessonID");

            entity.HasIndex(e => new { e.LessonId, e.OrderIndex }, "UQ_Content_LessonOrder").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ContentUrl)
                .HasMaxLength(500)
                .HasColumnName("ContentURL");
            entity.Property(e => e.LessonId).HasColumnName("LessonID");
            entity.Property(e => e.Title).HasMaxLength(100);

            entity.HasOne(d => d.ContentTypeNavigation).WithMany(p => p.Contents)
                .HasForeignKey(d => d.ContentType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Content_ContentTypes");

            entity.HasOne(d => d.Lesson).WithMany(p => p.Contents)
                .HasForeignKey(d => d.LessonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Content_Lessons");
        });

        modelBuilder.Entity<ContentType>(entity =>
        {
            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.TypeName).HasMaxLength(100);
        });

        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasIndex(e => new { e.Grade, e.Name }, "Courses_UniqueNameGrade").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_Courses_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Name).HasMaxLength(50);
            entity.Property(e => e.Price).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.ThumbnailUrl).HasColumnName("ThumbnailURL");

            entity.HasOne(d => d.AcademicTrackNavigation).WithMany(p => p.Courses)
                .HasForeignKey(d => d.AcademicTrack)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Courses_AcademicTracks");

            entity.HasOne(d => d.GradeNavigation).WithMany(p => p.Courses)
                .HasForeignKey(d => d.Grade)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Courses_Grades");
        });

        modelBuilder.Entity<Enrollment>(entity =>
        {
            entity.HasIndex(e => new { e.StudentId, e.CourseId }, "IX_Enrollments_UniqueActiveStudentCourse")
                .IsUnique()
                .HasFilter("([IsActive]=(1))");

            entity.HasIndex(e => new { e.CodeId, e.StudentId }, "UQ_Enrollments_CodePerStudent")
                .IsUnique()
                .HasFilter("([CodeID] IS NOT NULL)");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CodeId).HasColumnName("CodeID");
            entity.Property(e => e.CourseId).HasColumnName("CourseID");
            entity.Property(e => e.EnrolledAt)
                .HasDefaultValueSql("(getdate())", "DF_Enrollments_EnrolledAt")
                .HasColumnType("datetime");
            entity.Property(e => e.ExpiresAt).HasColumnType("datetime");
            entity.Property(e => e.PaidAmount).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.StudentId).HasColumnName("StudentID");

            entity.HasOne(d => d.ActivatedByNavigation).WithMany(p => p.Enrollments)
                .HasForeignKey(d => d.ActivatedBy)
                .HasConstraintName("FK_Enrollments_Staff");

            entity.HasOne(d => d.Code).WithMany(p => p.Enrollments)
                .HasForeignKey(d => d.CodeId)
                .HasConstraintName("FK_Enrollments_PrepaidCodes");

            entity.HasOne(d => d.Course).WithMany(p => p.Enrollments)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Enrollments_Courses");

            entity.HasOne(d => d.PaymentMethodNavigation).WithMany(p => p.Enrollments)
                .HasForeignKey(d => d.PaymentMethod)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Enrollments_PaymentMethods");

            entity.HasOne(d => d.Student).WithMany(p => p.Enrollments)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Enrollments_Students");
        });

        modelBuilder.Entity<Exam>(entity =>
        {
            entity.HasIndex(e => e.CourseId, "IX_Exams_CourseID");

            entity.HasIndex(e => e.LessonId, "IX_Exams_LessonID");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CourseId).HasColumnName("CourseID");
            entity.Property(e => e.ExpireDate).HasColumnType("datetime");
            entity.Property(e => e.LessonId).HasColumnName("LessonID");
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.PassingScore).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.StartDate).HasColumnType("datetime");

            entity.HasOne(d => d.Course).WithMany(p => p.Exams)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Exams_Courses");

            entity.HasOne(d => d.ExamTypeNavigation).WithMany(p => p.Exams)
                .HasForeignKey(d => d.ExamType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Exams_ExamTypes");

            entity.HasOne(d => d.Lesson).WithMany(p => p.Exams)
                .HasForeignKey(d => d.LessonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Exams_Lessons");
        });

        modelBuilder.Entity<ExamType>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TypeName).HasMaxLength(50);
        });

        modelBuilder.Entity<Governate>(entity =>
        {
            entity.ToTable("Governate");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.GovernateName).HasMaxLength(50);
        });

        modelBuilder.Entity<Grade>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.GradeName).HasMaxLength(50);
        });

        modelBuilder.Entity<Lesson>(entity =>
        {
            entity.HasIndex(e => e.CourseId, "IX_Lessons_CourseID");

            entity.HasIndex(e => new { e.CourseId, e.OrderIndex }, "UQ_Lessons_CourseOrder").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CourseId).HasColumnName("CourseID");
            entity.Property(e => e.LessonName).HasMaxLength(100);
            entity.Property(e => e.RequiredExamId).HasColumnName("RequiredExamID");

            entity.HasOne(d => d.Course).WithMany(p => p.Lessons)
                .HasForeignKey(d => d.CourseId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Lessons_Courses");
        });

        modelBuilder.Entity<LessonView>(entity =>
        {
            entity.HasIndex(e => new { e.LessonId, e.StudentId }, "IX_LessonViews_StudentID_LessonID");

            entity.HasIndex(e => new { e.LessonId, e.StudentId }, "LessonViews_UniqueLessonStudent").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.LastViewedAt).HasColumnType("datetime");
            entity.Property(e => e.LessonId).HasColumnName("LessonID");
            entity.Property(e => e.StudentId).HasColumnName("StudentID");

            entity.HasOne(d => d.Lesson).WithMany(p => p.LessonViews)
                .HasForeignKey(d => d.LessonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_LessonViews_Lessons");

            entity.HasOne(d => d.Student).WithMany(p => p.LessonViews)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_LessonViews_Students");
        });

        modelBuilder.Entity<PaymentMethod>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.MethodName).HasMaxLength(100);
        });

        modelBuilder.Entity<Person>(entity =>
        {
            entity.HasIndex(e => new { e.Email, e.PasswordHash }, "IX_People_Email_Password");

            entity.HasIndex(e => e.Id, "IX_People_ID");

            entity.HasIndex(e => e.Email, "People_UniqueEmail").IsUnique();

            entity.HasIndex(e => e.NationalNumber, "People_UniqueNationalNumber").IsUnique();

            entity.HasIndex(e => e.PhoneNumber, "People_UniquePhoneNumber").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Address).HasMaxLength(100);
            entity.Property(e => e.BirthDate).HasColumnType("datetime");
            entity.Property(e => e.Email).HasMaxLength(50);
            entity.Property(e => e.FirstName).HasMaxLength(50);
            entity.Property(e => e.GovernateId).HasColumnName("GovernateID");
            entity.Property(e => e.LastName).HasMaxLength(50);
            entity.Property(e => e.NationalNumber).HasMaxLength(22);
            entity.Property(e => e.PasswordHash).HasMaxLength(256);
            entity.Property(e => e.PhoneNumber).HasMaxLength(19);
            entity.Property(e => e.SecondName).HasMaxLength(50);
            entity.Property(e => e.ThirdName).HasMaxLength(50);

            entity.HasOne(d => d.Governate).WithMany(p => p.People)
                .HasForeignKey(d => d.GovernateId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_People_Governate");
        });

        modelBuilder.Entity<PrepaidCode>(entity =>
        {
            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.CodeName).HasMaxLength(50);
            entity.Property(e => e.CodeNumber).HasMaxLength(50);
            entity.Property(e => e.CourseId).HasColumnName("CourseID");

            entity.HasOne(d => d.Course).WithMany(p => p.PrepaidCodes)
                .HasForeignKey(d => d.CourseId)
                .HasConstraintName("FK_PrepaidCodes_Courses");

            entity.HasOne(d => d.TypeNavigation).WithMany(p => p.PrepaidCodes)
                .HasForeignKey(d => d.Type)
                .HasConstraintName("FK_PrepaidCodes_PrepaidCodesTypes");
        });

        modelBuilder.Entity<PrepaidCodesType>(entity =>
        {
            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.TypeName).HasMaxLength(50);
        });

        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasIndex(e => e.ExamId, "IX_Questions_ExamID");

            entity.HasIndex(e => new { e.OrderIndex, e.ExamId }, "Questions_UQIndexExam").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ExamId).HasColumnName("ExamID");
            entity.Property(e => e.ExplanationImageUrl)
                .HasMaxLength(500)
                .HasColumnName("ExplanationImageURL");
            entity.Property(e => e.ExplanationText).HasMaxLength(500);
            entity.Property(e => e.Marks).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.QuestionImageUrl)
                .HasMaxLength(500)
                .HasColumnName("QuestionImageURL");
            entity.Property(e => e.QuestionText).HasMaxLength(500);

            entity.HasOne(d => d.Exam).WithMany(p => p.Questions)
                .HasForeignKey(d => d.ExamId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Questions_Exams");

            entity.HasOne(d => d.QuestionTypeNavigation).WithMany(p => p.Questions)
                .HasForeignKey(d => d.QuestionType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Questions_QuestionTypes");
        });

        modelBuilder.Entity<QuestionOption>(entity =>
        {
            entity.HasIndex(e => e.QuestionId, "IX_QuestionOptions_QuestionID");

            entity.HasIndex(e => e.QuestionId, "UQ_QuestionOptions_OneCorrect")
                .IsUnique()
                .HasFilter("([IsCorrect]=(1))");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ExamId).HasColumnName("ExamID");
            entity.Property(e => e.ImageUrl)
                .HasMaxLength(500)
                .HasColumnName("ImageURL");
            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");
            entity.Property(e => e.Text).HasMaxLength(100);

            entity.HasOne(d => d.Exam).WithMany(p => p.QuestionOptions)
                .HasForeignKey(d => d.ExamId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_QuestionOptions_Exams");

            entity.HasOne(d => d.Question).WithMany(p => p.QuestionOptions)
                .HasForeignKey(d => d.QuestionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_QuestionOptions_Questions");
        });

        modelBuilder.Entity<QuestionType>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.TypeName).HasMaxLength(100);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(e => e.ExpirationDateTime, "IX_RefreshTokens_ExpirationDateTime");

            entity.HasIndex(e => e.PersonId, "IX_RefreshTokens_PersonID");

            entity.HasIndex(e => e.RefreshToken1, "UQ_RefreshTokens_Token").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ExpirationDateTime).HasColumnType("datetime");
            entity.Property(e => e.PersonId).HasColumnName("PersonID");
            entity.Property(e => e.RefreshToken1)
                .HasMaxLength(256)
                .HasColumnName("RefreshToken");

            entity.HasOne(d => d.Person).WithMany(p => p.RefreshTokens)
                .HasForeignKey(d => d.PersonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RefreshTokens_People");
        });

        modelBuilder.Entity<Staff>(entity =>
        {
            entity.HasIndex(e => e.PersonId, "UQ_Staff_PersonID").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.PersonId).HasColumnName("PersonID");

            entity.HasOne(d => d.Person).WithOne(p => p.Staff)
                .HasForeignKey<Staff>(d => d.PersonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Staff_People");

            entity.HasOne(d => d.StaffTypeNavigation).WithMany(p => p.Staff)
                .HasForeignKey(d => d.StaffType)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Staff_StaffTypes");
        });

        modelBuilder.Entity<StaffType>(entity =>
        {
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasMaxLength(50);
        });

        modelBuilder.Entity<Student>(entity =>
        {
            entity.HasIndex(e => e.PersonId, "IX_Students_PersonID");

            entity.HasIndex(e => e.StudentCode, "IX_Students_StudentCode");

            entity.HasIndex(e => e.StudentCode, "UQ_Students_StudentCode").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime");
            entity.Property(e => e.ParentPhoneNumber).HasMaxLength(13);
            entity.Property(e => e.PersonId).HasColumnName("PersonID");
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.Property(e => e.StudentCode).HasMaxLength(25);
            entity.Property(e => e.StudentType).HasMaxLength(50);
            entity.Property(e => e.WalletBalance).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.AcademicTrackNavigation).WithMany(p => p.Students)
                .HasForeignKey(d => d.AcademicTrack)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Students_AcademicTracks");

            entity.HasOne(d => d.CenterNavigation).WithMany(p => p.Students)
                .HasForeignKey(d => d.Center)
                .HasConstraintName("FK_Students_Centers");

            entity.HasOne(d => d.GradeNavigation).WithMany(p => p.Students)
                .HasForeignKey(d => d.Grade)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Students_Grades");

            entity.HasOne(d => d.Person).WithMany(p => p.Students)
                .HasForeignKey(d => d.PersonId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Students_People");
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.HasIndex(e => e.AttemptId, "IX_StudentAnswers_AttemptID");

            entity.HasIndex(e => new { e.AttemptId, e.QuestionId }, "IX_StudentAnswers_AttemptQuestion").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AttemptId).HasColumnName("AttemptID");
            entity.Property(e => e.AwardedMarks).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.EssayImageUrl)
                .HasMaxLength(500)
                .HasColumnName("EssayImageURL");
            entity.Property(e => e.EssayText).HasMaxLength(500);
            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");
            entity.Property(e => e.StaffFeedback).HasMaxLength(500);

            entity.HasOne(d => d.Attempt).WithMany(p => p.StudentAnswers)
                .HasForeignKey(d => d.AttemptId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudentAnswers_StudentAttempts");

            entity.HasOne(d => d.Question).WithMany(p => p.StudentAnswers)
                .HasForeignKey(d => d.QuestionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudentAnswers_Questions");

            entity.HasOne(d => d.SelectedOptionNavigation).WithMany(p => p.StudentAnswers)
                .HasForeignKey(d => d.SelectedOption)
                .HasConstraintName("FK_StudentAnswers_QuestionOptions");
        });

        modelBuilder.Entity<StudentAttempt>(entity =>
        {
            entity.HasIndex(e => e.ExamId, "IX_StudentAttempts_ExamID");

            entity.HasIndex(e => new { e.StudentId, e.ExamId }, "IX_StudentAttempts_StudentExamID");

            entity.HasIndex(e => e.StudentId, "IX_StudentAttempts_StudentID");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ExamId).HasColumnName("ExamID");
            entity.Property(e => e.StartedAt).HasColumnType("datetime");
            entity.Property(e => e.StudentId).HasColumnName("StudentID");
            entity.Property(e => e.SubmittedAt).HasColumnType("datetime");
            entity.Property(e => e.TotalScore).HasColumnType("decimal(5, 2)");

            entity.HasOne(d => d.Exam).WithMany(p => p.StudentAttempts)
                .HasForeignKey(d => d.ExamId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudentAttempts_Exams");

            entity.HasOne(d => d.GradedByStaffNavigation).WithMany(p => p.StudentAttempts)
                .HasForeignKey(d => d.GradedByStaff)
                .HasConstraintName("FK_StudentAttempts_Staff");

            entity.HasOne(d => d.StatusNavigation).WithMany(p => p.StudentAttempts)
                .HasForeignKey(d => d.Status)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudentAttempts_AttemptStatusTypes");

            entity.HasOne(d => d.Student).WithMany(p => p.StudentAttempts)
                .HasForeignKey(d => d.StudentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_StudentAttempts_Students");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
