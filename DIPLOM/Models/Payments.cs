// 📁 API/Models/Payment.cs
public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string YooKassaPaymentId { get; set; } = string.Empty; // ID из ЮKassa
    public string Status { get; set; } = "pending"; // pending, succeeded, canceled
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Order Order { get; set; } = null!;
}