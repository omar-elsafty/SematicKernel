using Microsoft.AspNetCore.Mvc;
using EcommerceAIChatbot.Services;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Endpoints;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/chat")
            .WithTags("Chat")
            .WithOpenApi();

        group.MapPost("/", async (
            HttpContext context,
            ChatService chatService) =>
        {
            try
            {
                // Read the raw request body
                using var reader = new StreamReader(context.Request.Body);
                var jsonString = await reader.ReadToEndAsync();
                
                // Parse JSON with error handling
                ChatRequest request;
                try
                {
                    request = System.Text.Json.JsonSerializer.Deserialize<ChatRequest>(jsonString, new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        AllowTrailingCommas = true,
                        ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }) ?? new ChatRequest();
                }
                catch (System.Text.Json.JsonException jsonEx)
                {
                    return Results.BadRequest(new { 
                        error = "Invalid JSON format", 
                        details = jsonEx.Message,
                        suggestion = "Ensure newlines and special characters are properly escaped in your JSON"
                    });
                }

                if (string.IsNullOrWhiteSpace(request.Message))
                {
                    return Results.BadRequest(new { error = "Message cannot be empty" });
                }

                var response = await chatService.ProcessMessageAsync(request);
                return Results.Ok(response);
            }
            catch (Exception ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    statusCode: 500,
                    title: "Chat processing error");
            }
        })
        .WithName("ProcessChatMessage")
        .WithSummary("Process a chat message with the AI assistant")
        .WithDescription("Sends a natural language message to the AI assistant for processing e-commerce operations");

        group.MapDelete("/conversation/{conversationId:guid}", (
            Guid conversationId,
            ChatService chatService) =>
        {
            chatService.ClearConversation(conversationId);
            return Results.Ok(new { message = "Conversation cleared successfully" });
        })
        .WithName("ClearConversation")
        .WithSummary("Clear a specific conversation")
        .WithDescription("Removes the conversation history for the specified conversation ID");

        group.MapDelete("/conversations", (ChatService chatService) =>
        {
            chatService.ClearAllConversations();
            return Results.Ok(new { message = "All conversations cleared successfully" });
        })
        .WithName("ClearAllConversations")
        .WithSummary("Clear all conversations")
        .WithDescription("Removes all conversation history");
    }
}
