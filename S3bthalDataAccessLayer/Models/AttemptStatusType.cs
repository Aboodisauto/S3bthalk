using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class AttemptStatusType
{
    public int Id { get; set; }

    public string StatusName { get; set; } = null!;

    public virtual ICollection<StudentAttempt> StudentAttempts { get; set; } = new List<StudentAttempt>();
}
