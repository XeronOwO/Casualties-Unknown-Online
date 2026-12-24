using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using static CasualtiesUnknownOnline.GameAdapter.Acceptance.InputQueryPatches;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Install and report Harmony targets. Input answers and counters stay in the query callbacks.</summary>
internal static class InputPatchInstaller
{
	private static readonly (string Name, string PrefixName)[] ButtonEntries =
	[
		(nameof(Input.GetMouseButton), nameof(PrefixHeld)),
		(nameof(Input.GetMouseButtonDown), nameof(PrefixDown)),
		(nameof(Input.GetMouseButtonUp), nameof(PrefixUp)),
	];

	private static int _buttonCensus;

	/// <summary>How many button methods the backend accepted (0 — the pointer still works — up to 3).</summary>
	internal static int ButtonPatches => _buttonCensus;

	/// <summary>
	/// Drops the install census, so a report taken after <see cref="VirtualInput.Uninstall"/> reads the same zero it read before the
	/// first install. The answering counters are NOT reset: they measure what the game asked over its life, and a batch compares them
	/// across an install.
	/// </summary>
	internal static void ResetInstallCensus() => _buttonCensus = 0;

	/// <summary>
	/// Patches the game's own input queries and answers the report line each target contributed: the pointer's outcome, each button
	/// method's own, and the two call-site replacements. The report IS the result — a target the backend refuses must be named with its
	/// exception, so the next step is decided on evidence rather than guessed from a missing body. <paramref name="failures"/> counts
	/// the targets a batch cannot use at all, which is what <see cref="VirtualInput.Install"/> turns into its own verdict.
	/// </summary>
	internal static string Install(Harmony harmony, out int failures)
	{
		var report = new List<string>();
		failures = 0;

		var getter = AccessTools.PropertyGetter(typeof(Input), nameof(Input.mousePosition));
		if (getter == null)
		{
			report.Add("mousePosition: no getter on this build");
			failures++;
		}
		else
		{
			try
			{
				harmony.Patch(getter, postfix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PostfixPointer)));
				report.Add("mousePosition: patched (" + Describe(getter) + ")");
			}
			catch (Exception exception)
			{
				report.Add("mousePosition: FAILED " + DescribeFailure(exception));
				failures++;
			}
		}

		var scrollGetter = AccessTools.PropertyGetter(typeof(Input), nameof(Input.mouseScrollDelta));
		if (scrollGetter == null)
		{
			report.Add("mouseScrollDelta: no getter on this build");
			failures++;
		}
		else
		{
			try
			{
				harmony.Patch(scrollGetter, postfix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PostfixScrollWheel)));
				report.Add("mouseScrollDelta: patched (" + Describe(scrollGetter) + ")");
			}
			catch (Exception exception)
			{
				report.Add("mouseScrollDelta: FAILED " + DescribeFailure(exception));
				failures++;
			}
		}

		_buttonCensus = 0;
		foreach (var entry in ButtonEntries)
		{
			var method = AccessTools.Method(typeof(Input), entry.Name, [typeof(int)]);
			if (method == null)
			{
				report.Add(entry.Name + ": no method on this build");
				continue;
			}

			try
			{
				harmony.Patch(method, prefix: new HarmonyMethod(typeof(InputQueryPatches), entry.PrefixName));
				_buttonCensus++;
				report.Add(entry.Name + ": patched (" + Describe(method) + ")");
			}
			catch (Exception exception)
			{
				report.Add(entry.Name + ": FAILED " + DescribeFailure(exception));
			}
		}

		// The game's own key path: the CALL SITES inside PlayerCamera.HandleInput, not UnityEngine.Input itself (see the type's header).
		// The game's own branch — GetBind → the query → HandleStartDragging/HandleReleaseDragging — still decides what happens; only the
		// ANSWER to the query is staged.
		var handleInput = AccessTools.Method(typeof(PlayerCamera), "HandleInput", Type.EmptyTypes);
		if (handleInput == null)
		{
			report.Add("PlayerCamera.HandleInput: no method on this build");
		}
		else
		{
			try
			{
				ResetReplacementCount();
				harmony.Patch(
					handleInput,
					prefix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PrefixHandleInput)),
					postfix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PostfixHandleInput)),
					transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(TranspileKeyReads)));
				report.Add("PlayerCamera.HandleInput: patched, " + TakeReplacementCount().ToString(CultureInfo.InvariantCulture) + " call(s) replaced, target "
					+ handleInput.DeclaringType?.FullName + "#" + handleInput.MetadataToken.ToString(CultureInfo.InvariantCulture)
					+ ", applied " + (Harmony.GetPatchInfo(handleInput) is null ? "no" : "yes"));
			}
			catch (Exception exception)
			{
				report.Add("PlayerCamera.HandleInput: FAILED " + DescribeFailure(exception));
			}
		}

		// The attack path: `PlayerCamera.HandleAttacks` asks Input.GetKey/GetKeyDown for the attack
		// bind directly, outside HandleInput. The last-layer gate sits at the top of that method, so a
		// staged press has to be answered there before the gate's acceptance row can read the native
		// attack state instead of only the gate flag.
		var handleAttacks = AccessTools.Method(typeof(PlayerCamera), "HandleAttacks", Type.EmptyTypes);
		if (handleAttacks == null)
		{
			report.Add("PlayerCamera.HandleAttacks: no method on this build");
		}
		else
		{
			try
			{
				ResetReplacementCount();
				harmony.Patch(handleAttacks, transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(TranspileKeyReads)));
				harmony.Patch(handleAttacks, prefix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PrefixHandleAttacks)));
				report.Add("PlayerCamera.HandleAttacks: patched, " + TakeReplacementCount().ToString(CultureInfo.InvariantCulture) + " call(s) replaced");
			}
			catch (Exception exception)
			{
				report.Add("PlayerCamera.HandleAttacks: FAILED " + DescribeFailure(exception));
			}
		}

		// The bandage wrap's start edge: `MinigameBase.Update` asks `Input.GetKeyDown` for the attack bind
		// (`MinigameBase.cs:167`) at one call site outside HandleAttacks, so a staged press never started the
		// hand (measured 2026-11-26: sixty recorded frames of `started=false` while the wrap was running).
		var minigameUpdate = AccessTools.Method(typeof(MinigameBase), "Update");
		if (minigameUpdate == null)
		{
			report.Add("MinigameBase.Update: no method on this build");
		}
		else
		{
			try
			{
				ResetReplacementCount();
				harmony.Patch(minigameUpdate, transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(TranspileKeyReads)));
				report.Add("MinigameBase.Update: patched, " + TakeReplacementCount().ToString(CultureInfo.InvariantCulture) + " call(s) replaced");
			}
			catch (Exception exception)
			{
				report.Add("MinigameBase.Update: FAILED " + DescribeFailure(exception));
			}
		}

		// The click path of the world (a crate, a door): `HandleStartDragging` is where a use actually happens, so the
		// acceptance assembly counts its entries and the usable object it was handed (see `ClickGates`).
		var startDragging = AccessTools.Method(typeof(PlayerCamera), "HandleStartDragging");
		if (startDragging == null)
		{
			report.Add("PlayerCamera.HandleStartDragging: no method on this build");
		}
		else
		{
			try
			{
				harmony.Patch(startDragging, prefix: new HarmonyMethod(typeof(InputQueryPatches), nameof(PrefixHandleStartDragging)));
				report.Add("PlayerCamera.HandleStartDragging: patched");
			}
			catch (Exception exception)
			{
				report.Add("PlayerCamera.HandleStartDragging: FAILED " + DescribeFailure(exception));
			}
		}

		// The minigame's own hand read. `MinigameBase.UpdateHandVisuals` asks `Input.GetKey(attack)` DIRECTLY — outside
		// `PlayerCamera.HandleInput`, so the replacement above never reaches it — and a detour on Input's own methods is never invoked on
		// this build (see the type's header). The same call-site replacement therefore has to be applied to it as well: without this a
		// staged press can hold a world gesture and never the hand of a minigame (measured 2026-11-01: `minigame-live` read
		// handClicking=False with a press staged at the ring).
		// The build has <c>public void UpdateHandVisuals()</c>, no parameters
		// (<c>reversing/release-1.0.2/Assembly-CSharp/MinigameBase.cs:164</c>): the parameterised lookup
		// logged "Could not find method for type MinigameBase and name UpdateHandVisuals and parameters (bool)"
		// on every install (measured 2026-11-26: band-13's member log carried it as the row's first warning),
		// so the lookup starts with the declared shape.
		var updateHandVisuals = AccessTools.Method(typeof(MinigameBase), "UpdateHandVisuals")
			?? FirstDeclaredMethod(typeof(MinigameBase), "UpdateHandVisuals");
		if (updateHandVisuals == null)
		{
			report.Add("MinigameBase.UpdateHandVisuals: no method on this build (" + DescribeDeclaredMethods(typeof(MinigameBase)) + ")");
		}
		else
		{
			try
			{
				ResetReplacementCount();
				harmony.Patch(updateHandVisuals, transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(TranspileKeyReads)));
				report.Add("MinigameBase.UpdateHandVisuals: patched, " + TakeReplacementCount().ToString(CultureInfo.InvariantCulture) + " call(s) replaced");
			}
			catch (Exception exception)
			{
				report.Add("MinigameBase.UpdateHandVisuals: FAILED " + DescribeFailure(exception));
			}
		}

		return string.Join(" | ", report);
	}

	/// <summary>The first method declared on <paramref name="type"/> with this name, whatever its signature (the fallback when the exact one is not found).</summary>
	private static MethodInfo? FirstDeclaredMethod(Type type, string name)
	{
		foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
		{
			if (method.Name == name)
			{
				return method;
			}
		}

		return null;
	}

	/// <summary>The names the type declares, for a report that says what the install DID see instead of only what it missed.</summary>
	private static string DescribeDeclaredMethods(Type type)
	{
		var names = new List<string>();
		foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
		{
			names.Add(method.Name);
			if (names.Count >= 24)
			{
				names.Add("…");
				break;
			}
		}

		return string.Join(", ", names);
	}

	private static string Describe(MethodInfo method) =>
		method.GetMethodBody() == null ? "no IL body — native backend" : "managed body";

	private static string DescribeFailure(Exception exception) =>
		exception.GetType().Name + ": " + exception.Message;
}
