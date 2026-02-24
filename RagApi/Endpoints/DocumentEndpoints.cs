using Pgvector;
using RagApi.Data;
using RagApi.Models;
using RagApi.Services;

namespace RagApi.Endpoints;

public static class DocumentEndpoints
{
    private static readonly HashSet<string> AllowedExtensions = [".txt", ".md"];

    public static void MapDocumentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bots/{id:guid}/documents");

        // POST /api/bots/{id}/documents — upload and index a document (bot api key required)
        group.MapPost("/", async (
            Guid id,
            HttpContext ctx,
            AppDbContext db,
            OllamaService ollama,
            ChunkingService chunker) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();

            if (!ctx.Request.HasFormContentType)
                return Results.BadRequest("Multipart form expected.");

            var form = await ctx.Request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file is null)
                return Results.BadRequest("No file uploaded.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                return Results.BadRequest("Only .txt and .md files are supported.");

            string content;
            using (var reader = new StreamReader(file.OpenReadStream()))
                content = await reader.ReadToEndAsync();

            var doc = new Document
            {
                Id = Guid.NewGuid(),
                BotId = id,
                FileName = file.FileName,
                Content = content
            };
            db.Documents.Add(doc);
            await db.SaveChangesAsync();

            var chunks = chunker.Chunk(content, bot.ChunkSize);
            var embeddings = new List<Embedding>(chunks.Count);

            foreach (var chunk in chunks)
            {
                var vector = await ollama.EmbedAsync(bot.EmbedModel, chunk);
                embeddings.Add(new Embedding
                {
                    Id = Guid.NewGuid(),
                    DocId = doc.Id,
                    Content = chunk,
                    EmbeddingVector = new Vector(vector)
                });
            }

            db.Embeddings.AddRange(embeddings);
            await db.SaveChangesAsync();

            return Results.Ok(new { documentId = doc.Id, chunkCount = chunks.Count });
        });

        // GET /api/bots/{id}/documents — list documents (bot api key required)
        group.MapGet("/", async (Guid id, HttpContext ctx, AppDbContext db) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();

            var docs = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
                .ToListAsync(db.Documents
                    .Where(d => d.BotId == id)
                    .Select(d => new { d.Id, d.FileName }));

            return Results.Ok(docs);
        });

        // DELETE /api/bots/{id}/documents/{docId} — delete document + embeddings (bot api key required)
        group.MapDelete("/{docId:guid}", async (Guid id, Guid docId, HttpContext ctx, AppDbContext db) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();

            var doc = await db.Documents.FindAsync(docId);
            if (doc is null || doc.BotId != id) return Results.NotFound();

            db.Documents.Remove(doc);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    private static bool ValidateBotKey(HttpContext ctx, Bot bot)
    {
        return ctx.Request.Headers.TryGetValue("X-Api-Key", out var key) && key == bot.BotApiKey;
    }
}
