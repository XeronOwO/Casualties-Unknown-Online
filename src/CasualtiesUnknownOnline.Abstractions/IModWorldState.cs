using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// Host-owned Mod data scoped to the active CUO world and captured by the
/// world's normal archive cut. It is distinct from <see cref="IModState"/>,
/// which is host-local configuration shared across worlds. Values use
/// <see cref="ModValue"/> and the Mod owns its schema and migration.
/// </summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModWorldState
{
	/// <summary>True only for a host Mod with <see cref="ModPermission.WriteGameState"/> while a CUO world is active.</summary>
	bool CanWrite { get; }

	/// <summary>The Mod-owned schema version for this world's data; defaults to 1.</summary>
	int SchemaVersion { get; }

	/// <summary>A snapshot of this Mod's world-level keys.</summary>
	IReadOnlyCollection<string> Keys { get; }

	/// <summary>The number of this Mod's world-level values.</summary>
	int Count { get; }

	/// <summary>Set the positive schema version used to interpret this world's values.</summary>
	bool TrySetSchemaVersion(int schemaVersion);

	/// <summary>Read one world-level value. Access is host-only and requires <see cref="ModPermission.WriteGameState"/>.</summary>
	bool TryGet(string key, out ModValue? value);

	/// <summary>Write one world-level value; it is included in the next successful world archive cut.</summary>
	bool TrySet(string key, ModValue value);

	/// <summary>Remove one world-level value.</summary>
	bool TryRemove(string key);

	/// <summary>Remove all world-level and item-level values while retaining the schema version.</summary>
	bool TryClear();

	/// <summary>Data keyed by the existing CUO item instance id; this is not a general world-entity identity.</summary>
	IModWorldItemData Items { get; }
}
