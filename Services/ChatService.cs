using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.Plugins;
using EcommerceAIChatbot.DTOs;
using System.Collections.Concurrent;

namespace EcommerceAIChatbot.Services;

public class ChatService
{
    private readonly Kernel _kernel;
    private readonly EcommerceDbContext _context;
    private readonly ConcurrentDictionary<Guid, ChatHistory> _conversations = new();
    private readonly Timer _cleanupTimer;

    public ChatService(Kernel kernel, EcommerceDbContext context)
    {
        _kernel = kernel;
        _context = context;
        
        // Register plugins
        _kernel.Plugins.AddFromObject(new CategoryPlugin(_context), "CategoryPlugin");
        _kernel.Plugins.AddFromObject(new ProductPlugin(_context), "ProductPlugin");
        _kernel.Plugins.AddFromObject(new OrderPlugin(_context), "OrderPlugin");

        // Setup cleanup timer (runs every hour)
        _cleanupTimer = new Timer(CleanupOldConversations, null, TimeSpan.FromHours(1), TimeSpan.FromHours(1));
    }

    public async Task<ChatResponse> ProcessMessageAsync(ChatRequest request)
    {
        var conversationId = request.ConversationId ?? Guid.NewGuid();
        
        // Get or create conversation history
        var chatHistory = _conversations.GetOrAdd(conversationId, _ => new ChatHistory());
        
        // Add user message to history
        chatHistory.AddUserMessage(request.Message);
        
        try
        {
            // Get chat completion service
            var chatCompletionService = _kernel.GetRequiredService<IChatCompletionService>();
            
            // Create execution settings to enable function calling
            var executionSettings = new OpenAIPromptExecutionSettings
            {
                ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
                MaxTokens = 2000
            };

            // Get response from AI with function calling enabled
            var result = await chatCompletionService.GetChatMessageContentAsync(
                chatHistory, 
                executionSettings, 
                _kernel);

            var response = result.Content ?? "I'm sorry, I couldn't process your request.";
            
            // Add assistant response to history
            chatHistory.AddAssistantMessage(response);
            
            return new ChatResponse
            {
                Response = response,
                ConversationId = conversationId
            };
        }
        catch (Exception ex)
        {
            var errorResponse = $"I encountered an error while processing your request: {ex.Message}";
            chatHistory.AddAssistantMessage(errorResponse);
            
            return new ChatResponse
            {
                Response = errorResponse,
                ConversationId = conversationId
            };
        }
    }

    public void ClearConversation(Guid conversationId)
    {
        _conversations.TryRemove(conversationId, out _);
    }

    public void ClearAllConversations()
    {
        _conversations.Clear();
    }

    private void CleanupOldConversations(object? state)
    {
        var cutoffTime = DateTime.UtcNow.AddHours(-24); // Remove conversations older than 24 hours
        
        var keysToRemove = _conversations
            .Where(kvp => kvp.Value.LastUpdated < cutoffTime)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in keysToRemove)
        {
            _conversations.TryRemove(key, out _);
        }
    }

    public void Dispose()
    {
        _cleanupTimer?.Dispose();
    }
}

public class ChatHistory : Microsoft.SemanticKernel.ChatCompletion.ChatHistory
{
    public DateTime LastUpdated { get; private set; } = DateTime.UtcNow;

    public new void AddUserMessage(string content)
    {
        base.AddUserMessage(content);
        LastUpdated = DateTime.UtcNow;
    }

    public new void AddAssistantMessage(string content)
    {
        base.AddAssistantMessage(content);
        LastUpdated = DateTime.UtcNow;
    }
}
