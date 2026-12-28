using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// The framework-built description of a discovered mod — a read-only value
/// object derived from its <see cref="CuoModAttribute"/> (the attribute is the
/// single declared source; the manifest is what the framework and the
/// handshake actually carry). Mods never construct this themselves.
/// </summary>
public sealed class ModManifest(string id, string displayName, string version, NetworkMode networkMode, string? description,
	ModPermission permissions = ModPermission.None, IReadOnlyList<string>? dependencies = null, string? @namespace = null,
	string? nativeBinding = null, string? url = null, string? icon = null)
{
	public string Id { get; } = id;

	public string DisplayName { get; } = displayName;

	/// <summary>SemVer version — discovery validates it; state-bearing handshakes compare it by precedence.</summary>
	public string Version { get; } = version;

	public NetworkMode NetworkMode { get; } = networkMode;

	/// <summary>The capabilities the mod declared (nothing is implicit).</summary>
	public ModPermission Permissions { get; } = permissions;

	/// <summary>The mod ids this mod depends on — an owned copy, never the attribute array.</summary>
	public IReadOnlyList<string> Dependencies { get; } = dependencies is null ? [] : [.. dependencies];

	public string? Description { get; } = description;

	/// <summary>
	/// The mod's declared content-id namespace, or null when it registered no
	/// content vocabulary. Discovery guarantees it is a valid namespace, is not
	/// the built-in one, and is unique across loaded mods.
	/// </summary>
	public string? Namespace { get; } = @namespace;

	/// <summary>
	/// The mod's declared native binding — the game's own code it patches, or
	/// null when it declared none. A declared fact, never a promise and never a
	/// grant: discovery normalizes a blank (empty or whitespace-only) declaration to null and
	/// rejects nothing for it, and a host may only report or compare it
	/// (the tiers section of <c>docs/en/reference/modification-policy.md</c>).
	/// </summary>
	public string? NativeBinding { get; } = nativeBinding;

	/// <summary>Optional HTTP or HTTPS address for the mod page.</summary>
	public string? Url { get; } = url;

	/// <summary>Optional manifest resource name of an embedded PNG in the declaring assembly.</summary>
	public string? Icon { get; } = icon;
}
