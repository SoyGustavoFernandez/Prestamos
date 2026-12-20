using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prestamos.Api.Infrastructure;

/// <summary>`datetime` del contrato: ISO 8601 en UTC con sufijo Z (p. ej. 2026-12-20T15:04:05Z).</summary>
internal sealed class FechaHoraUtcConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        DateTimeOffset.Parse(reader.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture));
}
