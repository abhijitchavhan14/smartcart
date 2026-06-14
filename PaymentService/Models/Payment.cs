namespace PaymentService.Models;

public class Payment
{
    public int           Id             { get; set; }
    public int           OrderId        { get; set; }
    public string        UserId         { get; set; } = string.Empty;
    public string        UserEmail      { get; set; } = string.Empty;
    public decimal       Amount         { get; set; }
    public PaymentStatus Status         { get; set; } = PaymentStatus.Pending;
    public PaymentMethod Method         { get; set; } = PaymentMethod.CreditCard;
    public string?       TransactionId  { get; set; } // from payment gateway
    public string?       FailureReason  { get; set; }
    public int           RetryCount     { get; set; } = 0;
    public DateTime      CreatedAt      { get; set; } = DateTime.UtcNow;
    public DateTime      UpdatedAt      { get; set; } = DateTime.UtcNow;
}

public enum PaymentStatus
{
    Pending   = 1,
    Succeeded = 2,
    Failed    = 3,
    Refunded  = 4
}

public enum PaymentMethod
{
    CreditCard = 1,
    DebitCard  = 2,
    UPI        = 3,
    NetBanking = 4,
    COD        = 5  // Cash on Delivery
}
