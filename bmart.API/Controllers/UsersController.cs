using System.Security.Claims;
using System.Text.RegularExpressions;
using bmart.API.Data;
using bmart.API.DTOs;
using bmart.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace bmart.API.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId.Value);
        if (user == null) return NotFound(new { message = "Pengguna tidak ditemukan." });

        return Ok(new
        {
            user.UserId,
            user.Username,
            user.FirstName,
            user.LastName,
            user.BOD,
            user.Gender,
            user.PhoneNumber,
            user.Address,
            user.ProfileImage,
            user.LastActive
        });
    }

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto req)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName) ||
            string.IsNullOrWhiteSpace(req.Gender) || string.IsNullOrWhiteSpace(req.PhoneNumber) ||
            string.IsNullOrWhiteSpace(req.Address))
        {
            return BadRequest(new { message = "Semua kolom profil wajib diisi." });
        }

        if (!Regex.IsMatch(req.PhoneNumber.Trim(), @"^\d+$"))
            return BadRequest(new { message = "Nomor telepon hanya boleh berisi angka." });

        var today = DateTime.UtcNow.Date;
        if (req.BOD.Date > today)
            return BadRequest(new { message = "Tanggal lahir tidak boleh di masa depan." });

        var age = today.Year - req.BOD.Year;
        if (req.BOD.Date > today.AddYears(-age)) age--;
        if (age < 13)
            return BadRequest(new { message = "Usia minimal pengguna adalah 13 tahun." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId.Value);
        if (user == null) return NotFound(new { message = "Pengguna tidak ditemukan." });

        user.FirstName = req.FirstName.Trim();
        user.LastName = req.LastName.Trim();
        user.BOD = req.BOD.Date;
        user.Gender = req.Gender.Trim();
        user.PhoneNumber = req.PhoneNumber.Trim();
        user.Address = req.Address.Trim();
        user.ProfileImage = req.ProfileImage;
        user.LastActive = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Profil berhasil diperbarui!",
            user = new
            {
                user.UserId,
                user.Username,
                user.FirstName,
                user.LastName,
                user.ProfileImage
            }
        });
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto req)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(req.OldPassword) ||
            string.IsNullOrWhiteSpace(req.NewPassword) ||
            string.IsNullOrWhiteSpace(req.ConfirmNewPassword))
        {
            return BadRequest(new { message = "Semua kolom kata sandi wajib diisi." });
        }

        if (req.NewPassword != req.ConfirmNewPassword)
            return BadRequest(new { message = "Konfirmasi kata sandi baru tidak cocok." });

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId.Value);
        if (user == null) return NotFound(new { message = "Pengguna tidak ditemukan." });

        bool isOldValid;
        if (user.PasswordHash == req.OldPassword)
        {
            isOldValid = true;
        }
        else
        {
            var verify = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, req.OldPassword);
            isOldValid = verify == PasswordVerificationResult.Success;
        }

        if (!isOldValid)
            return BadRequest(new { message = "Kata sandi lama tidak sesuai." });

        user.PasswordHash = _passwordHasher.HashPassword(user, req.NewPassword);
        user.LastActive = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(new { message = "Kata sandi berhasil diperbarui!" });
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var notifications = await _db.Notifications
            .Include(n => n.Actor)
            .Include(n => n.Product)
            .Where(n => n.UserId == userId.Value)
            .OrderByDescending(n => n.CreatedAt)
            .Take(20)
            .Select(n => new
            {
                n.NotificationId,
                n.ProductId,
                ProductName = n.Product != null ? n.Product.ItemName : "",

                ProductThumbnail = n.Product != null
                ? n.Product.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageData).FirstOrDefault() : null,

                ActorUsername = n.Actor != null ? n.Actor.FirstName : "User",
                ActorProfileImage = n.Actor != null ? n.Actor.ProfileImage : null,
                n.Message,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync();

        var unreadCount = await _db.Notifications.CountAsync(n => n.UserId == userId.Value && !n.IsRead);

        return Ok(new
        {
            unreadCount,
            items = notifications
        });
    }

    [HttpPatch("notifications/{id:int}/read")]
    public async Task<IActionResult> MarkNotificationRead(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var notif = await _db.Notifications.FirstOrDefaultAsync(n => n.NotificationId == id && n.UserId == userId.Value);
        if (notif == null) return NotFound();

        notif.IsRead = true;
        await _db.SaveChangesAsync();

        return Ok(new { message = "Notifikasi ditandai sudah dibaca." });
    }

    [HttpPatch("notifications/read-all")]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var unread = await _db.Notifications
            .Where(n => n.UserId == userId.Value && !n.IsRead)
            .ToListAsync();

        foreach (var item in unread)
        {
            item.IsRead = true;
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Semua notifikasi ditandai sudah dibaca." });
    }

    [HttpPatch("notifications/{id}/read")]
    public async Task<IActionResult> MarkNotificationAsRead(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == id && n.UserId == userId.Value);

        if (notification == null)
            return NotFound(new { message = "Notifikasi tidak ditemukan." });

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _db.SaveChangesAsync();
        }

        var unreadCount = await _db.Notifications
            .CountAsync(n => n.UserId == userId.Value && !n.IsRead);

        return Ok(new { message = "Notifikasi ditandai sudah dibaca.", unreadCount });
    }
}