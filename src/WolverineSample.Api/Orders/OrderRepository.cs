using Microsoft.EntityFrameworkCore;
using WolverineSample.Api.Data;

namespace WolverineSample.Api.Orders;

public interface IOrderRepository
{
    Task<List<Order>> GetAllAsync(CancellationToken cancellationToken = default);

    // Read-only: the returned order is not tracked, so changes to it are not saved.
    Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    // Tracked: changes to the returned order are saved when the handler's transaction commits.
    Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(Order order);
}

// No SaveChanges method on purpose: Wolverine's EF Core transactional middleware calls
// SaveChangesAsync and commits (together with the outbox) after the endpoint or handler returns.
// Wolverine sees OrdersDbContext in this class's constructor, so endpoints and handlers that
// take only IOrderRepository still get that transaction.
public class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public Task<List<Order>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return db.Orders.AsNoTracking().OrderBy(x => x.Customer).ToListAsync(cancellationToken);
    }

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await db.Orders.FindAsync([id], cancellationToken);
    }

    public void Add(Order order)
    {
        db.Orders.Add(order);
    }
}
