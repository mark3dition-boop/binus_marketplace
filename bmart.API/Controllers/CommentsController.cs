using System.Security.Claims;
using bmart.API.Data;
using bmart.API.DTOs;
using bmart.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace bmart.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class CommentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public CommentsController(AppDbContext db)
    {
        _db = db;
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateComment([FromBody] CreateCommentDto req)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(req.Content))
            return BadRequest(new { message = "Komentar tidak boleh kosong." });

        var content = req.Content.Trim();
        if (content.Length > 500)
            return BadRequest(new { message = "Komentar maksimal 500 karakter." });

        var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == req.ProductId);
        if (product == null)
            return NotFound(new { message = "Produk tidak ditemukan." });

        var sender = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId.Value);
        if (sender == null) return Unauthorized();

        var comment = new Comment
        {
            ProductId = product.ProductId,
            UserId = sender.UserId,
            Content = content,
            CreatedAt = DateTime.UtcNow
        };

        _db.Comments.Add(comment);

        // Buat notifikasi otomatis untuk penjual jika komentator bukan penjual itu sendiri
        if (product.SellerId != sender.UserId)
        {
            var firstLine = content
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? content;

            var match = System.Text.RegularExpressions.Regex.Match(firstLine, @"^.+?[.!?](?=\s|$)");
            var preview = match.Success ? match.Value.Trim() : firstLine.Trim();

            if (preview.Length > 255)
            {
                preview = preview[..252] + "...";
            }

            var notification = new Notification
            {
                UserId = product.SellerId,
                ActorId = sender.UserId,
                ProductId = product.ProductId,
                // Message = $"{sender.FirstName} commented on your listing \"{product.ItemName}\"",
                Message = preview,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };
            _db.Notifications.Add(notification);
        }

        sender.LastActive = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Komentar berhasil dikirim!",
            comment = new
            {
                comment.CommentId,
                comment.Content,
                comment.CreatedAt,
                User = new
                {
                    sender.UserId,
                    sender.Username,
                    sender.ProfileImage
                }
            }
        });
    }
}