using System;
using System.Collections.Generic;

namespace S3bthalkDataAccess.Models;

public partial class Person
{
    public int Id { get; set; }

    public string FirstName { get; set; } = null!;

    public string? SecondName { get; set; }

    public string? ThirdName { get; set; }

    public string LastName { get; set; } = null!;

    public string? Address { get; set; }

    public string PhoneNumber { get; set; } = null!;

    public string? Email { get; set; }

    public string PasswordHash { get; set; } = null!;

    public DateTime? BirthDate { get; set; }

    public string? Image { get; set; }

    public string NationalNumber { get; set; } = null!;

    public int GovernateId { get; set; }

    public virtual Governate Governate { get; set; } = null!;

    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public virtual Staff? Staff { get; set; }

    public virtual ICollection<Student> Students { get; set; } = new List<Student>();
}
