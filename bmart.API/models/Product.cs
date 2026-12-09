using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace bmart.API.Models;

public class Product
{
    [Key]
    public int ProductId { get; set; }
    public int SellerId { get; set; }
    [Required, MaxLength(150)]
    public string ItemName { get; set; } = string.Empty;
    public long Price { get; set; }
    [Required, MaxLength(2000)]
    public string Description { get; set; } = string.Empty;
    public bool IsSold { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(SellerId))]
    public User? Seller { get; set; }
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}