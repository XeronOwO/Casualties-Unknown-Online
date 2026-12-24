using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>
/// The acceptance channel's Harmony entry points on the game's own input QUERIES: the postfix on
/// <c>UnityEngine.Input.mousePosition</c> and <c>mouseScrollDelta</c>, the prefixes on the three mouse-button methods, and the replacement
/// of the game's <c>Input.GetKey*</c> call sites.
///
/// <para>
/// <see cref="VirtualInput"/> owns the staged input. <see cref="InputPatchInstaller"/> installs the
/// callbacks and reports their targets. These methods answer the game's queries and count those calls.
/// </para>
///
/// <para>
/// WHY THE CALL SITES AND NOT <c>UnityEngine.Input</c>'s OWN METHODS: measured on this build, a detour on <c>Input.GetKey*</c>
/// installs successfully and is never invoked (0 queries in 300+ frames while the mouse internals answered 28), so the read is
/// replaced where the game makes it. Targets include <c>PlayerCamera.HandleInput</c>,
/// <c>MinigameBase.UpdateHandVisuals</c>, <c>PlayerCamera.HandleDragging</c> (through <see cref="DragInputPatch"/>) and
/// <c>SettingsMenu.WaitForKeyPress</c> (through <see cref="KeybindCapturePatch"/>).
/// </para>
/// </summary>
internal static class InputQueryPatches
{
	private static int _handleInputReplacements;

	/// <summary>The number of call sites the last replacement rewrote (0 means the install looked at the wrong method).</summary>
	internal static int HandleInputReplacements => _handleInputReplacements;

	/// <summary>
	/// The call-site count the next transpile will replace: an install reads it straight after its own patch, so a zero is honest.
	/// </summary>
	internal static void ResetReplacementCount() => _handleInputReplacements = 0;

	internal static int TakeReplacementCount() => _handleInputReplacements;

	/// <summary>
	/// How many KEY questions the GAME asked for a staged key, and how many of those were answered "down". A batch reads these to
	/// separate "my press never reached the game" from "the game asked and the branch did nothing" — the two causes a single frame's
	/// state cannot tell apart (2026-10-28: `Input.GetKey(Tab)` answered true while `PlayerCamera.radialOpen` stayed false, and only the
	/// census could say which half failed).
	/// </summary>
	internal static int KeyQueries { get; private set; }

	/// <summary>How many of those KEY questions the staged state answered with "down".</summary>
	internal static int KeyDownAnswers { get; private set; }

	/// <summary>
	/// How many of those KEY questions the staged state answered "held": the split the down tally cannot give, because a
	/// swing asks <c>GetKey</c> on every frame and only the first frame of a press asks <c>GetKeyDown</c> (2026-11-22: a row
	/// pressed the attack key, the game asked 77 times, and no counter could say whether the held answer was ever true).
	/// </summary>
	internal static int KeyHeldAnswers { get; private set; }

	/// <summary>
	/// The last few key names the selection seam answered "held" for, space separated. It separates "the game never asked
	/// about the staged key" from "the game asked and was answered, so the movement line had the key and still did not move
	/// the body" (measured 2026-11-22: `stage-bind` reported the seam answering `S`, and every tick still read `moveX 0`).
	/// </summary>
	internal static string HeldTrueLog => VirtualInput.HeldTrueLog;

	/// <summary>
	/// How many MOUSE-BUTTON questions the game asked, and how many were answered "down": the same census for the mouse internals,
	/// because the two families share one backend and a key patch that never runs next to a button patch that does is a fact about the
	/// TARGETS, not about the input (read 2026-10-28, when the key detour answered nothing while the mouse one was believed live).
	/// </summary>
	internal static int ButtonQueries { get; private set; }

	/// <summary>How many of those button questions the staged state answered with "down".</summary>
	internal static int ButtonDownAnswers { get; private set; }

	/// <summary>How many KEY questions arrived through the PUBLIC <c>GetKey(KeyCode)</c> wrappers (the counters above belong to the <c>*Int</c> internals).</summary>
	internal static int WrapperKeyQueries { get; private set; }

	/// <summary>
	/// How many times <c>PlayerCamera.HandleInput</c> was entered. It separates "the method never runs" from "the method runs and the query
	/// is never reached".
	/// </summary>
	internal static int HandleInputEntries { get; private set; }

	/// <summary>How many times <c>PlayerCamera.HandleAttacks</c> was entered: separates "never called" from "called and the branch did nothing".</summary>
	internal static int HandleAttacksEntries { get; private set; }

	/// <summary>The postfix Harmony calls for the pointer: replaces the getter's answer while a batch has staged one.</summary>
	internal static void PostfixPointer(ref Vector3 __result)
	{
		if (VirtualInput.TryGetStaged(out var staged))
		{
			__result = staged;
		}
	}

	internal static void PostfixScrollWheel(ref Vector2 __result)
	{
		if (VirtualInput.TryGetScrollWheel(out var staged))
		{
			__result = staged;
		}
	}

	internal static bool PrefixHeld(int button, ref bool __result) => Answer(button, VirtualInput.ButtonQuery.Held, ref __result);

	internal static bool PrefixDown(int button, ref bool __result) => Answer(button, VirtualInput.ButtonQuery.Down, ref __result);

	internal static bool PrefixUp(int button, ref bool __result) => Answer(button, VirtualInput.ButtonQuery.Up, ref __result);

	private static bool PrefixKeyHeld(KeyCode key, ref bool __result) => AnswerKey(key, VirtualInput.ButtonQuery.Held, ref __result);

	private static bool PrefixKeyDown(KeyCode key, ref bool __result) => AnswerKey(key, VirtualInput.ButtonQuery.Down, ref __result);

	private static bool PrefixKeyUp(KeyCode key, ref bool __result) => AnswerKey(key, VirtualInput.ButtonQuery.Up, ref __result);

	/// <summary>The same three questions, called from the REPLACED call sites inside the game's own methods; every query is counted.</summary>
	private static bool PrefixWrapperHeld(KeyCode key, ref bool __result) => AnswerWrapperKey(key, VirtualInput.ButtonQuery.Held, ref __result);

	private static bool PrefixWrapperDown(KeyCode key, ref bool __result) => AnswerWrapperKey(key, VirtualInput.ButtonQuery.Down, ref __result);

	private static bool PrefixWrapperUp(KeyCode key, ref bool __result) => AnswerWrapperKey(key, VirtualInput.ButtonQuery.Up, ref __result);

	private static bool AnswerWrapperKey(KeyCode key, VirtualInput.ButtonQuery query, ref bool __result)
	{
		WrapperKeyQueries++;
		return AnswerKey(key, query, ref __result);
	}

	/// <summary>
	/// Answers a KEY question for a staged KEY first, then for a staged MOUSE button (Mouse0 = 323, the value the game's `attack` bind
	/// answers): any other key is the real keyboard's, so a batch can never type for the game by accident.
	/// </summary>
	private static bool AnswerKey(KeyCode key, VirtualInput.ButtonQuery query, ref bool __result)
	{
		if (VirtualInput.TryAnswerKey(key, query, out var value))
		{
			KeyQueries++;
			if (query == VirtualInput.ButtonQuery.Down && value)
			{
				KeyDownAnswers++;
			}

			if (query == VirtualInput.ButtonQuery.Held && value)
			{
				KeyHeldAnswers++;
			}

			__result = value;
			return false; // the real method is skipped for THIS key
		}

		var button = key switch
		{
			KeyCode.Mouse0 => 0,
			KeyCode.Mouse1 => 1,
			KeyCode.Mouse2 => 2,
			_ => -1,
		};

		return button < 0 || Answer(button, query, ref __result);
	}

	private static bool Answer(int button, VirtualInput.ButtonQuery query, ref bool __result)
	{
		ButtonQueries++;
		if (!VirtualInput.TryAnswer(button, query, out var value))
		{
			return true; // not staged: the real method answers
		}

		if (query == VirtualInput.ButtonQuery.Down && value)
		{
			ButtonDownAnswers++;
		}

		__result = value;
		return false; // the real method is skipped
	}

	internal static void PrefixHandleInput() => HandleInputEntries++;

	/// <summary>
	/// What the movement lines left on the body when the game's own input method returned: `dir x,y` and the body's
	/// rigidbody velocity. It settles one question — the seam answers the movement key as held (measured 2026-11-22: 92
	/// wrapper answers) and the body still stands — by saying whether the method ever wrote a direction.
	/// </summary>
	internal static string MovementAfter { get; private set; } = "";

	internal static void PostfixHandleInput(PlayerCamera __instance)
	{
		try
		{
			var body = __instance != null ? __instance.body : null;
			if (body == null)
			{
				return;
			}

			var move = body.moveDir;
			MovementAfter = "dir " + move.x.ToString("0.###", CultureInfo.InvariantCulture) + ","
				+ move.y.ToString("0.###", CultureInfo.InvariantCulture);
		}
		catch (Exception)
		{
			// A reading, not a gate: a body without a rigidbody still answers the direction.
		}
	}

	/// <summary>
	/// The first gate reading taken inside <c>PlayerCamera.HandleAttacks</c> itself, or null before it has run. A row that
	/// reads this at entry tells "the method returned at a gate" apart from "the method ran and the branch refused".
	/// </summary>
	internal static string? AttackGates { get; private set; }

	/// <summary>
	/// How often <c>PlayerCamera.HandleStartDragging</c> ran and whether it received a usable object. The game fills that
	/// argument in <c>HandleWorldHover</c> on the same frame (`PlayerCamera.cs:2184-2217`), so a click that lands on a usable
	/// crate and starts no minigame is either "the method never ran" or "it ran with a null usable object" — and the row's
	/// own hover reading cannot tell those apart (measured 2026-11-23: `hover` said usable, the click did nothing).
	/// </summary>
	internal static string? ClickGates { get; private set; }

	internal static int HandleStartDraggingEntries { get; private set; }

	internal static void PrefixHandleStartDragging(PlayerCamera __instance, ref UsableObject? usableObject)
	{
		HandleStartDraggingEntries++;
		var body = __instance != null ? __instance.body : null;
		var conscious = body != null && body.conscious;
		var allow = body != null && body.allowUseItem;
		ClickGates = "draggingEntries=" + HandleStartDraggingEntries.ToString(CultureInfo.InvariantCulture)
			+ " usable=" + (usableObject != null ? "true" : "false")
			+ " name=" + (usableObject != null ? usableObject.name : "none")
			+ " conscious=" + (conscious ? "true" : "false")
			+ " allowUseItem=" + (allow ? "true" : "false");
	}

	internal static void PrefixHandleAttacks(PlayerCamera __instance)
	{
		HandleAttacksEntries++;
		if (AttackGates is not null || __instance is null)
		{
			return;
		}

		var wound = __instance.woundView != null && __instance.woundView.activeSelf;
		var overUi = UIUtil.IsPointerOverUIElement();
		var minigame = MinigameBase.main != null && MinigameBase.main.currentMinigame != null;
		var liquid = LiquidTransfer.instance != null;
		var usage = __instance.blockItemUsage;
		// What the method's own `Input.GetKey*` call sites would answer, taken through the very probes the transpiler
		// inserted: a row that sees the gate flags open and the hand empty still has to know whether the read inside the
		// method is the staged one (measured 2026-11-22: `stagedHeld true` at the row, `Uses` 0 for the whole run).
		var attackBind = KeyBinds.GetBind("attack");
		var handItem = __instance.body != null ? __instance.body.GetItem(__instance.body.handSlot) : null;
		AttackGates = "woundView=" + (wound ? "true" : "false")
			+ " uiOverPointer=" + (overUi ? "true" : "false")
			+ " minigame=" + (minigame ? "true" : "false")
			+ " liquid=" + (liquid ? "true" : "false")
			+ " blockItemUsage=" + (usage ? "true" : "false")
			+ " probeHeld=" + (ProbeGetKey(attackBind) ? "true" : "false")
			+ " probeDown=" + (ProbeGetKeyDown(attackBind) ? "true" : "false")
			+ " item=" + (handItem == null ? "null" : handItem.name)
			+ " usable=" + (handItem == null ? "null" : handItem.Stats.usableWithLMB ? "true" : "false")
			+ " auto=" + (handItem == null ? "null" : handItem.Stats.autoAttack ? "true" : "false");
	}

	/// <summary>
	/// Replaces the game's own <c>Input.GetKey/GetKeyDown/GetKeyUp(KeyCode)</c> calls inside the method being patched with the probes
	/// below. The instruction keeps its labels and exception-block markers (only the operand changes), so the game's control flow —
	/// <c>KeyBinds.GetBind</c>, the branch, <c>HandleStartDragging</c>/<c>HandleReleaseDragging</c> — is the game's own; only the answer
	/// to the query is staged.
	/// </summary>
	internal static IEnumerable<CodeInstruction> TranspileKeyReads(IEnumerable<CodeInstruction> instructions)
	{
		var get = AccessTools.Method(typeof(Input), nameof(Input.GetKey), [typeof(KeyCode)]);
		var down = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), [typeof(KeyCode)]);
		var up = AccessTools.Method(typeof(Input), nameof(Input.GetKeyUp), [typeof(KeyCode)]);
		var probeGet = AccessTools.Method(typeof(InputQueryPatches), nameof(ProbeGetKey), [typeof(KeyCode)]);
		var probeDown = AccessTools.Method(typeof(InputQueryPatches), nameof(ProbeGetKeyDown), [typeof(KeyCode)]);
		var probeUp = AccessTools.Method(typeof(InputQueryPatches), nameof(ProbeGetKeyUp), [typeof(KeyCode)]);

		var replaced = 0;
		foreach (var instruction in instructions)
		{
			if (instruction.Calls(get))
			{
				instruction.operand = probeGet;
				replaced++;
			}
			else if (instruction.Calls(down))
			{
				instruction.operand = probeDown;
				replaced++;
			}
			else if (instruction.Calls(up))
			{
				instruction.operand = probeUp;
				replaced++;
			}

			yield return instruction;
		}

		_handleInputReplacements = replaced;
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool ProbeGetKey(KeyCode key) => Probe(key, VirtualInput.ButtonQuery.Held);

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool ProbeGetKeyDown(KeyCode key) => Probe(key, VirtualInput.ButtonQuery.Down);

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool ProbeGetKeyUp(KeyCode key) => Probe(key, VirtualInput.ButtonQuery.Up);

	/// <summary>
	/// One query from the replaced call site: counted ALWAYS, answered from the staged state when that key is staged, and handed to the
	/// real <c>UnityEngine.Input</c> otherwise. The count is what makes a zero honest.
	/// </summary>
	private static readonly Queue<string> _Trail = new Queue<string>();

	/// <summary>The last DOWN questions the replaced call sites asked, oldest first: `key@frame=answer`.</summary>
	internal static string TrailText { get { lock (_Trail) { return string.Join(";", _Trail); } } }

	private static bool Probe(KeyCode key, VirtualInput.ButtonQuery query)
	{
		KeyQueries++;
		var staged = VirtualInput.TryAnswerKey(key, query, out var value);

		// EVERY staged question is recorded, answered or not: a query the channel has no answer for is exactly the case that
		// `KeyDownAnswers` could not show, and reading only the answered ones made the trail look like the game stopped asking
		// (measured 2026-11-26: the bandage row's hand never saw a DOWN while the counter still moved).
		if (query == VirtualInput.ButtonQuery.Down)
		{
			lock (_Trail)
			{
				_Trail.Enqueue(key + "@" + Time.frameCount.ToString(CultureInfo.InvariantCulture) + "=" + (staged ? (value ? "1" : "0") : "?"));
				while (_Trail.Count > 48)
				{
					_Trail.Dequeue();
				}
			}
		}

		if (staged)
		{
			if (query == VirtualInput.ButtonQuery.Down && value)
			{
				KeyDownAnswers++;
			}

			if (query == VirtualInput.ButtonQuery.Held && value)
			{
				KeyHeldAnswers++;
			}

			return value;
		}

		return query switch
		{
			VirtualInput.ButtonQuery.Held => Input.GetKey(key),
			VirtualInput.ButtonQuery.Down => Input.GetKeyDown(key),
			_ => Input.GetKeyUp(key),
		};
	}
}
