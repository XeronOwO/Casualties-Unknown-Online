using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>A released virtual key still answers the game. Its held value tells us whether it is down.</summary>
internal static class StagedKey
{
	internal static bool Matches(JsonElement? response, bool down) =>
		response is { ValueKind: JsonValueKind.Object } result
		&& result.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True
		&& result.TryGetProperty("answered", out var answered) && answered.ValueKind == JsonValueKind.True
		&& result.TryGetProperty("held", out var held) && held.ValueKind == (down ? JsonValueKind.True : JsonValueKind.False);
}
