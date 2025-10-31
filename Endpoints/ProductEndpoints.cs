using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Endpoints;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/products")
            .WithTags("Products")
            .WithOpenApi();

        group.MapGet("/", async (EcommerceDbContext context) =>
        {
            var products = await context.Products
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

            return Results.Ok(products);
        })
        .WithName("GetAllProducts")
        .WithSummary("Get all products")
        .WithDescription("Retrieves a list of all products with their category information");

        group.MapGet("/{id:int}", async (int id, EcommerceDbContext context) =>
        {
            var product = await context.Products
                .Include(p => p.Category)
                .Where(p => p.Id == id)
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
                return Results.NotFound();

            return Results.Ok(product);
        })
        .WithName("GetProductById")
        .WithSummary("Get product by ID")
        .WithDescription("Retrieves a specific product by its ID");

        group.MapGet("/category/{categoryId:int}", async (int categoryId, EcommerceDbContext context) =>
        {
            var products = await context.Products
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

            return Results.Ok(products);
        })
        .WithName("GetProductsByCategory")
        .WithSummary("Get products by category")
        .WithDescription("Retrieves all products in a specific category");

        group.MapGet("/price-range", async (decimal minPrice, decimal maxPrice, EcommerceDbContext context) =>
        {
            var products = await context.Products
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

            return Results.Ok(products);
        })
        .WithName("GetProductsByPriceRange")
        .WithSummary("Get products by price range")
        .WithDescription("Retrieves products within a specific price range");

        group.MapPost("/", async ([FromBody] CreateProductDto dto, EcommerceDbContext context) =>
        {
            // Verify category exists
            var categoryExists = await context.Categories.AnyAsync(c => c.Id == dto.CategoryId);
            if (!categoryExists)
                return Results.BadRequest("Category not found");

            var product = new Models.Product
            {
                Name = dto.Name,
                Description = dto.Description,
                Price = dto.Price,
                Stock = dto.Stock,
                CategoryId = dto.CategoryId
            };

            context.Products.Add(product);
            await context.SaveChangesAsync();

            var category = await context.Categories.FindAsync(dto.CategoryId);
            var result = new ProductDto
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                Stock = product.Stock,
                CategoryId = product.CategoryId,
                CategoryName = category!.Name
            };

            return Results.Created($"/api/products/{product.Id}", result);
        })
        .WithName("CreateProduct")
        .WithSummary("Create a new product")
        .WithDescription("Creates a new product in the system");

        group.MapPut("/{id:int}", async (int id, [FromBody] CreateProductDto dto, EcommerceDbContext context) =>
        {
            var product = await context.Products.FindAsync(id);
            if (product == null)
                return Results.NotFound();

            // Verify category exists
            var categoryExists = await context.Categories.AnyAsync(c => c.Id == dto.CategoryId);
            if (!categoryExists)
                return Results.BadRequest("Category not found");

            product.Name = dto.Name;
            product.Description = dto.Description;
            product.Price = dto.Price;
            product.Stock = dto.Stock;
            product.CategoryId = dto.CategoryId;

            await context.SaveChangesAsync();

            var category = await context.Categories.FindAsync(dto.CategoryId);
            var result = new ProductDto
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                Stock = product.Stock,
                CategoryId = product.CategoryId,
                CategoryName = category!.Name
            };

            return Results.Ok(result);
        })
        .WithName("UpdateProduct")
        .WithSummary("Update a product")
        .WithDescription("Updates an existing product");

        group.MapDelete("/{id:int}", async (int id, EcommerceDbContext context) =>
        {
            var product = await context.Products.FindAsync(id);
            if (product == null)
                return Results.NotFound();

            // Check if product has order items
            var hasOrderItems = await context.OrderItems.AnyAsync(oi => oi.ProductId == id);
            if (hasOrderItems)
                return Results.BadRequest("Cannot delete product that has been ordered");

            context.Products.Remove(product);
            await context.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("DeleteProduct")
        .WithSummary("Delete a product")
        .WithDescription("Deletes a product if it has no associated order items");
    }
}
