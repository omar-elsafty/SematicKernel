using Microsoft.SemanticKernel;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.Models;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Plugins;

public class ProductPlugin
{
    private readonly EcommerceDbContext _context;

    public ProductPlugin(EcommerceDbContext context)
    {
        _context = context;
    }

    [KernelFunction("GetAllProducts")]
    public async Task<string> GetAllProducts()
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                Stock = p.Stock,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(products);
    }

    [KernelFunction("GetProductById")]
    public async Task<string> GetProductById(int productId)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Where(p => p.Id == productId)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                Stock = p.Stock,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name
            })
            .FirstOrDefaultAsync();

        if (product == null)
            return "Product not found";

        return System.Text.Json.JsonSerializer.Serialize(product);
    }

    [KernelFunction("GetProductsByCategory")]
    public async Task<string> GetProductsByCategory(int categoryId)
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .Where(p => p.CategoryId == categoryId)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                Stock = p.Stock,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(products);
    }

    [KernelFunction("GetProductsByPriceRange")]
    public async Task<string> GetProductsByPriceRange(decimal minPrice, decimal maxPrice)
    {
        var products = await _context.Products
            .Include(p => p.Category)
            .Where(p => p.Price >= minPrice && p.Price <= maxPrice)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                Stock = p.Stock,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(products);
    }

    [KernelFunction("CreateProduct")]
    public async Task<string> CreateProduct(string name, string description, decimal price, int stock, int categoryId)
    {
        try
        {
            // Verify category exists
            var categoryExists = await _context.Categories.AnyAsync(c => c.Id == categoryId);
            if (!categoryExists)
                return "Category not found";

            var product = new Product
            {
                Name = name,
                Description = description,
                Price = price,
                Stock = stock,
                CategoryId = categoryId
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return $"Product '{name}' created successfully with ID {product.Id}";
        }
        catch (Exception ex)
        {
            return $"Error creating product: {ex.Message}";
        }
    }

    [KernelFunction("UpdateProduct")]
    public async Task<string> UpdateProduct(int productId, string name, string description, decimal price, int stock, int categoryId)
    {
        try
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
                return "Product not found";

            // Verify category exists
            var categoryExists = await _context.Categories.AnyAsync(c => c.Id == categoryId);
            if (!categoryExists)
                return "Category not found";

            product.Name = name;
            product.Description = description;
            product.Price = price;
            product.Stock = stock;
            product.CategoryId = categoryId;

            await _context.SaveChangesAsync();

            return $"Product with ID {productId} updated successfully";
        }
        catch (Exception ex)
        {
            return $"Error updating product: {ex.Message}";
        }
    }

    [KernelFunction("UpdateProductPrice")]
    public async Task<string> UpdateProductPrice(int productId, decimal newPrice)
    {
        try
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
                return "Product not found";

            product.Price = newPrice;
            await _context.SaveChangesAsync();

            return $"Product '{product.Name}' price updated to ${newPrice:F2}";
        }
        catch (Exception ex)
        {
            return $"Error updating product price: {ex.Message}";
        }
    }

    [KernelFunction("DeleteProduct")]
    public async Task<string> DeleteProduct(int productId)
    {
        try
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
                return "Product not found";

            // Check if product has order items
            var hasOrderItems = await _context.OrderItems.AnyAsync(oi => oi.ProductId == productId);
            if (hasOrderItems)
                return "Cannot delete product that has been ordered. Please remove order items first.";

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return $"Product with ID {productId} deleted successfully";
        }
        catch (Exception ex)
        {
            return $"Error deleting product: {ex.Message}";
        }
    }
}
