using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CasualtiesUnknownOnline.Runtime.Persistence;

namespace CasualtiesUnknownOnline.Acceptance;

/// <summary>Create a separate Continue target using a real two-player layer-end backup from this run.</summary>
public static class PositionlessContinueFixture
{
	public static string Prepare(WorldRepository repository, string worldId, string backup)
	{
		var root = Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0 || string.IsNullOrWhiteSpace(root)
			|| !string.Equals(Path.GetFullPath(root), Path.GetFullPath(repository.Root), StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("The positionless copy requires an isolated acceptance save root.");
		}

		return Copy(repository, worldId, backup);
	}

	internal static string Copy(WorldRepository repository, string worldId, string backup)
	{
		var source = repository.ListBackups(worldId).Single(entry => entry.FileName == backup && entry.Kind == WorldCutKind.LayerEnd);
		var options = new WorldLoadOptions { RepairMode = false, VerifyChecksums = true };
		var loaded = repository.LoadBackup(worldId, source, options);
		var cut = loaded.Content ?? throw new InvalidDataException(loaded.Summary);
		var manifest = cut.Manifest;
		if (manifest.WorldId != worldId || manifest.Kind != WorldCutKind.LayerEnd || manifest.LayerIndex != 9)
		{
			throw new InvalidDataException("Expected the source world's layer-end cut for depth 9.");
		}

		var payload = new List<SavePayloadFile>();
		var owners = new HashSet<ulong>();
		foreach (var file in cut.Files)
		{
			var bytes = file.Bytes;
			if (file.Path.StartsWith("characters/", StringComparison.Ordinal) && file.Path.EndsWith(".json", StringComparison.Ordinal))
			{
				// Unity and the bundled JSON library resolve different ReadOnlySpan types.
				// Match the archive reader's stream boundary on the actual game runtime.
				using var input = new MemoryStream(bytes, writable: false);
				var record = JsonNode.Parse(input) ?? throw new InvalidDataException("Missing character data.");
				var character = record is JsonArray array ? array.Single()?.AsObject() : record.AsObject();
				if (character == null || !character.ContainsKey("position") || character["ownerPeerId"] == null
					|| !owners.Add(character["ownerPeerId"]!.GetValue<ulong>()))
				{
					throw new InvalidDataException("Expected one position field per distinct player.");
				}

				character["position"] = null;
				using var output = new MemoryStream();
				using (var writer = new Utf8JsonWriter(output))
				{
					record.WriteTo(writer);
				}
				bytes = output.ToArray();
			}

			payload.Add(new SavePayloadFile(file.Path, bytes));
		}

		if (owners.Count != 2 || !owners.Contains(1) || owners.Contains(0))
		{
			throw new InvalidDataException("The cut must contain the direct host and one guest.");
		}

		var target = repository.CreateWorld("Positionless Continue");
		if (!target.Success)
		{
			throw new IOException(target.Failure);
		}

		var write = repository.WriteSnapshot(target.WorldId, new SaveWorldRequest
		{
			WorldId = target.WorldId,
			Kind = manifest.Kind,
			Payload = payload,
			SavedAtUtc = DateTime.UtcNow,
			Meta = new SaveManifestMeta
			{
				GameBuild = manifest.GameBuild,
				CuoBuild = manifest.CuoBuild,
				ProtocolVersion = manifest.ProtocolVersion,
				ContentFingerprint = manifest.ContentFingerprint,
				RunEpoch = manifest.RunEpoch,
				GlobalRevision = manifest.GlobalRevision,
				LayerIndex = manifest.LayerIndex,
				BiomeDepth = manifest.BiomeDepth,
				PlayerCount = owners.Count,
				CutPhase = manifest.CutPhase,
				SaveReason = manifest.SaveReason,
			},
		});
		if (!write.Success || !repository.SetLastOpenedWorld(target.WorldId))
		{
			throw new IOException("Could not commit and select the positionless copy: " + write.Detail);
		}

		return target.WorldId;
	}
}
