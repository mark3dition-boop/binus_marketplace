using System.ComponentModel.DataAnnotations;

namespace bmart.API.DTOs;

public class CreateCommentDto
{
    [Required]
    public int ProductId { get; set; }

    [Required, MaxLength(500)]
    public string Content { get; set; } = string.Empty;
}