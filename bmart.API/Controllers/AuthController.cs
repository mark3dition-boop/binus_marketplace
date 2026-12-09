using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using bmart.API.Data;
using bmart.API.DTOs;
using bmart.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace bmart.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly PasswordHasher<User> _passwordHasher = new();

    private static readonly ConcurrentDictionary<string, (int Count, DateTime? LockoutEnd)> _loginAttempts = new();

    public AuthController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto req)
    {
        var username = req.Username.Trim();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(req.FirstName) ||
            string.IsNullOrWhiteSpace(req.LastName) || string.IsNullOrWhiteSpace(req.Password) ||
            string.IsNullOrWhiteSpace(req.Gender) || string.IsNullOrWhiteSpace(req.PhoneNumber) ||
            string.IsNullOrWhiteSpace(req.Address))
        {
            return BadRequest(new { message = "Semua kolom wajib diisi." });
        }

        if (req.Password != req.ConfirmPassword)
            return BadRequest(new { message = "Konfirmasi kata sandi tidak cocok." });

        if (!Regex.IsMatch(req.PhoneNumber.Trim(), @"^\d+$"))
            return BadRequest(new { message = "Nomor telepon hanya boleh berisi angka." });

        var today = DateTime.UtcNow.Date;
        if (req.BOD.Date > today)
            return BadRequest(new { message = "Tanggal lahir tidak boleh di masa depan." });

        var age = today.Year - req.BOD.Year;
        if (req.BOD.Date > today.AddYears(-age)) age--;
        if (age < 13)
            return BadRequest(new { message = "Usia minimal pendaftaran adalah 13 tahun." });

        var exists = await _db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower());
        if (exists)
            return Conflict(new { message = "Username sudah digunakan, silakan pilih username lain." });

        var user = new User
        {
            Username = username,
            FirstName = req.FirstName.Trim(),
            LastName = req.LastName.Trim(),
            BOD = req.BOD.Date,
            Gender = req.Gender.Trim(),
            PhoneNumber = req.PhoneNumber.Trim(),
            Address = req.Address.Trim(),
            LastActive = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, req.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Registrasi berhasil!" });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto req)
    {
        var username = req.Username.Trim();
        var key = username.ToLower();

        if (_loginAttempts.TryGetValue(key, out var attempt))
        {
            if (attempt.LockoutEnd.HasValue && attempt.LockoutEnd > DateTime.UtcNow)
            {
                return StatusCode(429, new { message = "Terlalu banyak percobaan gagal. Coba lagi dalam 5 menit." });
            }
            if (attempt.LockoutEnd.HasValue && attempt.LockoutEnd <= DateTime.UtcNow)
            {
                _loginAttempts.TryRemove(key, out _);
            }
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == key);
        bool isValid = false;

        if (user != null)
        {
            if (user.PasswordHash == req.Password)
            {
                isValid = true;
            }
            else
            {
                var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
                isValid = verifyResult == PasswordVerificationResult.Success;
            }
        }

        if (!isValid || user == null)
        {
            var current = _loginAttempts.GetOrAdd(key, (0, null));
            int newCount = current.Count + 1;
            DateTime? lockout = newCount >= 5 ? DateTime.UtcNow.AddMinutes(5) : null;
            _loginAttempts[key] = (newCount, lockout);

            if (newCount >= 5)
                return StatusCode(429, new { message = "Terlalu banyak percobaan gagal. Akun dikunci sementara selama 5 menit." });

            return Unauthorized(new { message = "Username atau password salah" });
        }

        _loginAttempts.TryRemove(key, out _);
        user.LastActive = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var token = GenerateJwtToken(user);

        return Ok(new
        {
            token,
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

    private string GenerateJwtToken(User user)
    {
        var jwtSection = _config.GetSection("Jwt");
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection["Key"]!));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.Username)
        };

        var token = new JwtSecurityToken(
            issuer: jwtSection["Issuer"],
            audience: jwtSection["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}