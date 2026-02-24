using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using RagApi.Models;

namespace RagApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Bot> Bots => Set<Bot>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<Embedding> Embeddings => Set<Embedding>();
    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<Bot>(e =>
        {
            e.ToTable("Bots");
            e.HasKey(b => b.Id);
            e.Property(b => b.Branding).HasColumnType("jsonb");
            e.HasMany(b => b.Documents).WithOne(d => d.Bot).HasForeignKey(d => d.BotId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(b => b.ChatSessions).WithOne(s => s.Bot).HasForeignKey(s => s.BotId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Document>(e =>
        {
            e.ToTable("Documents");
            e.HasKey(d => d.Id);
            e.HasMany(d => d.Embeddings).WithOne(em => em.Document).HasForeignKey(em => em.DocId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Embedding>(e =>
        {
            e.ToTable("Embeddings");
            e.HasKey(em => em.Id);
            e.Property(em => em.EmbeddingVector).HasColumnType("vector(768)");
        });

        modelBuilder.Entity<ChatSession>(e =>
        {
            e.ToTable("ChatSessions");
            e.HasKey(s => s.Id);
            e.Property(s => s.Messages).HasColumnType("jsonb");
        });
    }
}
