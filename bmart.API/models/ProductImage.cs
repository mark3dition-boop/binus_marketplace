using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace bmart.API.Models;

public class ProductImage
{
    [Key]
    public int ImageId { get; set; }
    public int ProductId { get; set; }
    [Required]
    public string ImageData { get; set; } = string.Empty;
    public int SortOrder { get; set; } = 1;

    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }
}