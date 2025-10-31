using Microsoft.SemanticKernel;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.Models;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Plugins;

public class CategoryPlugin
{
    private readonly EcommerceDbContext _context;

    public CategoryPlugin(EcommerceDbContext context)
    {
        _context = context;
    }

    [KernelFunction("GetAllCategories")]
    public async Task<string> GetAllCategories()
    {
        var categories = await _context.Categories
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(categories);
    }

    [KernelFunction("GetCategoryById")]
    public async Task<string> GetCategoryById(int categoryId)
    {
        var category = await _context.Categories
            .Where(c => c.Id == categoryId)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description
            })
            .FirstOrDefaultAsync();

        if (category == null)
            return "Category not found";

        return System.Text.Json.JsonSerializer.Serialize(category);
    }

    [KernelFunction("CreateCategory")]
    public async Task<string> CreateCategory(string name, string description)
    {
        try
        {
            var category = new Category
            {
                Name = name,
                Description = description
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            return $"Category '{name}' created successfully with ID {category.Id}";
        }
        catch (Exception ex)
        {
            return $"Error creating category: {ex.Message}";
        }
    }

    [KernelFunction("UpdateCategory")]
    public async Task<string> UpdateCategory(int categoryId, string name, string description)
    {
        try
        {
            var category = await _context.Categories.FindAsync(categoryId);
            if (category == null)
                return "Category not found";

            category.Name = name;
            category.Description = description;
            await _context.SaveChangesAsync();

            return $"Category with ID {categoryId} updated successfully";
        }
        catch (Exception ex)
        {
            return $"Error updating category: {ex.Message}";
        }
    }

    [KernelFunction("DeleteCategory")]
    public async Task<string> DeleteCategory(int categoryId)
    {
        try
        {
            var category = await _context.Categories.FindAsync(categoryId);
            if (category == null)
                return "Category not found";

            // Check if category has products
            var hasProducts = await _context.Products.AnyAsync(p => p.CategoryId == categoryId);
            if (hasProducts)
                return "Cannot delete category that has products. Please remove or reassign products first.";

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            return $"Category with ID {categoryId} deleted successfully";
        }
        catch (Exception ex)
        {
            return $"Error deleting category: {ex.Message}";
        }
    }
}
