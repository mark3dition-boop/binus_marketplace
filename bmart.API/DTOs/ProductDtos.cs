using System.ComponentModel.DataAnnotations;

namespace bmart.API.DTOs;

public class CreateProductDto
{
    [Required, MaxLength(150)]
    public string ItemName { get; set; } = string.Empty;
    [Required]
    public long Price { get; set; }
    [Required, MaxLength(2000)]
    public string Description { get; set; } = string.Empty;
    [Required]
    public List<string> Images { get; set; } = new();
}

public class UpdateProductDto
{
    [Required, MaxLength(150)]
    public string ItemName { get; set; } = string.Empty;
    [Required]
    public long Price { get; set; }
    [Required, MaxLength(2000)]
    public string Description { get; set; } = string.Empty;
    [Required]
    public List<string> Images { get; set; } = new();
}