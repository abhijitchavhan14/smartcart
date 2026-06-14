using NotificationService.Models;

namespace NotificationService.Services;

public interface IEmailTemplateService
{
    EmailMessage OrderPlaced(OrderPlacedEvent e);
    EmailMessage PaymentSucceeded(PaymentSucceededEvent e);
    EmailMessage PaymentFailed(PaymentFailedEvent e);
    EmailMessage OrderShipped(OrderShippedEvent e);
    EmailMessage OrderCancelled(OrderCancelledEvent e);
}

public class EmailTemplateService : IEmailTemplateService
{
    // ── Order Placed ──────────────────────────────────────────────────────────
    public EmailMessage OrderPlaced(OrderPlacedEvent e) => new()
    {
        To      = e.UserEmail,
        Subject = $"✅ Order #{e.OrderId} Confirmed — SmartCart",
        Body    = $"""
        {Header()}
        <div style="padding:30px;">
          <h2 style="color:#1e40af;">Order Confirmed! 🎉</h2>
          <p>Hi there! Your order has been placed successfully.</p>

          <div style="background:#f0f9ff;border-radius:12px;padding:20px;margin:20px 0;">
            <p><strong>Order ID:</strong> #{e.OrderId}</p>
            <p><strong>Order Date:</strong> {e.PlacedAt:dd MMM yyyy, hh:mm tt}</p>
            <p><strong>Shipping To:</strong> {e.ShippingAddress}</p>
          </div>

          <h3 style="color:#374151;">Items Ordered</h3>
          <table style="width:100%;border-collapse:collapse;">
            <thead>
              <tr style="background:#f3f4f6;">
                <th style="padding:10px;text-align:left;">Product</th>
                <th style="padding:10px;text-align:center;">Qty</th>
                <th style="padding:10px;text-align:right;">Price</th>
              </tr>
            </thead>
            <tbody>
              {string.Join("", e.Items.Select(i => $"""
                <tr style="border-bottom:1px solid #f3f4f6;">
                  <td style="padding:10px;">{i.ProductName}</td>
                  <td style="padding:10px;text-align:center;">{i.Quantity}</td>
                  <td style="padding:10px;text-align:right;">₹{i.UnitPrice * i.Quantity:N2}</td>
                </tr>
              """))}
            </tbody>
            <tfoot>
              <tr>
                <td colspan="2" style="padding:10px;font-weight:bold;">Total</td>
                <td style="padding:10px;text-align:right;font-weight:bold;color:#1e40af;">
                  ₹{e.Total:N2}
                </td>
              </tr>
            </tfoot>
          </table>

          <p style="margin-top:20px;color:#6b7280;font-size:14px;">
            We'll notify you when your order is shipped. Thank you for shopping with SmartCart!
          </p>
        </div>
        {Footer()}
        """
    };

    // ── Payment Succeeded ─────────────────────────────────────────────────────
    public EmailMessage PaymentSucceeded(PaymentSucceededEvent e) => new()
    {
        To      = e.UserEmail,
        Subject = $"💳 Payment Confirmed for Order #{e.OrderId} — SmartCart",
        Body    = $"""
        {Header()}
        <div style="padding:30px;">
          <h2 style="color:#16a34a;">Payment Successful! ✅</h2>
          <p>Your payment has been processed successfully.</p>

          <div style="background:#f0fdf4;border-radius:12px;padding:20px;margin:20px 0;
                      border-left:4px solid #16a34a;">
            <p><strong>Payment ID:</strong> #{e.PaymentId}</p>
            <p><strong>Order ID:</strong> #{e.OrderId}</p>
            <p><strong>Amount Paid:</strong> ₹{e.Amount:N2}</p>
            <p><strong>Date:</strong> {e.PaidAt:dd MMM yyyy, hh:mm tt}</p>
          </div>

          <p style="color:#6b7280;font-size:14px;">
            Your order is now being processed. You'll receive another email when it ships.
          </p>
        </div>
        {Footer()}
        """
    };

    // ── Payment Failed ────────────────────────────────────────────────────────
    public EmailMessage PaymentFailed(PaymentFailedEvent e) => new()
    {
        To      = e.UserEmail,
        Subject = $"❌ Payment Failed for Order #{e.OrderId} — SmartCart",
        Body    = $"""
        {Header()}
        <div style="padding:30px;">
          <h2 style="color:#dc2626;">Payment Failed ❌</h2>
          <p>Unfortunately, your payment could not be processed.</p>

          <div style="background:#fef2f2;border-radius:12px;padding:20px;margin:20px 0;
                      border-left:4px solid #dc2626;">
            <p><strong>Order ID:</strong> #{e.OrderId}</p>
            <p><strong>Reason:</strong> {e.Reason}</p>
            <p><strong>Date:</strong> {e.FailedAt:dd MMM yyyy, hh:mm tt}</p>
          </div>

          <p>Please try again or use a different payment method.</p>
          <a href="http://localhost:3000/orders/{e.OrderId}"
             style="display:inline-block;background:#2563eb;color:white;
                    padding:12px 24px;border-radius:8px;text-decoration:none;
                    font-weight:bold;margin-top:10px;">
            Retry Payment
          </a>
        </div>
        {Footer()}
        """
    };

    // ── Order Shipped ─────────────────────────────────────────────────────────
    public EmailMessage OrderShipped(OrderShippedEvent e) => new()
    {
        To      = e.UserEmail,
        Subject = $"🚚 Order #{e.OrderId} Shipped — SmartCart",
        Body    = $"""
        {Header()}
        <div style="padding:30px;">
          <h2 style="color:#7c3aed;">Your Order is On the Way! 🚚</h2>
          <p>Great news! Your order has been shipped.</p>

          <div style="background:#faf5ff;border-radius:12px;padding:20px;margin:20px 0;
                      border-left:4px solid #7c3aed;">
            <p><strong>Order ID:</strong> #{e.OrderId}</p>
            <p><strong>Courier:</strong> {e.CourierName}</p>
            <p><strong>Tracking Number:</strong>
               <code style="background:#f3f4f6;padding:2px 6px;border-radius:4px;">
                 {e.TrackingNumber}
               </code>
            </p>
            <p><strong>Shipped On:</strong> {e.ShippedAt:dd MMM yyyy, hh:mm tt}</p>
          </div>

          <p style="color:#6b7280;font-size:14px;">
            Use the tracking number above to track your shipment.
          </p>
        </div>
        {Footer()}
        """
    };

    // ── Order Cancelled ───────────────────────────────────────────────────────
    public EmailMessage OrderCancelled(OrderCancelledEvent e) => new()
    {
        To      = e.UserEmail,
        Subject = $"🚫 Order #{e.OrderId} Cancelled — SmartCart",
        Body    = $"""
        {Header()}
        <div style="padding:30px;">
          <h2 style="color:#dc2626;">Order Cancelled</h2>
          <p>Your order has been cancelled as requested.</p>

          <div style="background:#fef2f2;border-radius:12px;padding:20px;margin:20px 0;">
            <p><strong>Order ID:</strong> #{e.OrderId}</p>
            <p><strong>Reason:</strong> {e.Reason}</p>
            <p><strong>Date:</strong> {e.CancelledAt:dd MMM yyyy, hh:mm tt}</p>
          </div>

          <p style="color:#6b7280;font-size:14px;">
            If you paid online, a refund will be processed within 5-7 business days.
          </p>
          <a href="http://localhost:3000/products"
             style="display:inline-block;background:#2563eb;color:white;
                    padding:12px 24px;border-radius:8px;text-decoration:none;
                    font-weight:bold;margin-top:10px;">
            Shop Again
          </a>
        </div>
        {Footer()}
        """
    };

    // ── HTML Helpers ──────────────────────────────────────────────────────────
    private static string Header() => """
        <div style="font-family:Arial,sans-serif;max-width:600px;margin:0 auto;
                    background:#ffffff;border-radius:12px;overflow:hidden;
                    box-shadow:0 4px 6px rgba(0,0,0,0.1);">
          <div style="background:linear-gradient(135deg,#1e40af,#3b82f6);
                      padding:24px 30px;">
            <h1 style="color:white;margin:0;font-size:24px;">
              🛒 SmartCart
            </h1>
          </div>
        """;

    private static string Footer() => """
          <div style="background:#f9fafb;padding:20px 30px;
                      border-top:1px solid #e5e7eb;text-align:center;">
            <p style="color:#9ca3af;font-size:12px;margin:0;">
              © 2024 SmartCart. Built with .NET Core 8 Microservices.
            </p>
            <p style="color:#9ca3af;font-size:12px;margin:4px 0 0;">
              This is an automated email — please do not reply.
            </p>
          </div>
        </div>
        """;
}
