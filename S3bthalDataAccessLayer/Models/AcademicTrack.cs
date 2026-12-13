using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class AcademicTrack
{
    public int Id { get; set; }

    public string TrackName { get; set; } = null!;

    public virtual ICollection<Course> Courses { get; set; } = new List<Course>();

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
