using KnowledgeBase.API.Models;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeBase.API.Data;

public class KnowledgeDbContext(DbContextOptions<KnowledgeDbContext> options) : DbContext(options)
{
    public DbSet<IndexedDocument> Documents => Set<IndexedDocument>();
    public DbSet<DocumentChunk> Chunks => Set<DocumentChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IndexedDocument>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FilePath).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => x.FilePath).IsUnique();
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.FileHash).HasMaxLength(64);
        });

        modelBuilder.Entity<DocumentChunk>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Content).HasColumnType("nvarchar(max)");
            // Embedding stored as JSON string (float array) for broad SQL Server compat.
            // If you're on SQL Server 2025+, swap to vector(1536) column type.
            e.Property(x => x.EmbeddingJson).HasColumnType("nvarchar(max)");
            e.HasOne(x => x.Document)
             .WithMany(d => d.Chunks)
             .HasForeignKey(x => x.DocumentId)
             .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
