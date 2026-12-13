using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Staff
{
    public int Id { get; set; }

    public int StaffType { get; set; }

    public int PersonId { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    public virtual Person Person { get; set; } = null!;

    public virtual StaffType StaffTypeNavigation { get; set; } = null!;

    public virtual ICollection<StudentAttempt> StudentAttempts { get; set; } = new List<StudentAttempt>();
}
