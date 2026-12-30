using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Remote shrapnel shared-session adapter. Starts the native
/// <see cref="ShrapnelMinigame"/> on the remote display limb, routes the
/// session join to the host, mirrors authoritative piece state into the local
/// minigame, force-ungrabs non-owner pieces and reports local piece
/// moves/releases/break-grasps to the host.
/// </summary>
internal sealed class RemoteShrapnelOperationHandler
{
	private static RemoteShrapnelUseSession? _activeShrapnel;
	private static Action<ulong>? _cancelRequestSender;
	private static Action<ulong>? _shrapnelEndRequestSender;
	private static Action<ulong, ShrapnelPieceUpdate>? _shrapnelUpdateSender;
	private static IShrapnelGripSlipRandom? _gripSlipRandom;

	private readonly GameAdapterDomains _domains;

	internal RemoteShrapnelOperationHandler(GameAdapterDomains domains)
	{
		_domains = domains;
		_cancelRequestSender = id => domains.PlayerInteraction.MedicalOperations.SendCancelRequest(id);
		_shrapnelEndRequestSender = id => domains.PlayerInteraction.MedicalOperations.SendShrapnelEndRequest(id);
		_shrapnelUpdateSender = (id, update) => domains.PlayerInteraction.MedicalOperations.SendShrapnelUpdate(id, update);
		_gripSlipRandom = domains.GripSlipRandom;
		domains.PlayerInteraction.MedicalOperations.StartAckReceived += OnStartAckReceived;
	}

	internal bool TryStartRemoteShrapnelUse(Item dragItem, int limbIndex, ulong target, ulong itemInstanceId)
	{
		if (_activeShrapnel != null)
		{
			return false;
		}

		var display = RemoteMedicalView.DisplayBody;
		if (display == null // Unity object — ==
			|| limbIndex < 0
			|| limbIndex >= display.limbs.Length
			|| display.limbs[limbIndex] == null // Unity object — ==
			|| display.limbs[limbIndex].dismembered)
		{
			_domains.Log.LogWarning("[MedicalView] refused shrapnel use: no valid shrapnel display limb {Limb}.", limbIndex);
			return false;
		}

		// The display limb's own `hasShrapnel` is a 1 Hz snapshot fact, so it may
		// say 0 while the target's limb still carries pieces. The authority decides:
		// the host asks the target's own client for the piece count before a session
		// opens, and refuses a limb with none.
		return StartRemoteShrapnel(display.limbs[limbIndex], tweezers: true, item: dragItem, target, itemInstanceId);
	}

	internal bool TryStartRemoteShrapnelSpecial(Limb limb)
	{
		if (_activeShrapnel != null)
		{
			return false;
		}

		if (!RemoteMedicalView.IsOpen
			|| limb == null // Unity object — ==
			|| limb.dismembered
			|| !limb.hasShrapnel)
		{
			return false;
		}

		return StartRemoteShrapnel(limb, tweezers: false, item: null, RemoteMedicalView.TargetSteamId, 0);
	}

	// ---- Static patch/apply seam ----

	internal static void CompleteActiveShrapnelUse()
	{
		var session = _activeShrapnel;
		if (session == null)
		{
			return;
		}

		if (session.OperationId != 0)
		{
			// Native Update ends inside the final lift, before its postfix. The reliable
			// lift completes the session on the host. An explicit end means leaving early.
			var finished = ReportFinalHeldRemoval(session);
			RemoteShrapnelMinigamePatch.ResetLastHeld();
			_activeShrapnel = null;
			if (!finished)
			{
				_shrapnelEndRequestSender?.Invoke(session.OperationId);
			}
			return;
		}

		RemoteShrapnelMinigamePatch.ResetLastHeld();
		session.EngineEnded = true;
		if (!RemoteMedicalView.IsOpen)
		{
			session.CancelledBeforeAck = true;
		}
	}

	internal static bool CancelActiveShrapnelUse()
	{
		var session = _activeShrapnel;
		if (session == null)
		{
			return false;
		}

		var minigame = session.Minigame;
		RemoteShrapnelMinigamePatch.ResetLastHeld();
		if (session.OperationId != 0)
		{
			_activeShrapnel = null;
			_cancelRequestSender?.Invoke(session.OperationId);
		}
		else
		{
			session.CancelledBeforeAck = true;
			session.EngineEnded = true;
		}

		if (minigame != null
			&& MinigameBase.main != null // Unity object — ==
			&& ReferenceEquals(MinigameBase.main.currentMinigame, minigame))
		{
			MinigameBase.main.EndMinigame();
		}

		return true;
	}

	internal static void OnShrapnelHostTerminal(ulong operationId)
	{
		var session = _activeShrapnel;
		if (session == null)
		{
			return;
		}

		if (session.OperationId != 0 && session.OperationId != operationId)
		{
			return;
		}

		RemoteShrapnelMinigamePatch.ResetLastHeld();
		_activeShrapnel = null;
		var minigame = session.Minigame;
		if (minigame != null
			&& MinigameBase.main != null // Unity object — ==
			&& ReferenceEquals(MinigameBase.main.currentMinigame, minigame))
		{
			MinigameBase.main.EndMinigame();
		}
	}

	internal static void ApplyShrapnelState(MedicalOperationStateMsg msg)
	{
		if (_activeShrapnel is { } active
			&& (active.OperationId == 0 || active.OperationId == msg.OperationId))
		{
			active.AuthoritativePieces = [.. msg.ShrapnelPieces];
			ApplyStateToMinigame(active, msg);
		}
	}

	private static void ApplyStateToMinigame(RemoteShrapnelUseSession session, MedicalOperationStateMsg msg)
	{
		if (session.Minigame == null
			|| MinigameBase.main == null // Unity object — ==
			|| !ReferenceEquals(MinigameBase.main.currentMinigame, session.Minigame))
		{
			return;
		}

		var traverse = Traverse.Create(session.Minigame);
		var objects = traverse.Field("objects").GetValue<List<RectTransform>>();
		if (objects is null)
		{
			return;
		}

		var held = traverse.Field("currentlyHeld").GetValue<RectTransform>();
		foreach (var piece in msg.ShrapnelPieces)
		{
			if (piece.PieceIndex < 0 || piece.PieceIndex >= objects.Count)
			{
				continue;
			}

			var rect = objects[piece.PieceIndex];
			if (piece.Removed)
			{
				rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 8000f + piece.PieceIndex);
				continue;
			}

			if (ReferenceEquals(held, rect))
			{
				if (piece.OwnerSteamId != 0 && piece.OwnerSteamId != session.LocalSteamId)
				{
					MinigameBase.main.ForceUngrab();
					traverse.Field("currentlyHeld").SetValue(null);
					held = null;
				}

				continue;
			}

			rect.anchoredPosition = new Vector2(piece.X, piece.Y);
		}
	}

	internal static void ReportShrapnelUpdate(ShrapnelPieceUpdate update)
	{
		if (_activeShrapnel is { OperationId: not 0 } session)
		{
			_shrapnelUpdateSender?.Invoke(session.OperationId, update);
		}
	}

	/// <summary>
	/// Opens the derived window for one grip slip this client's own minigame is about to draw, and
	/// snapshots the displayed limb the native call will move. Null when this minigame is not a shared
	/// remote session's own operator copy, when the held piece cannot be named, or when the slip does
	/// not belong to a live session — the native call then runs unwrapped, exactly as it did before the
	/// window existed.
	/// <para>
	/// The nonce is taken here rather than read from the minigame because it counts slips THIS CLIENT
	/// drew, which is the only fact that distinguishes one slip of a piece from the next on both sides;
	/// several operators share one session, so the host's own counters cannot stand in for it. A build
	/// with no engine stream still gets a slip object, with a nonce of zero — see
	/// <see cref="RemoteShrapnelGripSlip"/>.
	/// </para>
	/// </summary>
	internal static RemoteShrapnelGripSlip? TryBeginGripSlip(ShrapnelMinigame minigame, int lastHeld)
	{
		var session = _activeShrapnel;
		if (session is null || session.OperationId == 0 || _gripSlipRandom is null)
		{
			return null;
		}

		var traverse = Traverse.Create(minigame);
		var objects = traverse.Field("objects").GetValue<List<RectTransform>>();
		var held = traverse.Field("currentlyHeld").GetValue<RectTransform>();
		if (objects is null || held == null) // Unity object — ==
		{
			return null;
		}

		var pieceIndex = objects.IndexOf(held);
		if (pieceIndex < 0)
		{
			return null;
		}

		var limb = traverse.Field("limb").GetValue<Limb>();
		if (limb == null) // Unity object — ==
		{
			return null;
		}

		// Update can call BreakGrasp before the first held-frame postfix. Announce
		// that grab at the shared starting position, before opening the random window.
		if (lastHeld != pieceIndex)
		{
			var piece = session.AuthoritativePieces.Find(p => p.PieceIndex == pieceIndex);
			if (piece is null || piece.Removed || (piece.OwnerSteamId != 0 && piece.OwnerSteamId != session.LocalSteamId))
			{
				return null;
			}

			ReportShrapnelUpdate(new ShrapnelPieceUpdate
			{
				PieceIndex = pieceIndex,
				X = piece.X,
				Y = piece.Y,
				Grabbed = true,
				OwnershipChange = true,
			});
		}

		var nonce = ++session.NextGripSlipNonce;
		var window = _gripSlipRandom.TryEnterWindow(ShrapnelGripSlipSeed.Of(session.OperationId, pieceIndex, nonce));
		return window is null
			? new RemoteShrapnelGripSlip(null, limb, pieceIndex, 0)
			: new RemoteShrapnelGripSlip(window, limb, pieceIndex, nonce);
	}

	private static bool ReportFinalHeldRemoval(RemoteShrapnelUseSession session)
	{
		var minigame = session.Minigame;
		if (minigame == null)
		{
			return false;
		}

		var traverse = Traverse.Create(minigame);
		var objects = traverse.Field("objects").GetValue<List<RectTransform>>();
		var held = traverse.Field("currentlyHeld").GetValue<RectTransform>();
		if (objects is null || held == null)
		{
			return false;
		}

		var index = objects.IndexOf(held);
		if (index < 0)
		{
			return false;
		}

		var position = held.anchoredPosition;
		if (position.y < 35f)
		{
			return false;
		}

		var finished = objects.TrueForAll(piece => piece.anchoredPosition.y >= 35f);
		ReportShrapnelUpdate(new ShrapnelPieceUpdate
		{
			PieceIndex = index,
			X = position.x,
			Y = position.y,
			Grabbed = true,
			OwnershipChange = true,
		});
		return finished;
	}

	internal static bool IsActiveShrapnelMinigame(ShrapnelMinigame minigame) =>
		_activeShrapnel?.Minigame is not null && ReferenceEquals(_activeShrapnel.Minigame, minigame);

	internal static bool HasShrapnelLayout => _activeShrapnel is { OperationId: not 0, AuthoritativePieces.Count: > 0 };

	internal static bool IsShrapnelPieceOwnedByOther(int pieceIndex)
	{
		var session = _activeShrapnel;
		if (session == null)
		{
			return false;
		}

		foreach (var piece in session.AuthoritativePieces)
		{
			if (piece.PieceIndex == pieceIndex)
			{
				return piece.OwnerSteamId != 0 && piece.OwnerSteamId != session.LocalSteamId;
			}
		}

		return false;
	}

	// One client hosts one native minigame at a time; any occupant refuses the start.
	private bool TryFreeNativeMinigameHost(ulong target)
	{
		if (MinigameBase.main == null) // Unity object — ==
		{
			return false;
		}

		if (MinigameBase.main.currentMinigame == null) // Unity object — ==
		{
			return true;
		}

		_domains.Log.LogWarning("[MedicalView] refused shrapnel: no free native minigame host for {Target}.", target);
		return false;
	}

	private bool StartRemoteShrapnel(Limb limb, bool tweezers, Item? item, ulong target, ulong itemInstanceId)
	{
		if (!TryFreeNativeMinigameHost(target))
		{
			return false;
		}

		var session = new RemoteShrapnelUseSession(target, itemInstanceId, _domains.Session.LocalSteamId)
		{
			Minigame = new ShrapnelMinigame(limb, tweezers),
		};

		MinigameBase.main.StartMinigame(session.Minigame, item);
		if (!ReferenceEquals(MinigameBase.main.currentMinigame, session.Minigame))
		{
			return false;
		}

		_activeShrapnel = session;
		RemoteShrapnelMinigamePatch.ResetLastHeld();
		_domains.PlayerInteraction.MedicalOperations.SendShrapnelStartRequest(target, itemInstanceId, Array.IndexOf(limb.body.limbs, limb), RemoteInventoryItemId.Holder(item));
		_domains.Log.LogInformation("[MedicalView] started remote shrapnel minigame for {Target} limb {Limb} (tweezers={Tweezers}).",
			target, Array.IndexOf(limb.body.limbs, limb), tweezers);
		return true;
	}

	private void OnStartAckReceived(MedicalOperationStartAckMsg msg)
	{
		var session = _activeShrapnel;
		if (session == null)
		{
			return;
		}

		if (!msg.Accepted)
		{
			_domains.Log.LogWarning("[MedicalView] remote shrapnel start rejected for {Target}: {Reason}.",
				msg.TargetSteamId, msg.RejectReason);
			RemoteShrapnelMinigamePatch.ResetLastHeld();
			_activeShrapnel = null;
			var minigame = session.Minigame;
			if (minigame != null
				&& MinigameBase.main != null // Unity object — ==
				&& ReferenceEquals(MinigameBase.main.currentMinigame, minigame))
			{
				MinigameBase.main.EndMinigame();
			}

			return;
		}

		if (session.Target != msg.TargetSteamId || session.ItemInstanceId != msg.ItemInstanceId)
		{
			return;
		}

		session.OperationId = msg.OperationId;
		if (session.CancelledBeforeAck)
		{
			RemoteShrapnelMinigamePatch.ResetLastHeld();
			_activeShrapnel = null;
			_cancelRequestSender?.Invoke(msg.OperationId);
			return;
		}

		if (session.EngineEnded)
		{
			RemoteShrapnelMinigamePatch.ResetLastHeld();
			_activeShrapnel = null;
			_shrapnelEndRequestSender?.Invoke(msg.OperationId);
		}
	}

	private sealed class RemoteShrapnelUseSession(ulong target, ulong itemInstanceId, ulong localSteamId)
	{
		internal ulong Target { get; } = target;
		internal ulong ItemInstanceId { get; } = itemInstanceId;
		internal ulong LocalSteamId { get; } = localSteamId;
		internal ulong OperationId { get; set; }
		internal ShrapnelMinigame? Minigame { get; set; }
		internal List<ShrapnelPieceMsg> AuthoritativePieces { get; set; } = [];
		internal bool EngineEnded { get; set; }
		internal bool CancelledBeforeAck { get; set; }

		/// <summary>This client's own count of the grip slips it has drawn for this session; it is the nonce both sides derive the slip's random state from.</summary>
		internal int NextGripSlipNonce { get; set; }
	}
}
