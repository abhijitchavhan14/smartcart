namespace OrderService.Models;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty; // snapshot at order time
    public string ProductSKU { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }  // snapshot at order time
    public decimal TotalPrice => UnitPrice * Quantity;

    // Navigation
    public Order Order { get; set; } = null!;
}
