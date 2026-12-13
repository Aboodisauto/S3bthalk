using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Governate
{
    public int Id { get; set; }

    public string GovernateName { get; set; } = null!;

    public virtual ICollection<Center> Centers { get; set; } = new List<Center>();

    public virtual ICollection<Person> People { get; set; } = new List<Person>();
}
