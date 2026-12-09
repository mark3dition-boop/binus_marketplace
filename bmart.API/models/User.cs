using System.ComponentModel.DataAnnotations;

namespace bmart.API.Models;

public class User
{
    [Key]
    public int UserId { get; set; }
    [Required, MaxLength(50)]
    public string Username { get; set; } = string.Empty;
    [Required, MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;
    [Required, MaxLength(100)]
    public string LastName { get; set; } = string.Empty;
    [Required]
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime BOD { get; set; }
    [Required, MaxLength(20)]
    public string Gender { get; set; } = string.Empty;
    [Required, MaxLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;
    [Required, MaxLength(500)]
    public string Address { get; set; } = string.Empty;
    public string? ProfileImage { get; set; }
    public DateTime LastActive { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}