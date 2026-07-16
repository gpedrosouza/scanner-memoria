using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorMemoria.Dados;

public sealed class OrigemDecisaoJsonConverter : JsonConverter<OrigemDecisao>
{
    public override OrigemDecisao Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        OrigemDecisaoTexto.DeTexto(reader.GetString() ?? "");

    public override void Write(Utf8JsonWriter writer, OrigemDecisao value, JsonSerializerOptions options) =>
        writer.WriteStringValue(OrigemDecisaoTexto.ParaTexto(value));
}
