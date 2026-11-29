using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>Bridges the frame-end capture and the first settled frame of a continued layer.</summary>
public sealed class EnemyRosterPersistence(WorldRestoreAudit audit)
{
	private IReadOnlyList<EnemyEntity>? _live;
	private RestoreRoster? _pending;
	private RestoreRoster? _entering;
	private readonly Dictionary<EntityId, SaveEnemyPlacement> _unplaced = [];

	internal sealed record RestoreEntry(EnemyState State, SaveEnemyPlacement Placement);
	internal sealed record RestoreRoster(ulong Sequence, IReadOnlyList<RestoreEntry> Entries);

	internal bool IsPending => _pending is not null;
	internal bool IsEntering => _entering is not null;
	internal bool IsUnplaced(EntityId id) => _unplaced.ContainsKey(id);

	internal void Publish(IReadOnlyList<EnemyEntity> live) => _live = live;
	internal void InvalidateCapture() => _live = null;

	internal IReadOnlyDictionary<EntityId, SaveEnemyPlacement>? Capture(EnemyStateTable? table)
	{
		if (_live is null || _live.Count + _unplaced.Count != (table?.Enemies.Count ?? 0))
		{
			return null;
		}

		var placements = _live.ToDictionary(
			e => new EntityId(e.EntityId.Epoch, e.EntityId.Counter, e.EntityId.Generation),
			e => new SaveEnemyPlacement(e.SpawnPosition.ToNetVector2Msg(), e.Position.ToNetVector2Msg(), e.Rotation));
		foreach (var entry in _unplaced)
		{
			placements.Add(entry.Key, entry.Value);
		}

		return (table?.Enemies ?? []).All(e => placements.TryGetValue(e.EntityId, out var p) && p.IsUsable)
			? placements
			: null;
	}

	internal static GameCheckpoint Prepare(GameCheckpoint checkpoint, WorldCutKind kind, IReadOnlyDictionary<EntityId, SaveEnemyPlacement>? placements) =>
		kind != WorldCutKind.LayerEnd && placements is null && checkpoint.Enemies is { } table
			? checkpoint with { Enemies = table.WithoutLiveEnemies() }
			: checkpoint;

	internal void Stage(GameCheckpoint checkpoint, WorldCutKind kind, IReadOnlyDictionary<EntityId, SaveEnemyPlacement>? placements, ulong sequence)
	{
		Cancel();
		if (kind != WorldCutKind.LayerEnd && placements is not null)
		{
			_pending = new(sequence, [.. (checkpoint.Enemies?.Enemies ?? []).Select(e => new RestoreEntry(e, placements[e.EntityId]))]);
		}
	}

	internal void BeginGeneration()
	{
		if (_entering is { } previous)
		{
			audit.LiveWriteAbandoned(WorldRestoreHalf.Enemies, previous.Sequence, "another generation superseded the pending enemy roster");
		}

		_entering = _pending;
		_pending = null;
		_unplaced.Clear();
		InvalidateCapture();
	}

	internal RestoreRoster? TakeEntering()
	{
		var entering = _entering;
		_entering = null;
		return entering;
	}

	internal void RecordUnplaced(RestoreEntry entry) => _unplaced[entry.State.EntityId] = entry.Placement;

	internal void Complete(RestoreRoster roster, IReadOnlyList<string> refused) => audit.LiveWriteFinished(
		WorldRestoreHalf.Enemies, roster.Sequence, refused.Count == 0, refused,
		$"restored {roster.Entries.Count - refused.Count}/{roster.Entries.Count} saved enemy bodies");

	internal void Cancel()
	{
		if ((_entering ?? _pending) is { } roster)
		{
			audit.LiveWriteAbandoned(WorldRestoreHalf.Enemies, roster.Sequence, "the continued layer never reached enemy roster restoration");
		}

		_pending = null;
		_entering = null;
	}
}
