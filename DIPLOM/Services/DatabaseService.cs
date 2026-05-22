using DIPLOM.Data;
using DIPLOM.Models;
using Microsoft.EntityFrameworkCore;

namespace DIPLOM.Services;

public class DatabaseService : IDisposable
{
    private readonly DiplomContext _context;
    private bool _disposed;

    public DatabaseService()
    {
        _context = new DiplomContext();
    }

    // 🔹 Получить все активные товары
    public async Task<List<Product>> GetActiveProductsAsync()
    {
        return await _context.Products
            .Include(p => p.Category)
            .Where(p => p.IsActive == true)
            .ToListAsync();
    }

    // 🔹 Получить товар по ID
    public async Task<Product?> GetProductByIdAsync(long id)
    {
        return await _context.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    // 🔹 Добавить заказ
    public async Task<bool> AddOrderAsync(Order order)
    {
        await _context.Orders.AddAsync(order);
        return await _context.SaveChangesAsync() > 0;
    }

    // 🔹 Dispose паттерн
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _context?.Dispose();
        }
        _disposed = true;
    }
}