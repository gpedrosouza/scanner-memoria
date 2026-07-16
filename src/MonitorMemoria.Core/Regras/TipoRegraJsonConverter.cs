using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorMemoria.Core.Regras;

public sealed class TipoRegraJsonConverter : JsonConverter<TipoRegra>
{
    public override TipoRegra Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TipoRegraTexto.DeTexto(reader.GetString() ?? "");

    public override void Write(Utf8JsonWriter writer, TipoRegra value, JsonSerializerOptions options) =>
        writer.WriteStringValue(TipoRegraTexto.ParaTexto(value));
}
