using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Grade
{
    public int Id { get; set; }

    public string GradeName { get; set; } = null!;

    public virtual ICollection<Course> Courses { get; set; } = new List<Course>();

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
