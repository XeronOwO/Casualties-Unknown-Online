using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>
/// The one JSON contract for the world archive (docs/architecture/save-archive-format.md
/// §3): UTF-8 without BOM, indented, camelCase names exactly as the document writes
/// them, cut kinds in the format's kebab-case spelling, non-ASCII left readable.
/// Floats round-trip because System.Text.Json emits the shortest round-trippable
/// form. Overflowing literals must also fail when the host parses them as infinity.
/// </summary>
internal static class SaveArchiveJson
{
	/// <summary>The serializer settings every archive DTO is read and written with.</summary>
	internal static readonly JsonSerializerOptions Options = CreateOptions();

	private static int _preparationStarted;

	// Let world generation overlap the first reflection pass. The worker sees only
	// immutable serializer settings and types. No world, live DTO or write belongs
	// here and an immediate save still uses the regular synchronous transaction.
	internal static void PrepareForFirstSave(ILogger log)
	{
		if (Interlocked.Exchange(ref _preparationStarted, 1) != 0)
		{
			return;
		}
		_ = Task.Run(() =>
		{
			var elapsed = Stopwatch.StartNew();
			try
			{
				PrepareContracts(Options);
				log.LogDebug("Prepared archive JSON contracts in {Elapsed} ms.", elapsed.ElapsedMilliseconds);
			}
			catch (Exception error)
			{
				log.LogWarning(error, "Archive contract preparation failed. The save will resolve contracts on demand.");
			}
		});
	}

	internal static void PrepareContracts(JsonSerializerOptions options)
	{
		// Match the collection types supplied to Json<T> in WorldSnapshotEncoder.
		Type[] roots = [typeof(List<SaveRunRow>), typeof(List<WirePlayerState>), typeof(List<WireItem>),
			typeof(List<SaveWorldEntityRow>), typeof(List<SaveEnemyRow>), typeof(List<WireFluidRegionState>),
			typeof(List<SaveWorldBlockRow>), typeof(List<SaveWorldTransientRow>), typeof(IReadOnlyList<SaveModWorldStateRow>),
			typeof(SaveCheatPermissionsRow[]), typeof(CharacterDataMsg), typeof(JsonObject[]), typeof(SaveManifest)];
		foreach (var type in roots)
		{
			options.GetTypeInfo(type);
		}
	}

	private static JsonSerializerOptions CreateOptions()
	{
		var options = new JsonSerializerOptions
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			PropertyNameCaseInsensitive = false,
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
			// An OPTIONAL archive member that is not recorded is written as ABSENT, never as an
			// explicit null. That matters for a member whose ABSENCE the reader distinguishes
			// from a recorded value — today exactly one: run.json's native-run-fields
			// `layerTimeSpent` (a layer-end cut and an archive written before the value
			// existed both record none, and a written null would make the two
			// indistinguishable in the file itself). The typed-row unions
			// (`SaveRunRow.Run`/`.NativeRunFields`, `SaveWorldBlockRow.*`, `SaveEnemyRow.*`,
			// `SaveWorldEntityRow.*`, `SaveWorldTransientRow.*`) also lose their explicit null
			// payloads here; each of those is already gated by `CarriesItsOwnPayload` or
			// tolerates a missing property, so the omission is a shape change in the file and
			// not a reader contract change.
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		};
		options.Converters.Add(new WorldCutKindJsonConverter());
		options.Converters.Add(new FiniteSingleJsonConverter());
		options.MakeReadOnly(populateMissingResolver: true);
		return options;
	}

	/// <summary>Write each row once and finish the archive file with a single LF.</summary>
	internal static byte[] Serialize<T>(T value)
	{
		var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Options);
		Array.Resize(ref bytes, bytes.Length + 1);
		bytes[^1] = (byte)'\n';
		return bytes;
	}

	/// <summary>Deserializes UTF-8 bytes. Throws <see cref="JsonException"/> when the text is not valid for the target.</summary>
	internal static T? Deserialize<T>(byte[] utf8)
	{
		// On Unity Mono the JSON package's System.Memory types and the game's
		// mscorlib spans have different identities. Stream is common to both.
		using var stream = new MemoryStream(utf8, writable: false);
		return JsonSerializer.Deserialize<T>(stream, Options);
	}

	internal static JsonDocument Parse(byte[] utf8)
	{
		using var stream = new MemoryStream(utf8, writable: false);
		return JsonDocument.Parse(stream);
	}

	/// <summary>
	/// True = the object carries every named property. A DTO with defaults cannot
	/// tell "absent" from "default", so the manifest gate checks presence on the raw
	/// JSON instead of trusting the deserialized object.
	/// </summary>
	internal static bool HasProperties(byte[] utf8, params string[] names)
	{
		using var document = Parse(utf8);
		if (document.RootElement.ValueKind != JsonValueKind.Object)
		{
			return false;
		}

		foreach (var name in names)
		{
			if (!document.RootElement.TryGetProperty(name, out _))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>Writes <paramref name="value"/> to <paramref name="path"/>, creating the directory and flushing to disk.</summary>
	internal static void WriteFile<T>(string path, T value) => WriteBytes(path, Serialize(value));

	internal static void WriteBytes(string path, byte[] bytes)
	{
		var directory = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}

		using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
		stream.Write(bytes, 0, bytes.Length);
		stream.Flush(flushToDisk: true);
	}
}
