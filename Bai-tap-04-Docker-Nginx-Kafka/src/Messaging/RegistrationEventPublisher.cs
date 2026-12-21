using System.Text.Json;
using Confluent.Kafka;

namespace EduHub.MiniApi.Messaging;

/// <summary>Event published after a registration has been saved (topic registration-created).</summary>
public record RegistrationCreated(
    int RegistrationId, int MemberId, string MemberEmail, int CourseId, string CourseTitle, DateTimeOffset OccurredAt);

public interface IRegistrationEventPublisher
{
    Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default);
}

public sealed class KafkaRegistrationEventPublisher : IRegistrationEventPublisher, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly string _topic;
    private readonly ILogger<KafkaRegistrationEventPublisher> _log;

    public KafkaRegistrationEventPublisher(IConfiguration config, ILogger<KafkaRegistrationEventPublisher> log)
    {
        _log = log;
        _topic = config["Kafka:Topic"] ?? "registration-created";
        var cfg = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = 5000,
        };
        _producer = new ProducerBuilder<string, string>(cfg).Build();
    }

    public async Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default)
    {
        var message = new Message<string, string>
        {
            Key = evt.MemberId.ToString(),
            Value = JsonSerializer.Serialize(evt, JsonSerializerOptions.Web),
        };
        var result = await _producer.ProduceAsync(_topic, message, ct);
        _log.LogInformation("Published registration {RegistrationId} to {TopicPartitionOffset}",
            evt.RegistrationId, result.TopicPartitionOffset);
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}
