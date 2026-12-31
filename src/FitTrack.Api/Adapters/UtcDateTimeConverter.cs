using System.Text.Json;
using System.Text.Json.Serialization;

namespace FitTrack.Api.Adapters;

/// <summary>Las fechas entran con cualquier desfase horario y se tratan en UTC. Sin desfase no se sabe qué hora es: se rechazan.</summary>
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TryGetDateTime(out var value) && value.Kind != DateTimeKind.Unspecified
            ? value.ToUniversalTime()
            : throw new JsonException("La fecha debe indicar su zona horaria.");

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
