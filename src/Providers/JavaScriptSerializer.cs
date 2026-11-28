#if NET8_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace System.Web.Script.Serialization
{
    // The provider parsers consume dictionaries and untyped arrays, alongside typed DTOs.
    internal sealed class JavaScriptSerializer
    {
        internal int MaxJsonLength { get; set; } = int.MaxValue;
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions {
            IncludeFields = true, PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new UntypedValue() }
        };
        public string Serialize(object value) => JsonSerializer.Serialize(value, Options);
        public T ConvertToType<T>(object value) => Deserialize<T>(Serialize(value));
        public T Deserialize<T>(string value)
        {
            if (value.Length > MaxJsonLength) throw new ArgumentException("JSON 太长。");
            try { return JsonSerializer.Deserialize<T>(value, Options); }
            catch (JsonException e) { throw new ArgumentException("无效 JSON。", e); }
        }

        sealed class UntypedValue : JsonConverter<object>
        {
            public override object Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                using var document = JsonDocument.ParseValue(ref reader);
                return ConvertValue(document.RootElement);
            }
            static object ConvertValue(JsonElement value) => value.ValueKind switch {
                JsonValueKind.Object => value.EnumerateObject().GroupBy(p => p.Name).ToDictionary(g => g.Key, g => ConvertValue(g.Last().Value)),
                JsonValueKind.Array => value.EnumerateArray().Select(ConvertValue).ToArray(),
                JsonValueKind.True => true, JsonValueKind.False => false,
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number when value.TryGetInt32(out int i) => i,
                JsonValueKind.Number when value.TryGetInt64(out long n) => n,
                JsonValueKind.Number => value.GetDouble(), _ => null
            };
            public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
            {
                if (value.GetType() == typeof(object)) { writer.WriteStartObject(); writer.WriteEndObject(); }
                else JsonSerializer.Serialize(writer, value, value.GetType(), options);
            }
        }
    }
}
#endif
