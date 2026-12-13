using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class ExamType
{
    public int Id { get; set; }

    public string TypeName { get; set; } = null!;

    public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();
}
