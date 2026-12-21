using System.Text.Json;
using Confluent.Kafka;
using Npgsql;

namespace EduHub.EmailWorker;

public sealed class EmailWorker(IConfiguration config, NpgsqlDataSource db, ILogger<EmailWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var topic = config["Kafka:Topic"] ?? "registration-created";
        var cfg = new ConsumerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = config["Kafka:GroupId"] ?? "email-service",
            EnableAutoCommit = false,
            AutoOffsetReset = AutoOffsetReset.Earliest,
        };

        using var consumer = new ConsumerBuilder<string, string>(cfg).Build();
        consumer.Subscribe(topic);
        log.LogInformation("Worker started: group {GroupId}, topic {Topic}", cfg.GroupId, topic);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string> result;
                try
                {
                    result = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException ex)
                {
                    log.LogWarning("Consume error: {Reason}", ex.Error.Reason);
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                    continue;
                }

                var evt = JsonSerializer.Deserialize<RegistrationCreated>(result.Message.Value, JsonSerializerOptions.Web);
                if (evt is null)
                {
                    log.LogWarning("Skipping unreadable message at {Offset}", result.TopicPartitionOffset);
                    consumer.Commit(result);
                    continue;
                }

                await HandleAsync(evt, result.TopicPartitionOffset, stoppingToken);
                consumer.Commit(result);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            consumer.Close();
        }
    }

    private async Task HandleAsync(RegistrationCreated evt, TopicPartitionOffset at, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using var claim = new NpgsqlCommand(
            "INSERT INTO email_log (registration_id) VALUES (@id) ON CONFLICT (registration_id) DO NOTHING",
            conn, tx);
        claim.Parameters.AddWithValue("id", evt.RegistrationId);
        if (await claim.ExecuteNonQueryAsync(ct) == 0)
        {
            log.LogInformation("Bỏ qua sự kiện trùng: registrationId={RegistrationId} đã gửi email ({Offset})",
                evt.RegistrationId, at);
            return;
        }

        log.LogInformation(
            "Gửi email xác nhận: registrationId={RegistrationId} tới {Email}, khoá \"{CourseTitle}\" ({Offset})",
            evt.RegistrationId, evt.MemberEmail, evt.CourseTitle, at);

        await tx.CommitAsync(ct);
    }
}
