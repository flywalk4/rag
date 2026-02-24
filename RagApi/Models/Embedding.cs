using Pgvector;

namespace RagApi.Models;

public class Embedding
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocId { get; set; }
    public string Content { get; set; } = string.Empty;
    public Vector? EmbeddingVector { get; set; }

    public Document Document { get; set; } = null!;
}
