namespace PosDesktop.Core.Data;

// Port of pos-system prisma/schema.prisma. Dropped for single-PC use: Sale.SyncedAt/SyncedById
// (no offline sync) and Setting.Timezone (the PC's own time zone is used).
// All DateTime values are UTC.

// Ordered by rank so `role >= Role.Manager` works (stored as text, so order is safe to rely on)
public enum Role { Cashier, Manager, Admin }
public enum StockReason { Sale, Receive, Adjust, Return }
public enum SaleStatus { Completed, Voided }
public enum PaymentMethod { Cash, Card, Other }

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Email { get; set; } // stored lower-case
    public required string PasswordHash { get; set; }
    public string? PinHash { get; set; }
    public Role Role { get; set; } = Role.Cashier;
    public bool Active { get; set; } = true;
    public int FailedPinAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public List<Product> Products { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Sku { get; set; }
    public string? Barcode { get; set; }
    public required string Name { get; set; }
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public decimal TaxRate { get; set; } // percent, 10.00 = 10 %
    public int StockQty { get; set; }
    public int ReorderLevel { get; set; }
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class StockMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public int QtyChange { get; set; }
    public StockReason Reason { get; set; }
    public Guid? SaleId { get; set; }
    public Sale? Sale { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Sale
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string ReceiptNo { get; set; }
    public required string DeviceCode { get; set; }
    public Guid CashierId { get; set; }
    public User? Cashier { get; set; }
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public SaleStatus Status { get; set; } = SaleStatus.Completed;
    public DateTime CreatedAt { get; set; }
    public Guid? VoidedById { get; set; }
    public User? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public List<SaleItem> Items { get; set; } = [];
    public List<Payment> Payments { get; set; } = [];
}

public class SaleItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public required string NameSnapshot { get; set; }
    public decimal UnitPrice { get; set; }
    public int Qty { get; set; }
    public decimal Discount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal Tax { get; set; }
    public decimal LineTotal { get; set; }
}

public class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SaleId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public decimal? Tendered { get; set; }
    public string? Reference { get; set; }
}

public class Setting
{
    public int Id { get; set; } = 1;
    public string ShopName { get; set; } = "My Shop";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string TaxId { get; set; } = "";
    public string Currency { get; set; } = "USD";
    public string ReceiptFooter { get; set; } = "Thank you!";
    public string DeviceCode { get; set; } = "PC1"; // replaces the web POS device-setup screen
    public DateTime UpdatedAt { get; set; }
}
