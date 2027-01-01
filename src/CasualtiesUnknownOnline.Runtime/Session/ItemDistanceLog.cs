using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>Log each actual correction. Only an unfinished settle needs a later outcome.</summary>
internal sealed class ItemDistanceLog(ILogger log)
{
	private readonly Dictionary<ulong, float> _remaining = [];

	internal void Settle(ulong id, float distance, float remaining)
	{
		_remaining[id] = remaining;
		log.LogInformation("[ItemPhysics] settle {Id} d={Dist:F3}, remaining {Remaining:F3}.", id, distance, remaining);
	}

	internal void Snap(ulong id, float distance)
	{
		End(id, "replaced by a moving sample");
		log.LogInformation("[ItemPhysics] snap {Id} d={Dist:F3}.", id, distance);
	}

	internal void End(ulong id, string reason)
	{
		if (_remaining.Remove(id, out var distance))
		{
			log.LogInformation("[ItemPhysics] settle {Id} ended ({Reason}), last remaining {Remaining:F3}.", id, reason, distance);
		}
	}

	internal void Reset(string reason)
	{
		foreach (var pair in _remaining)
		{
			log.LogInformation("[ItemPhysics] settle {Id} interrupted ({Reason}), last remaining {Remaining:F3}.",
				pair.Key, reason, pair.Value);
		}
		_remaining.Clear();
	}
}
