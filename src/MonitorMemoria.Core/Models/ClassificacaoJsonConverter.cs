using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorMemoria.Core.Models;

public sealed class ClassificacaoJsonConverter : JsonConverter<Classificacao>
{
    public override Classificacao Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        try
        {
            return ClassificacaoTexto.DeTexto(reader.GetString() ?? "");
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new JsonException(ex.Message);
        }
    }

    public override void Write(Utf8JsonWriter writer, Classificacao value, JsonSerializerOptions options) =>
        writer.WriteStringValue(ClassificacaoTexto.ParaTexto(value));
}
