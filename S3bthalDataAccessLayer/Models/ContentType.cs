using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class ContentType
{
    public int Id { get; set; }

    public string TypeName { get; set; } = null!;

    public virtual ICollection<Content> Contents { get; set; } = new List<Content>();
}
