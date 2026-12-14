using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Whether a body that just appeared in the world is a NEW player — the world has no
/// character for it — and if so what the run's <c>startingsupplies</c> setting hands
/// it (S4.3). Pure: the world baseline and the body's entry state come in as data, the
/// decision and the item/slot plan come out, so every branch the live game can reach is
/// verifiable without a Unity scene.
///
/// The game supplies the first layer. A new player joining later gets the same items
/// at the same slots. A restored character keeps the inventory from the save.
/// </summary>
internal static class StartingSupplyPolicy
{
	/// <summary>The run setting the game reads at <c>WorldGeneration.cs:2576</c>.</summary>
	internal const string SettingName = "startingsupplies";

	/// <summary>The game's own words for the setting's values (<c>RunSettings.cs:53</c>), in value order.</summary>
	private static readonly string[] SettingNames = ["none", "light", "full"];

	/// <summary>
	/// Why a body was or was not supplied — the account the report and the log carry, so
	/// "nothing happened" is always one of a small set of named answers.
	/// </summary>
	internal enum Reason
	{
		/// <summary>The setting's items were planned for this body.</summary>
		Granted,

		/// <summary>The run is configured with <c>startingsupplies = none</c> (or carries no run settings at all, e.g. the tutorial).</summary>
		Disabled,

		/// <summary>The game's own first-layer grant already supplied this body — CUO must not supply it twice.</summary>
		AlreadyOwned,

		/// <summary>A character restore is queued for this body: the world HAS a character for this player.</summary>
		CharacterRestored,

		/// <summary>No generation baseline is published (no world params) — nothing can be decided about this generation.</summary>
		NoBaseline,
	}

	/// <summary>
	/// What the decision resolved to. <see cref="Reason"/> is never
	/// <see cref="Reason.Granted"/> with an empty <see cref="Plan"/> (the setting's plan
	/// is non-empty by construction) and never carries a plan for any other reason, so a
	/// caller cannot half-grant.
	/// </summary>
	internal readonly record struct Decision(Reason Reason, string Setting, IReadOnlyList<StartingSupplyEntry> Plan)
	{
		/// <summary>True = this body is a new player and the run's setting has items for it.</summary>
		internal bool ShouldGrant => Reason == Reason.Granted;
	}

	/// <summary>
	/// One item of the plan: the content id the game's own grant creates
	/// (<c>Utils.Create</c> ids, <c>WorldGeneration.cs:2581-2589</c>) and the slot it is
	/// placed into. The slot numbers are the game's own, so a player supplied here and a
	/// player supplied by the native grant carry the same items in the same places.
	/// </summary>
	/// <param name="ItemId">The content id (<c>Utils.Create</c> resource name).</param>
	/// <param name="Slot">The preferred inventory slot, by the native grant's numbering.</param>
	internal readonly record struct StartingSupplyEntry(string ItemId, int Slot);

	/// <summary>
	/// The run's configured supplies, in the game's own value space (0 = none,
	/// 1 = light, 2 = full). Anything else — including a run that carries no such
	/// setting at all — is NONE, which is exactly what the game itself does (its
	/// <c>if (runSettingInt != 1) { if (runSettingInt == 2) ... } else ...</c> grants
	/// nothing for any other value).
	/// </summary>
	internal static IReadOnlyList<StartingSupplyEntry> PlanFor(int setting) => setting switch
	{
		1 => [new StartingSupplyEntry("emergencylight", 3)],
		2 =>
		[
			new StartingSupplyEntry("lantern", 3),
			new StartingSupplyEntry("dogfood", 4),
			new StartingSupplyEntry("waterbottle", 5),
			new StartingSupplyEntry("trashbag", 1),
		],
		_ => [],
	};

	/// <summary>
	/// The run's setting as the game names it, for the report's words; an unknown value
	/// keeps the raw number so the account stays truthful about a value the game has no
	/// name for.
	/// </summary>
	internal static string Describe(int setting) =>
		setting >= 0 && setting < SettingNames.Length ? SettingNames[setting] : $"unknown ({setting})";

	/// <summary>
	/// The live world's setting, or null when the run carries no run settings at all
	/// (the tutorial nulls them — <c>PreRunScript.cs:312</c>). Read from the generation
	/// baseline rather than from the game's field: the baseline IS the value this
	/// generation was built with, on both sides (<c>WorldParamsService.Apply</c> writes
	/// it into the game before generation starts), so host and guest can never disagree.
	/// </summary>
	internal static int? SettingOf(WorldStartParams? baseline)
	{
		if (baseline?.RunSettings is not { } settings || !settings.TryGetValue(SettingName, out var value))
		{
			return null;
		}

		return value switch
		{
			int i => i,
			long l => (int)l,
			_ => null,
		};
	}

	/// <summary>
	/// WorldGeneration.WorldPlacePlayer (1.0.2, lines 2568-2590) reads the current biome
	/// and scene override. Distance can reset on a later layer. Continue also runs this grant
	/// before applying a saved character, whose empty slots must remain empty.
	/// </summary>
	internal static bool NativeGrantCovers(WorldStartParams? baseline) =>
		baseline is { BiomeOverride: 0, BiomeDepth: 0 };

	/// <summary>
	/// The whole decision. <paramref name="restoredAtEntry"/> is the world's answer to "is
	/// there a character for me": a restore is queued for this very body (see
	/// <see cref="CharacterDataSync.RestorePending"/>), so it is not a new player. The grant
	/// otherwise follows the run's setting, unless the game's own first-layer grant already
	/// covered the body.
	/// </summary>
	internal static Decision Decide(bool restoredAtEntry, WorldStartParams? baseline, int? setting)
	{
		if (restoredAtEntry)
		{
			return new Decision(Reason.CharacterRestored, string.Empty, []);
		}

		if (baseline is null)
		{
			// No generation baseline is published at all: nothing describes this
			// generation, so nothing may be handed out on the strength of it.
			return new Decision(Reason.NoBaseline, string.Empty, []);
		}

		if (setting is null)
		{
			// No run settings: the tutorial, whose generation the game itself skips the
			// grant for (`biomeOverride == Tutorial`), and a run whose baseline was
			// published without them. Nothing is known to hand out, so nothing is.
			return new Decision(Reason.Disabled, "unset", []);
		}

		var plan = PlanFor(setting.Value);
		if (plan.Count == 0)
		{
			return new Decision(Reason.Disabled, Describe(setting.Value), []);
		}

		if (NativeGrantCovers(baseline))
		{
			return new Decision(Reason.AlreadyOwned, Describe(setting.Value), []);
		}

		return new Decision(Reason.Granted, Describe(setting.Value), plan);
	}
}
