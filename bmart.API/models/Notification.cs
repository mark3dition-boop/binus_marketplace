using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace bmart.API.Models;

public class Notification
{
    [Key]
    public int NotificationId { get; set; }
    public int UserId { get; set; }
    public int ActorId { get; set; }
    public int ProductId { get; set; }
    [Required, MaxLength(255)]
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(UserId))]
    public User? Recipient { get; set; }
    [ForeignKey(nameof(ActorId))]
    public User? Actor { get; set; }
    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }
}