using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products { get; set; }
    public DbSet<Category> category { get; set; } // Renommé en majuscule pour cohérence

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configuration du produit
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Nom)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(e => e.Prix)
                  .HasColumnType("decimal(18,2)")
                  .IsRequired();

            entity.Property(e => e.ImageUrl)
                  .HasDefaultValue("/images/products/razor.png")
                  .HasMaxLength(500);

            entity.Property(e => e.Description)
                  .HasMaxLength(1000);

            // Relation correcte Product ↔ Category
            entity.HasOne(e => e.Category)
                  .WithMany(c => c.Products) // <-- navigation inverse correcte
                  .HasForeignKey(e => e.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Configuration de Category (optionnel si simple)
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name)
                  .IsRequired()
                  .HasMaxLength(200);
        });
    }
}
