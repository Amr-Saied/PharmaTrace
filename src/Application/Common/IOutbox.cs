namespace PharmaTrace.Application.Common;

/// <summary>Messages for a RabbitMQ queue. They are saved with the next save, and sent after it.</summary>
public interface IOutbox
{
    void Add<T>(string queue, T message);
}
