using Microsoft.EntityFrameworkCore;
using WolverineSample.Api.Orders;

namespace WolverineSample.Api.Data;

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(order =>
        {
            order.HasKey(x => x.Id);
            // Enforced by SQL Server: a longer name makes the insert fail,
            // which shows the outbox rolling back the order and its OrderPlaced message together.
            order.Property(x => x.Customer).HasMaxLength(100);
            order.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            // Lines live inside the Order aggregate; EF loads them with every Order query.
            // Read-only Lines property: EF reads and writes the private _lines field.
            order.OwnsMany(x => x.Lines);
            order.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }
}
