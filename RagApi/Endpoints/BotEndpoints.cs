using Microsoft.EntityFrameworkCore;
using RagApi.Data;
using RagApi.Models;

namespace RagApi.Endpoints;

public static class BotEndpoints
{
    public static void MapBotEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bots");

        // POST /api/bots — create bot (admin key required)
        group.MapPost("/", async (HttpContext ctx, AppDbContext db, IConfiguration config) =>
        {
            if (!ValidateAdminKey(ctx, config))
                return Results.Unauthorized();

            var body = await ctx.Request.ReadFromJsonAsync<CreateBotRequest>();
            if (body is null || string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest("Name is required.");

            var bot = new Bot
            {
                Id = Guid.NewGuid(),
                ProviderId = body.ProviderId ?? Guid.NewGuid(),
                Name = body.Name,
                LlmModel = body.LlmModel ?? "llama3.2",
                EmbedModel = body.EmbedModel ?? "nomic-embed-text",
                SystemPrompt = body.SystemPrompt ?? "You are a helpful assistant.",
                ChunkSize = body.ChunkSize ?? 512,
                TopK = body.TopK ?? 5,
                BotApiKey = Guid.NewGuid().ToString(),
                Branding = body.Branding
            };

            db.Bots.Add(bot);
            await db.SaveChangesAsync();
            return Results.Created($"/api/bots/{bot.Id}", bot);
        });

        // GET /api/bots — list all bots (admin key required)
        group.MapGet("/", async (HttpContext ctx, AppDbContext db, IConfiguration config) =>
        {
            if (!ValidateAdminKey(ctx, config))
                return Results.Unauthorized();

            var bots = await db.Bots
                .Select(b => new { b.Id, b.Name, b.LlmModel, b.EmbedModel, b.TopK, b.ChunkSize, b.BotApiKey })
                .ToListAsync();
            return Results.Ok(bots);
        });

        // GET /api/bots/{id} — get bot config (bot api key required)
        group.MapGet("/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();
            return Results.Ok(bot);
        });

        // PUT /api/bots/{id} — update bot config (bot api key required)
        group.MapPut("/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();

            var body = await ctx.Request.ReadFromJsonAsync<UpdateBotRequest>();
            if (body is null) return Results.BadRequest();

            if (body.Name is not null) bot.Name = body.Name;
            if (body.LlmModel is not null) bot.LlmModel = body.LlmModel;
            if (body.EmbedModel is not null) bot.EmbedModel = body.EmbedModel;
            if (body.SystemPrompt is not null) bot.SystemPrompt = body.SystemPrompt;
            if (body.ChunkSize.HasValue) bot.ChunkSize = body.ChunkSize.Value;
            if (body.TopK.HasValue) bot.TopK = body.TopK.Value;
            if (body.Branding is not null) bot.Branding = body.Branding;

            await db.SaveChangesAsync();
            return Results.Ok(bot);
        });

        // DELETE /api/bots/{id} — delete bot (bot api key required)
        group.MapDelete("/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db) =>
        {
            var bot = await db.Bots.FindAsync(id);
            if (bot is null) return Results.NotFound();
            if (!ValidateBotKey(ctx, bot)) return Results.Unauthorized();

            db.Bots.Remove(bot);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    private static bool ValidateAdminKey(HttpContext ctx, IConfiguration config)
    {
        var expected = config["AdminApiKey"] ?? "changeme";
        return ctx.Request.Headers.TryGetValue("X-Api-Key", out var key) && key == expected;
    }

    private static bool ValidateBotKey(HttpContext ctx, Bot bot)
    {
        return ctx.Request.Headers.TryGetValue("X-Api-Key", out var key) && key == bot.BotApiKey;
    }

    private record CreateBotRequest(
        string Name,
        Guid? ProviderId,
        string? LlmModel,
        string? EmbedModel,
        string? SystemPrompt,
        int? ChunkSize,
        int? TopK,
        string? Branding
    );

    private record UpdateBotRequest(
        string? Name,
        string? LlmModel,
        string? EmbedModel,
        string? SystemPrompt,
        int? ChunkSize,
        int? TopK,
        string? Branding
    );
}
