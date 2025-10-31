using Microsoft.EntityFrameworkCore;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.AzureOpenAI;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.Services;
using EcommerceAIChatbot.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure JSON options to handle newlines and special characters
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.WriteIndented = true;
    options.SerializerOptions.AllowTrailingCommas = true;
    options.SerializerOptions.ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip;
    options.SerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
});

// Add Entity Framework
builder.Services.AddDbContext<EcommerceDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("SqlServer")));

// Add Semantic Kernel
builder.Services.AddKernel();
builder.Services.AddSingleton<IChatCompletionService>(provider =>
{
    var kernel = provider.GetRequiredService<Kernel>();
    return new AzureOpenAIChatCompletionService(
        deploymentName: builder.Configuration["SemanticKernel:AzureOpenAI:DeploymentName"] ?? "gpt-4.1",
        endpoint: builder.Configuration["SemanticKernel:AzureOpenAI:Endpoint"] ?? "",
        apiKey: builder.Configuration["SemanticKernel:AzureOpenAI:ApiKey"] ?? "");
});

// Add custom services
builder.Services.AddScoped<ChatService>();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAll");

// Map endpoints
app.MapChatEndpoints();
app.MapCategoryEndpoints();
app.MapProductEndpoints();
app.MapOrderEndpoints();

// Health check endpoint
app.MapGet("/api/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTime.UtcNow }))
   .WithName("HealthCheck")
   .WithTags("Health");

// Seed data endpoint
app.MapPost("/api/seed", async (EcommerceDbContext context) =>
{
    try
    {
        // Ensure database is created
        await context.Database.EnsureCreatedAsync();

        // Check if data already exists
        if (await context.Categories.AnyAsync())
        {
            return Results.Ok(new { message = "Database already seeded" });
        }

        // The seed data is already configured in the DbContext
        await context.SaveChangesAsync();

        return Results.Ok(new { message = "Database seeded successfully" });
    }
    catch (Exception ex)
    {
        return Results.Problem($"Error seeding database: {ex.Message}");
    }
})
.WithName("SeedDatabase")
.WithTags("Utility");

app.Run();
