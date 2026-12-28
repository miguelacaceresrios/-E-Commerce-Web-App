using Microsoft.EntityFrameworkCore;
using Neotoma.Api.Model;
using Neotoma.Api.Rentals;
namespace Neotoma.Api.Data;

/// <summary>
/// Database context for managing product-related data.
/// Provides access to the Products entity set.
/// </summary>
public class ProductDbContext(DbContextOptions<ProductDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Gets or sets the Products entity set, which represents all products in the database.
    /// </summary>
    public DbSet<Product> Products { get; set; }

    public DbSet<Rental> Rentals => Set<Rental>();

    public DbSet<RentalLine> RentalLines => Set<RentalLine>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Product>(product =>
        {
            product.Property(p => p.Price).HasPrecision(18, 2);
            product.Property(p => p.DepositPerUnit).HasPrecision(18, 2);
            product.ToTable(table => table.HasCheckConstraint("CK_Products_Amounts", "[Price] >= 0 AND [DepositPerUnit] >= 0 AND [Stock] >= 0"));
        });

        builder.Entity<Rental>(rental =>
        {
            rental.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            rental.Property(r => r.LateFee).HasPrecision(18, 2);
            rental.Property(r => r.DamageCharge).HasPrecision(18, 2);
            rental.HasIndex(r => r.CustomerId);
            rental.HasIndex(r => new { r.Status, r.End });
            rental.HasMany(r => r.Lines).WithOne().HasForeignKey(line => line.RentalId).OnDelete(DeleteBehavior.Cascade);
            rental.ToTable(table => table.HasCheckConstraint("CK_Rentals_Dates", "[End] >= [Start]"));
        });

        builder.Entity<RentalLine>(line =>
        {
            line.Property(l => l.DailyRate).HasPrecision(18, 2);
            line.Property(l => l.DepositPerUnit).HasPrecision(18, 2);
            // A product with history cannot be deleted.
            line.HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
            line.ToTable(table => table.HasCheckConstraint("CK_RentalLines_Quantity", "[Quantity] > 0"));
        });
    }
}