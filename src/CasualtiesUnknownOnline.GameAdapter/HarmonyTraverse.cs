using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Reflection-ish access to game internals without hardcoding visible signatures:
/// PreRunScript.runSettings (private instance), WorldGeneration.runSettings
/// (static) and the world-generation-in-progress flag.
/// </summary>
internal static class HarmonyTraverse
{
	private static readonly AccessTools.FieldRef<WorldGeneration, bool> InstantiatingWorld =
		AccessTools.FieldRefAccess<WorldGeneration, bool>("instantiatingWorld");

	private static readonly AccessTools.FieldRef<PreRunScript, bool> StartedLoading =
		AccessTools.FieldRefAccess<PreRunScript, bool>("startedLoading");

	internal static bool HasStartedLoading(PreRunScript menu) => StartedLoading(menu);

	public static Dictionary<string, object>? ReadRunSettings()
	{
		var worldGen = Traverse.Create(typeof(WorldGeneration)).Field("runSettings");
		if (worldGen.FieldExists() && worldGen.GetValue() is Dictionary<string, object> fromWorld)
		{
			return fromWorld;
		}

		return ReadPreRunRunSettings();
	}

	/// <summary>
	/// The menu's run settings — PreRunScript only (WorldGeneration.runSettings
	/// is assigned inside StartRun, after our entry hook). Correct at the
	/// run-start entry; the WorldGeneration field is the layer-switch source
	/// (<see cref="ReadRunSettings"/>).
	///
	/// The field is an INSTANCE member (PreRunScript.cs:429) — it must be
	/// traversed through the singleton. Traverse.Create(Type) reaches static
	/// members only, and FieldExists()/GetValue() on an instance field with no
	/// target silently fails (GetValue returns null), which made the captured
	/// run settings always null — the guest generated with its own default
	/// preset while the host played e.g. paradise (divergent worlds).
	/// </summary>
	public static Dictionary<string, object>? ReadPreRunRunSettings()
	{
		if (PreRunScript.instance == null) // Unity object — ==
		{
			return null;
		}

		var preRun = Traverse.Create(PreRunScript.instance).Field("runSettings");
		return preRun.FieldExists() && preRun.GetValue() is Dictionary<string, object> settings ? settings : null;
	}

	public static bool WriteRunSettings(Dictionary<string, object> settings)
	{
		var worldGen = Traverse.Create(typeof(WorldGeneration)).Field("runSettings");
		if (!worldGen.FieldExists())
		{
			return false;
		}

		worldGen.SetValue(settings);
		return true;
	}

	public static bool IsGenerating()
	{
		var world = WorldGeneration.world;
		if (world == null) // Unity object — == (is null misses destroyed)
		{
			return false;
		}

		// Read both flags live. generatingWorld alone is false during chunk
		// instantiation, when a caller must not query the half-built scene.
		return world.generatingWorld || InstantiatingWorld(world);
	}

	/// <summary>
	/// A layer regeneration is under way — <c>WorldGeneration.doingRegen</c>
	/// (WorldGeneration.cs:1042-1064), which is set for the whole transition
	/// INCLUDING the fade that runs before <c>generatingWorld</c> turns true and
	/// cleared once the old scene is cleared. The native end-of-layer entry guards
	/// on this field together with <see cref="IsGenerating"/> and the public
	/// <c>worldExists</c>; its fourth clause — the local body standing at the
	/// layer's bottom — is deliberately not part of this read, because that clause
	/// ties the choice to the body that made it.
	/// </summary>
	public static bool IsRegenerating()
	{
		if (WorldGeneration.world == null) // Unity object — ==
		{
			return false;
		}

		var regen = Traverse.Create(WorldGeneration.world).Field("doingRegen");
		return regen.FieldExists() && regen.GetValue<bool>();
	}

	/// <summary>
	/// The game's own "in world" expression, shared by every seam that must act
	/// only inside a live, finished world: the camera exists, the world exists (no
	/// scene reload in flight), and generation is not running.
	/// </summary>
	public static bool HasLiveWorld =>
		PlayerCamera.main != null && WorldGeneration.world != null && !IsGenerating(); // Unity objects — ==

	/// <summary>
	/// A world scene exists — the "a remote world item has somewhere to live"
	/// expression. Deliberately weaker than <see cref="HasLiveWorld"/>: the host
	/// must keep materializing guest-reported items while its own generation runs
	/// (for that copy the host is the only side that will ever create it), while
	/// the guest refuses the generation race separately.
	/// </summary>
	public static bool HasWorld => WorldGeneration.world != null; // Unity object — ==

	/// <summary>
	/// World-instance field access. The four world-defining fields were verified
	/// in the decompiled source (WorldGeneration.cs): totalTraveled (4162),
	/// biomeDepth (4165), biomeOverride (4237, OverrideSceneType enum). LoadedRun
	/// has no backing field (PreRunScript.LoadRun is the save flow — Phase 3
	/// saves scope), so it stays unset on the wire.
	/// </summary>
	private static Traverse? FieldOfWorld(string name)
	{
		if (WorldGeneration.world == null) // Unity object — ==
		{
			return null;
		}

		var field = Traverse.Create(WorldGeneration.world).Field(name);
		return field.FieldExists() ? field : null;
	}

	/// <summary>The world block table (private field, WorldGeneration.cs:4088).</summary>
	public static ushort[,]? ReadWorldBlocks(WorldGeneration world)
	{
		var field = Traverse.Create(world).Field("worldBlocks");
		return field.FieldExists() ? field.GetValue<ushort[,]>() : null;
	}

	/// <summary>The world-generation loading screen (WorldGeneration.cs:4168) — kept visible while the start gate holds a guest, so the wait reads as "still loading" instead of a black screen.</summary>
	public static GameObject? ReadLoadingObject()
	{
		if (WorldGeneration.world == null) // Unity object — ==
		{
			return null;
		}

		var field = Traverse.Create(WorldGeneration.world).Field("loadingObject");
		return field.FieldExists() ? field.GetValue<GameObject>() : null;
	}

	/// <summary>True while the generation loading screen is up — generation in progress or just finished (the finish fade, WorldGeneration.cs:3620, fires while it is still visible).</summary>
	public static bool IsLoadingVisible()
	{
		var loading = ReadLoadingObject();
		return loading != null && loading.activeSelf; // Unity object — ==
	}

	/// <summary>The loading-screen jitter figures (WorldGeneration.cs:4243) — the game only animates them while generatingWorld is true (WorldGeneration.cs:943-947), so the start-gate wait mirrors that jitter to keep the kept screen alive.</summary>
	public static RectTransform[]? ReadGenRects()
	{
		var field = Traverse.Create(WorldGeneration.world).Field("genRects");
		return field.FieldExists() ? field.GetValue<RectTransform[]>() : null;
	}

	public static int ReadBiomeOverride() => Convert.ToInt32(FieldOfWorld("biomeOverride")?.GetValue());

	public static void WriteBiomeOverride(int value) =>
		FieldOfWorld("biomeOverride")?.SetValue(Enum.ToObject(typeof(WorldGeneration.OverrideSceneType), value));

	public static int ReadBiomeDepth() => FieldOfWorld("biomeDepth")?.GetValue<int>() ?? 0;

	public static void WriteBiomeDepth(int value) => FieldOfWorld("biomeDepth")?.SetValue(value);

	public static int ReadTotalTraveled() => FieldOfWorld("totalTraveled")?.GetValue<int>() ?? 0;

	public static void WriteTotalTraveled(int value) => FieldOfWorld("totalTraveled")?.SetValue(value);

	/// <summary>
	/// The game's own <c>debugStartDepth</c> (WorldGeneration.cs:4258) — the third clause of the
	/// game's first-layer test (<c>WorldGeneration.cs:1891</c>), which the starting supplies'
	/// coverage mirrors. Game code never writes the field (three read sites, no writer), so this
	/// reads whatever the scene serialized; a world with no live instance yet reads 0, the game's
	/// own default. Read-only on purpose: see <c>StartingSupplyPolicy.NativeGrantCovers</c> for why
	/// it is not carried to the peers either.
	/// </summary>
	public static int ReadDebugStartDepth() => FieldOfWorld("debugStartDepth")?.GetValue<int>() ?? 0;
}
