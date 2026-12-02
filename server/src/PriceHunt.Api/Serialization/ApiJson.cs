using System.Text.Json;
using System.Text.Json.Serialization;

namespace PriceHunt.Api.Serialization;

internal static class ApiJson
{
    /// <summary>
    /// One wire format for REST and for SignalR: camelCase property names and enums as camelCase strings.
    /// </summary>
    public static void Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    }
}
