using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class QuestionType
{
    public int Id { get; set; }

    public string TypeName { get; set; } = null!;

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();
}
