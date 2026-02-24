namespace RagApi.Models;

public class Document
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BotId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;

    public Bot Bot { get; set; } = null!;
    public ICollection<Embedding> Embeddings { get; set; } = [];
}
