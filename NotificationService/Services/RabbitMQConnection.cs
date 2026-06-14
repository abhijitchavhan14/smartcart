using RabbitMQ.Client;

namespace NotificationService.Services;

public interface IRabbitMQConnection : IDisposable
{
    IConnection Connection { get; }
    IModel CreateChannel();
    bool IsConnected { get; }
}

public class RabbitMQConnection : IRabbitMQConnection
{
    private readonly IConfiguration _config;
    private readonly ILogger<RabbitMQConnection> _logger;
    private IConnection? _connection;
    private readonly object _lock = new();

    public RabbitMQConnection(IConfiguration config, ILogger<RabbitMQConnection> logger)
    {
        _config = config;
        _logger = logger;
        Connect();
    }

    public IConnection Connection => _connection!;
    public bool IsConnected => _connection?.IsOpen ?? false;

    public IModel CreateChannel()
    {
        if (!IsConnected) Connect();
        return _connection!.CreateModel();
    }

    private void Connect()
    {
        lock (_lock)
        {
            var factory = new ConnectionFactory
            {
                HostName = _config["RabbitMQ:Host"]     ?? "localhost",
                Port     = int.Parse(_config["RabbitMQ:Port"] ?? "5672"),
                UserName = _config["RabbitMQ:Username"] ?? "guest",
                Password = _config["RabbitMQ:Password"] ?? "guest",
                DispatchConsumersAsync = true // required for async consumers
            };

            try
            {
                _connection = factory.CreateConnection("SmartCart.NotificationService");
                _logger.LogInformation("RabbitMQ connected successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to connect to RabbitMQ.");
                throw;
            }
        }
    }

    public void Dispose()
    {
        _connection?.Close();
        _connection?.Dispose();
    }
}
