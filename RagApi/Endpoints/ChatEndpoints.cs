using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using RagApi.Data;
using RagApi.Models;
using RagApi.Services;

namespace RagApi.Endpoints;

public static class ChatEndpoints
{
    public static void MapChatEndpoints(this WebApplication app)
    {
        // POST /api/bots/{id}/chat — RAG query (no auth, public)
        app.MapPost("/api/bots/{id:guid}/chat", async (
            Guid id,
            HttpContext ctx,
            AppDbContext db,
            OllamaService ollama) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();

            var body = await ctx.Request.ReadFromJsonAsync<ChatRequest>();
            if (body is null || string.IsNullOrWhiteSpace(body.Query))
                return Results.BadRequest("Query is required.");

            // Embed the query
            var queryVector = await ollama.EmbedAsync(bot.EmbedModel, body.Query);
            var pgVector = new Vector(queryVector);

            // Similarity search via pgvector cosine distance
            var topChunks = await db.Embeddings
                .Include(e => e.Document)
                .Where(e => e.Document.BotId == id)
                .OrderBy(e => e.EmbeddingVector!.CosineDistance(pgVector))
                .Take(bot.TopK)
                .Select(e => e.Content)
                .ToListAsync();

            var context = string.Join("\n\n", topChunks);

            var prompt = new StringBuilder();
            prompt.AppendLine(bot.SystemPrompt);
            if (topChunks.Count > 0)
            {
                prompt.AppendLine();
                prompt.AppendLine("Context:");
                prompt.AppendLine(context);
            }
            prompt.AppendLine();
            prompt.Append("Question: ");
            prompt.AppendLine(body.Query);

            var answer = await ollama.GenerateAsync(bot.LlmModel, prompt.ToString());

            // Optionally persist chat history
            var clientId = body.ClientId ?? Guid.NewGuid();
            var session = await db.ChatSessions
                .FirstOrDefaultAsync(s => s.BotId == id && s.ClientId == clientId);

            if (session is null)
            {
                session = new ChatSession { Id = Guid.NewGuid(), BotId = id, ClientId = clientId };
                db.ChatSessions.Add(session);
            }

            var messages = JsonSerializer.Deserialize<List<ChatMessage>>(session.Messages) ?? [];
            messages.Add(new ChatMessage("user", body.Query));
            messages.Add(new ChatMessage("assistant", answer));
            session.Messages = JsonSerializer.Serialize(messages);

            await db.SaveChangesAsync();

            return Results.Ok(new { answer, clientId });
        });

        // GET /api/models — list available Ollama models (no auth)
        app.MapGet("/api/models", async (OllamaService ollama) =>
        {
            var models = await ollama.ListModelsAsync();
            return Results.Ok(models);
        });
    }

    private record ChatRequest(string Query, Guid? ClientId);
    private record ChatMessage(string Role, string Content);
}
