namespace RagApi.Models;

public class ChatSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BotId { get; set; }
    public Guid ClientId { get; set; }
    public string Messages { get; set; } = "[]";

    public Bot Bot { get; set; } = null!;
}
