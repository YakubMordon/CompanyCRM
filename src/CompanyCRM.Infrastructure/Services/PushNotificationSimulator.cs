using System.Collections.Concurrent;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Infrastructure.Services;

public record SimulatedPushMessage(
    Guid EmployeeId,
    string DeviceId,
    PushPlatform Platform,
    string PushToken,
    string Title,
    string Body,
    string Category,
    DateTimeOffset SentAt
);

public class PushNotificationSimulator
{
    private readonly ConcurrentQueue<SimulatedPushMessage> _sentMessages = new();

    public void Record(SimulatedPushMessage message)
    {
        _sentMessages.Enqueue(message);
    }

    public IReadOnlyList<SimulatedPushMessage> GetAll() => _sentMessages.ToArray();

    public void Clear()
    {
        while (_sentMessages.TryDequeue(out _)) { }
    }
}
