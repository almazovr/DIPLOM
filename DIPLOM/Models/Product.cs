// 📁 DIPLOM.Models/Product.cs
using API.Models;
using DIPLOM.Models;
using System.ComponentModel.DataAnnotations.Schema;  // 🔹 Добавьте этот using

public partial class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Brand { get; set; }
    public decimal Price { get; set; }

    // 🔹 Цена со скидкой (уже есть в модели)
    public decimal? NewPrice { get; set; }

    public string? Image { get; set; }
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public string? Attributes { get; set; }
    public bool? IsActive { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // 🔹 Маппинг на столбец БД (если имя отличается)
    [Column("category_name")]
    public string? CategoryName { get; set; }

    // 🔹 Поля склада
    public int StockQuantity { get; set; } = 0;
    public int MinStockThreshold { get; set; } = 5;

    [NotMapped]
    public bool HasDiscount => NewPrice.HasValue && NewPrice.Value > 0 && NewPrice.Value < Price;

    /// <summary>
    /// Размер скидки в процентах (например, 20 для -20%)
    /// </summary>
    [NotMapped]
    public int DiscountPercent => HasDiscount
        ? (int)Math.Round((1m - NewPrice.Value / Price) * 100m)
        : 0;

    /// <summary>
    /// Сумма экономии в рублях
    /// </summary>
    [NotMapped]
    public decimal SavingsAmount => HasDiscount ? Price - NewPrice.Value : 0;

    /// <summary>
    /// Цена для отображения (возвращает NewPrice если есть скидка, иначе Price)
    /// </summary>
    [NotMapped]
    public decimal DisplayPrice => HasDiscount && NewPrice.HasValue ? NewPrice.Value : Price;

    // 🔹 Навигационные свойства
    public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
    public virtual ProductCategory? Category { get; set; }
    public virtual ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();
    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();
    public virtual ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();
}