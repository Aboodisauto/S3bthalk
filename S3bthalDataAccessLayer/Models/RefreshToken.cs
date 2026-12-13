using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class RefreshToken
{
    public int Id { get; set; }

    public int PersonId { get; set; }

    public string RefreshToken1 { get; set; } = null!;

    public DateTime ExpirationDateTime { get; set; }

    public virtual Person Person { get; set; } = null!;
}
