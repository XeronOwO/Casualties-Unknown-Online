using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Exercise the cold codec paths once while the first world starts, without reading game state.</summary>
internal static class SaveArchivePreparation
{
	private static int _started;

	internal static void Start(ILogger log)
	{
		if (Interlocked.Exchange(ref _started, 1) != 0)
		{
			return;
		}

		_ = Task.Run(() =>
		{
			var elapsed = Stopwatch.StartNew();
			try
			{
				Prepare();
				log.LogDebug("Prepared archive JSON and ZIP codecs in {Elapsed} ms.", elapsed.ElapsedMilliseconds);
			}
			catch (Exception error)
			{
				log.LogWarning(error, "Archive preparation failed. The next save will initialize the codecs on demand.");
			}
		});
	}

	internal static void Prepare()
	{
		SaveArchiveJson.PrepareContracts(SaveArchiveJson.Options);
		// Type metadata alone leaves the first call into each collection writer on
		// the game thread. Use an empty checkpoint with no connection to the host.
		var run = new RunState(0, [], 0, 0, 0, false);
		var checkpoint = new GameCheckpoint(default, 0, [], Run: run);
		var payload = new WorldSnapshotPayload(checkpoint, [new SavedCharacter("empty", new CharacterDataMsg())],
			string.Empty, string.Empty, string.Empty, Kind: WorldCutKind.MidRun, ModWorldState: [], SessionCheatGrants: []);
		var encoder = new WorldSnapshotEncoder(NullLogger<WorldSnapshotEncoder>.Instance);
		encoder.Encode(payload);

		using var buffer = new MemoryStream();
		SaveArchiveZip.PrepareCodec(buffer);
	}
}
