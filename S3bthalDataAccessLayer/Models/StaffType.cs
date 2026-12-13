using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class StaffType
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public virtual ICollection<Staff> Staff { get; set; } = new List<Staff>();
}
