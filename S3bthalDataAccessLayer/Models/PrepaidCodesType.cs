using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class PrepaidCodesType
{
    public int Id { get; set; }

    public string TypeName { get; set; } = null!;

    public virtual ICollection<PrepaidCode> PrepaidCodes { get; set; } = new List<PrepaidCode>();
}
