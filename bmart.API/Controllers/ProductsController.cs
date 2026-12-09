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
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProductsController(AppDbContext db)
    {
        _db = db;
    }

    private int? GetCurrentUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    [HttpGet]
    public async Task<IActionResult> GetMarketplaceProducts(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 30) pageSize = 12;

        var query = _db.Products
            .Include(p => p.Images)
            .Include(p => p.Seller)
            .Where(p => !p.IsSold)
            .OrderByDescending(p => p.CreatedAt)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLower();
            query = query.Where(p => p.ItemName.ToLower().Contains(keyword));
        }
        else
        {
            query = query.Take(30);
        }

        var itemsList = await query.ToListAsync();
        var totalItems = itemsList.Count;
        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        var pagedItems = itemsList
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                p.ProductId,
                p.ItemName,
                p.Price,
                p.IsSold,
                p.CreatedAt,
                p.SellerId,
                SellerUsername = p.Seller?.Username ?? "Unknown",
                Thumbnail = p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageData).FirstOrDefault()
            });

        return Ok(new
        {
            page,
            pageSize,
            totalItems,
            totalPages,
            items = pagedItems
        });
    }

    [Authorize]
    [HttpGet("my-listings")]
    public async Task<IActionResult> GetMyListings()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var myItems = await _db.Products
            .Include(p => p.Images)
            .Where(p => p.SellerId == userId.Value)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.ProductId,
                p.ItemName,
                p.Price,
                p.IsSold,
                p.CreatedAt,
                Thumbnail = p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageData).FirstOrDefault()
            })
            .ToListAsync();

        return Ok(myItems);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProductDetail(int id)
    {
        var product = await _db.Products
            .Include(p => p.Seller)
            .Include(p => p.Images)
            .Include(p => p.Comments)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(p => p.ProductId == id);

        if (product == null)
            return NotFound(new { message = "Produk tidak ditemukan." });

        return Ok(new
        {
            product.ProductId,
            product.ItemName,
            product.Price,
            product.Description,
            product.IsSold,
            product.CreatedAt,
            Seller = new
            {
                product.Seller!.UserId,
                product.Seller.Username,
                product.Seller.FirstName,
                product.Seller.LastName,
                product.Seller.PhoneNumber,
                product.Seller.Address,
                product.Seller.ProfileImage,
                product.Seller.LastActive
            },
            Images = product.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new { i.ImageId, i.ImageData, i.SortOrder }),
            Comments = product.Comments
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new
                {
                    c.CommentId,
                    c.Content,
                    c.CreatedAt,
                    User = new
                    {
                        c.User!.UserId,
                        c.User.Username,
                        c.User.ProfileImage
                    }
                })
        });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateProduct([FromBody] CreateProductDto req)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(req.ItemName) || string.IsNullOrWhiteSpace(req.Description))
            return BadRequest(new { message = "Nama barang dan deskripsi wajib diisi." });

        if (req.Price <= 0)
            return BadRequest(new { message = "Harga barang harus lebih dari 0." });

        if (req.Description.Length > 2000)
            return BadRequest(new { message = "Deskripsi maksimal 2000 karakter." });

        if (req.Images == null || req.Images.Count < 1 || req.Images.Count > 10)
            return BadRequest(new { message = "Unggah minimal 1 foto dan maksimal 10 foto." });

        var product = new Product
        {
            SellerId = userId.Value,
            ItemName = req.ItemName.Trim(),
            Price = req.Price,
            Description = req.Description.Trim(),
            IsSold = false,
            CreatedAt = DateTime.UtcNow
        };

        for (int i = 0; i < req.Images.Count; i++)
        {
            product.Images.Add(new ProductImage
            {
                ImageData = req.Images[i],
                SortOrder = i + 1
            });
        }

        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Barang berhasil ditambahkan!", productId = product.ProductId });
    }

    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateProduct(int id, [FromBody] UpdateProductDto req)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var product = await _db.Products
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.ProductId == id);

        if (product == null)
            return NotFound(new { message = "Produk tidak ditemukan." });

        if (product.SellerId != userId.Value)
            return Forbid();

        if (string.IsNullOrWhiteSpace(req.ItemName) || string.IsNullOrWhiteSpace(req.Description))
            return BadRequest(new { message = "Nama barang dan deskripsi wajib diisi." });

        if (req.Price <= 0)
            return BadRequest(new { message = "Harga barang harus lebih dari 0." });

        if (req.Description.Length > 2000)
            return BadRequest(new { message = "Deskripsi maksimal 2000 karakter." });

        if (req.Images == null || req.Images.Count < 1 || req.Images.Count > 10)
            return BadRequest(new { message = "Produk wajib memiliki 1 hingga 10 foto." });

        product.ItemName = req.ItemName.Trim();
        product.Price = req.Price;
        product.Description = req.Description.Trim();

        _db.ProductImages.RemoveRange(product.Images);
        for (int i = 0; i < req.Images.Count; i++)
        {
            product.Images.Add(new ProductImage
            {
                ProductId = product.ProductId,
                ImageData = req.Images[i],
                SortOrder = i + 1
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Perubahan produk berhasil disimpan!" });
    }

    [Authorize]
    [HttpPatch("{id:int}/sold")]
    public async Task<IActionResult> MarkAsSold(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == id);
        if (product == null)
            return NotFound(new { message = "Produk tidak ditemukan." });

        if (product.SellerId != userId.Value)
            return Forbid();

        product.IsSold = true;
        await _db.SaveChangesAsync();

        return Ok(new { message = "Produk telah ditandai sebagai SOLD." });
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Unauthorized();

        var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == id);
        if (product == null)
            return NotFound(new { message = "Produk tidak ditemukan." });

        if (product.SellerId != userId.Value)
            return Forbid();

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Produk berhasil dihapus." });
    }
}