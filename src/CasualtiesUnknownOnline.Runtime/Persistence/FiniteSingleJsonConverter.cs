using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Reject overflow at the archive row boundary on both Mono and CoreCLR.</summary>
internal sealed class FiniteSingleJsonConverter : JsonConverter<float>
{
	public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		var value = reader.GetSingle();
		return float.IsFinite(value) ? value : throw new JsonException("A saved number is outside the finite Single range.");
	}

	public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}
