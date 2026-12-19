namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>One independently salvageable Mod world-state row in the save archive.</summary>
public sealed class SaveModWorldStateRow
{
	/// <summary>Archive row shape, separate from the Mod's own schema version.</summary>
	public int SchemaVersion { get; set; } = 1;

	public string ModId { get; set; } = "";

	public string ModVersion { get; set; } = "";

	public int ModSchemaVersion { get; set; } = 1;

	/// <summary>One of metadata, world or item.</summary>
	public string Scope { get; set; } = "";

	public ulong ItemInstanceId { get; set; }

	public string Key { get; set; } = "";

	/// <summary>The Runtime's canonical ModValue encoding; Mods never see this representation.</summary>
	public byte[] Value { get; set; } = [];
}
