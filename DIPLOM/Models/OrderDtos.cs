// 📁 DIPLOM/Models/OrderDtos.cs
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DIPLOM.Models;

public class OrderDto
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string? UserName { get; set; }
    public int? CashierId { get; set; }
    public string? CashierName { get; set; }
    public int? StatusId { get; set; }
    public string? StatusName { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Comment { get; set; }
    public DateTime? CreatedAt { get; set; }

    // 🔹 🔹 🔹 Сделайте это свойство опциональным (может быть null)
    public List<OrderItemDto>? OrderItems { get; set; }
}

public class OrderDetailDto : OrderDto
{
    [JsonPropertyName("Items")]
    public new List<OrderItemDto>? Items { get; set; }
}

public class OrderCreateDto
{
    public int UserId { get; set; }
    public int? StatusId { get; set; }
    public string? Comment { get; set; }
}

public class OrderUpdateDto
{
    public int Id { get; set; }
    public int StatusId { get; set; }
    public string? Comment { get; set; }
}

public class OrderStatusUpdateDto
{
    public int StatusId { get; set; }
    public int? CashierId { get; set; }
}

public class OrderItemDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? ProductBrand { get; set; }
    public int Quantity { get; set; }
    public decimal PriceAtTime { get; set; }
    public DateTime? CreatedAt { get; set; }
}

public class CashierReportDto
{
    public int UserId { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public DateTime WorkDate { get; set; }
    public int OrdersCount { get; set; }
    public decimal TotalAmount { get; set; }
}
// 🔹 OrderAdminDto — НЕТ! Он в AdminDtos.cs