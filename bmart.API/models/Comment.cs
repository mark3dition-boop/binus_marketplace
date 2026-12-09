using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace bmart.API.Models;

public class Comment
{
    [Key]
    public int CommentId { get; set; }
    public int ProductId { get; set; }
    public int UserId { get; set; }
    [Required, MaxLength(500)]
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }
    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }
}