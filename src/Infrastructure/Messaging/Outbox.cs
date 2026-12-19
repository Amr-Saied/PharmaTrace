using System.Text.Json;
using System.Text.Json.Serialization;
using PharmaTrace.Application.Common;
using PharmaTrace.Domain.Common;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Infrastructure.Messaging;

internal sealed class Outbox(PharmaTraceDbContext db, TimeProvider time) : IOutbox
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Add<T>(string queue, T message) => db.OutboxMessages.Add(new OutboxMessage(
        Guid.CreateVersion7(), queue, JsonSerializer.Serialize(message, Json), time.GetUtcNow()));
}
