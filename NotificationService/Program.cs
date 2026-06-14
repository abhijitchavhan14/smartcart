using Serilog;
using NotificationService.Consumers;
using NotificationService.Services;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/notificationservice-.txt", rollingInterval: RollingInterval.Day)
    .Enrich.FromLogContext()
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddSingleton<IRabbitMQConnection,   RabbitMQConnection>();
builder.Services.AddScoped<IEmailService,            EmailService>();
builder.Services.AddScoped<IEmailTemplateService,    EmailTemplateService>();

// ── RabbitMQ Consumers — each runs as background service ─────────────────────
builder.Services.AddHostedService<OrderPlacedConsumer>();
builder.Services.AddHostedService<PaymentConsumer>();
builder.Services.AddHostedService<OrderShippedConsumer>();

// ── Health check ──────────────────────────────────────────────────────────────
builder.Services.AddHealthChecks();
builder.Services.AddControllers();

var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();
app.MapHealthChecks("/health");

Log.Information("NotificationService starting on port 5005...");
Log.Information("Consumers: OrderPlaced | PaymentSucceeded | PaymentFailed | OrderShipped");

app.Run();
