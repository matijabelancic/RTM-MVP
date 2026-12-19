using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Rtm.Infrastructure.Persistence;

/// <summary>
/// Maps a value-object graph (table layout, field list, data type...) to a PostgreSQL jsonb column.
/// The comparer works on the serialized form, so in-place mutations are detected too.
/// </summary>
internal static class JsonbConversion
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static PropertyBuilder<T> HasJsonb<T>(this PropertyBuilder<T> builder)
        where T : class
    {
        var converter = new ValueConverter<T, string>(
            v => JsonSerializer.Serialize(v, Options),
            s => JsonSerializer.Deserialize<T>(s, Options)!);

        var comparer = new ValueComparer<T>(
            (a, b) => Serialize(a) == Serialize(b),
            v => Serialize(v).GetHashCode(StringComparison.Ordinal),
            v => JsonSerializer.Deserialize<T>(Serialize(v), Options)!);

        builder.HasConversion(converter, comparer).HasColumnType("jsonb");
        return builder;
    }

    private static string Serialize<T>(T? value) => value is null ? "null" : JsonSerializer.Serialize(value, Options);
}
