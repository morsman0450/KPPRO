using System.Linq.Expressions;
using Drevenka.Core.Entities;
using Drevenka.Core.Interfaces;
using Drevenka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Drevenka.Infrastructure.Repositories;

/// <summary>
/// Generická implementace repozitáře využívající Entity Framework Core.
/// </summary>
public class Repository<T> : IRepository<T> where T : class
{
    protected readonly DrevenkaDbContext _context;
    protected readonly DbSet<T> _dbSet;

    public Repository(DrevenkaDbContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        // Pro klíčové entity zajistíme potřebné Include pro aplikační logiku
        if (typeof(T) == typeof(Product))
        {
            return await _context.Products
                .Include(p => p.ProductCategories)
                .ThenInclude(pc => pc.Category)
                .Include(p => p.StockItems)
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken) as T;
        }

        if (typeof(T) == typeof(Order))
        {
            return await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.Id == id, cancellationToken) as T;
        }

        return await _dbSet.FindAsync(new object[] { id }, cancellationToken);
    }

    public virtual async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        if (typeof(T) == typeof(Product))
        {
            return (await _context.Products
                .Include(p => p.ProductCategories)
                .ThenInclude(pc => pc.Category)
                .Include(p => p.StockItems)
                .ToListAsync(cancellationToken)) as IReadOnlyList<T> ?? new List<T>();
        }

        if (typeof(T) == typeof(Order))
        {
            return (await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .ThenInclude(p => p.ProductCategories)
                .ToListAsync(cancellationToken)) as IReadOnlyList<T> ?? new List<T>();
        }

        return await _dbSet.ToListAsync(cancellationToken);
    }

    public virtual async Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
    {
        IQueryable<T> query = _dbSet;
        if (typeof(T) == typeof(Order))
        {
            query = _context.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
                .ThenInclude(p => p.ProductCategories).Cast<T>();
        }
        if (typeof(T) == typeof(StockMovement))
        {
            query = _context.StockMovements.Include(m => m.Product)
                .Include(m => m.SourceWarehouse).Include(m => m.TargetWarehouse).Cast<T>();
        }
        return await query.Where(predicate).ToListAsync(cancellationToken);
    }

    public virtual async Task AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        await _dbSet.AddAsync(entity, cancellationToken);
    }

    public virtual void Update(T entity)
    {
        _dbSet.Update(entity);
    }

    public virtual void Remove(T entity)
    {
        _dbSet.Remove(entity);
    }
}

/// <summary>
/// Implementace UnitOfWork pro řízení transakčních uložení.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly DrevenkaDbContext _context;

    public UnitOfWork(DrevenkaDbContext context)
    {
        _context = context;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }
}
