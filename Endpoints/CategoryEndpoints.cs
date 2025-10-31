using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/categories")
            .WithTags("Categories")
            .WithOpenApi();

        group.MapGet("/", async (EcommerceDbContext context) =>
        {
            var categories = await context.Categories
                .Select(c => new CategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description
                })
                .ToListAsync();

            return Results.Ok(categories);
        })
        .WithName("GetAllCategories")
        .WithSummary("Get all categories")
        .WithDescription("Retrieves a list of all categories in the system");

        group.MapGet("/{id:int}", async (int id, EcommerceDbContext context) =>
        {
            var category = await context.Categories
                .Where(c => c.Id == id)
                .Select(c => new CategoryDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description
                })
                .FirstOrDefaultAsync();

            if (category == null)
                return Results.NotFound();

            return Results.Ok(category);
        })
        .WithName("GetCategoryById")
        .WithSummary("Get category by ID")
        .WithDescription("Retrieves a specific category by its ID");

        group.MapPost("/", async ([FromBody] CreateCategoryDto dto, EcommerceDbContext context) =>
        {
            var category = new Models.Category
            {
                Name = dto.Name,
                Description = dto.Description
            };

            context.Categories.Add(category);
            await context.SaveChangesAsync();

            var result = new CategoryDto
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description
            };

            return Results.Created($"/api/categories/{category.Id}", result);
        })
        .WithName("CreateCategory")
        .WithSummary("Create a new category")
        .WithDescription("Creates a new category in the system");

        group.MapPut("/{id:int}", async (int id, [FromBody] CreateCategoryDto dto, EcommerceDbContext context) =>
        {
            var category = await context.Categories.FindAsync(id);
            if (category == null)
                return Results.NotFound();

            category.Name = dto.Name;
            category.Description = dto.Description;

            await context.SaveChangesAsync();

            var result = new CategoryDto
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description
            };

            return Results.Ok(result);
        })
        .WithName("UpdateCategory")
        .WithSummary("Update a category")
        .WithDescription("Updates an existing category");

        group.MapDelete("/{id:int}", async (int id, EcommerceDbContext context) =>
        {
            var category = await context.Categories.FindAsync(id);
            if (category == null)
                return Results.NotFound();

            // Check if category has products
            var hasProducts = await context.Products.AnyAsync(p => p.CategoryId == id);
            if (hasProducts)
                return Results.BadRequest("Cannot delete category that has products");

            context.Categories.Remove(category);
            await context.SaveChangesAsync();

            return Results.NoContent();
        })
        .WithName("DeleteCategory")
        .WithSummary("Delete a category")
        .WithDescription("Deletes a category if it has no associated products");
    }
}
