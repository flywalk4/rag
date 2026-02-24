using Microsoft.EntityFrameworkCore;
using RagApi.Data;
using RagApi.Endpoints;
using RagApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
builder.Services.AddDbContext<AppDbContext>(opts =>
    opts.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        o => o.UseVector()
    )
);

// Services
builder.Services.AddSingleton<OllamaService>();
builder.Services.AddSingleton<ChunkingService>();

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS (allow Flask frontend)
builder.Services.AddCors(opts =>
    opts.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader())
);

var app = builder.Build();

// Auto-create tables if they don't exist (init.sql handles schema via docker entrypoint)
// EnsureCreated is a no-op if tables already exist from init.sql
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try { db.Database.EnsureCreated(); }
    catch { /* Tables already exist from init.sql */ }
}

app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapBotEndpoints();
app.MapDocumentEndpoints();
app.MapChatEndpoints();

app.Run();
