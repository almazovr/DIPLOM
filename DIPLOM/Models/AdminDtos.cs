// 📁 DIPLOM/Models/AdminDtos.cs
namespace DIPLOM.Models;

// 🔹 DTO для отображения заказа в админ-панели и панели менеджера
public class OrderAdminDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;

    // 🔹 🔹 🔹 Поля кассира
    public int? CashierId { get; set; }
    public string? CashierName { get; set; }

    public int StatusId { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string? Comment { get; set; }
    public DateTime? CreatedAt { get; set; }
}

// 🔹 DTO для таблицы товаров
public class ProductGridDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

// 🔹 DTO для экспорта товаров
public class ProductExportDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public DateTime? CreatedAt { get; set; }
}

// 🔹 DTO для таблицы пользователей
public class UserGridDto
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public bool IsActive { get; set; }
    public DateTime? CreatedAt { get; set; }
}