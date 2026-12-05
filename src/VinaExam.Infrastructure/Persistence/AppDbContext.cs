using Microsoft.EntityFrameworkCore;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// The single EF Core unit of work for the application. Entity mappings live in
/// <c>Persistence/Configurations</c> as <see cref="IEntityTypeConfiguration{TEntity}"/> classes (Fluent API).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
