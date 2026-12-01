namespace CashFlow.BuildingBlocks.Infrastructure.Messaging;

// Opções comuns de conexão; cada serviço herda e acrescenta as suas (exchange, fila etc.).
public class RabbitMqConnectionOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string UserName { get; set; } = "cashflow";

    public string Password { get; set; } = string.Empty;

    public bool UseTls { get; set; }

    public string ClientProvidedName { get; set; } = "cashflow";
}
