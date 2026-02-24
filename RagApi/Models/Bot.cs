namespace RagApi.Models;

public class Bot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProviderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LlmModel { get; set; } = "llama3.2";
    public string EmbedModel { get; set; } = "nomic-embed-text";
    public string SystemPrompt { get; set; } = "You are a helpful assistant.";
    public int ChunkSize { get; set; } = 512;
    public int TopK { get; set; } = 5;
    public string BotApiKey { get; set; } = Guid.NewGuid().ToString();
    public string? Branding { get; set; }

    public ICollection<Document> Documents { get; set; } = [];
    public ICollection<ChatSession> ChatSessions { get; set; } = [];
}
