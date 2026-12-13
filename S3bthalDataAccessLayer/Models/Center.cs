using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Center
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Address { get; set; } = null!;

    public string PhoneNumber { get; set; } = null!;

    public int Governate { get; set; }

    public virtual Governate GovernateNavigation { get; set; } = null!;

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
