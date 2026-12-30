using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// The cross-player heal operation. The host validates the healer and target
/// against its authoritative character snapshots, consumes a carried medical
/// item, applies the healing effect to the target's worst limb and sends the
/// two participants one authoritative result. It has no mutable session state —
/// it only reacts to calls and messages.
/// </summary>
internal sealed class PlayerHealService(
	ISessionControl session,
	PacketSender sender,
	PlayerCharacterAccess characters,
	IItemControl items,
	IPlayerInteractionVisibility visibility,
	ItemKernelAuthority kernelAuthority,
	PlayerInteractionResultAuthority resultAuthority,
	ILogger log)
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly PlayerCharacterAccess _characters = characters;
	private readonly PlayerItemUseCommit _commit = new(session, characters, items, kernelAuthority, log);
	private readonly IPlayerInteractionVisibility _visibility = visibility;
	private readonly PlayerInteractionResultAuthority _resultAuthority = resultAuthority;
	private readonly ILogger _log = log;

	/// <summary>An authoritative cross-player heal result arrived — the Game Adapter applies the local participant half.</summary>
	public event Action<PlayerHealResultMsg>? HealReceived;

	/// <summary>Online UI entry: the local player uses one carried medical item on another player (0 = host auto-select).</summary>
	public void SendHealRequest(ulong targetSteamId, ulong itemInstanceId = 0, int targetLimbIndex = -1, ulong itemOwnerSteamId = 0)
	{
		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			return;
		}

		if (!_visibility.HasLineOfSight(_session.LocalSteamId, targetSteamId))
		{
			_log.LogInformation("[Heal] refused locally: {Healer} cannot see {Target} on this client.", _session.LocalSteamId, targetSteamId);
			return;
		}

		var msg = new PlayerHealRequestMsg
		{
			TargetSteamId = targetSteamId,
			ItemOwnerSteamId = itemOwnerSteamId,
			ItemInstanceId = itemInstanceId,
			LimbIndex = targetLimbIndex,
		};

		if (_session.Role == SessionRole.Host)
		{
			HandleHealRequest(_session.LocalSteamId, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.PlayerHealRequest, msg);
		}
	}

	/// <summary>Host only: a heal request arrived — the guest→host wire and the host's own UI share this path.</summary>
	public void HandleHealRequest(ulong sender, PlayerHealRequestMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || !_session.LocalInWorld)
		{
			return;
		}

		var healer = sender;
		var target = msg.TargetSteamId;
		if (healer == target || healer == 0 || target == 0)
		{
			return;
		}

		if (!_characters.IsInWorld(healer) || !_characters.IsInWorld(target))
		{
			_log.LogWarning("[Heal] refused: {Healer} or {Target} is not in-world.", healer, target);
			return;
		}

		var healerData = _characters.GetCharacterData(healer);
		var targetData = _characters.GetCharacterData(target);
		if (healerData is null || targetData is null)
		{
			_log.LogWarning("[Heal] refused: no character snapshot for {Healer}/{Target}.", healer, target);
			return;
		}

		if (healerData.Health is not { } healerHealth || !healerHealth.Conscious || !healerHealth.Alive)
		{
			_log.LogInformation("[Heal] refused: {Healer} is not conscious/alive and cannot heal.", healer);
			return;
		}

		if (targetData.Health is not { } targetHealth || !targetHealth.Alive)
		{
			_log.LogInformation("[Heal] refused: {Target} is not alive (this slice has no CPR).", target);
			return;
		}

		if (targetData.Limbs.Count == 0)
		{
			_log.LogWarning("[Heal] refused: {Target} has no limb data.", target);
			return;
		}

		var holder = msg.ItemOwnerSteamId == 0 ? healer : msg.ItemOwnerSteamId;
		if (!_characters.CanUseSupply(healer, holder, msg.ItemInstanceId)
			|| _characters.GetCharacterData(holder) is not { } supplies)
		{
			_log.LogInformation("[Heal] selected supply is unavailable for {Healer}.", healer);
			return;
		}

		var itemId = msg.ItemInstanceId != 0 ? msg.ItemInstanceId : FirstHealItem(supplies);
		if (itemId == 0 || !_commit.TryResolveCarried(holder, supplies, itemId, out var originalItem)
			|| !float.IsFinite(originalItem.Condition) || originalItem.Condition <= 0f)
		{
			_log.LogWarning("[Heal] refused: {Healer} has no usable medical item (requested {ItemId}).", healer, msg.ItemInstanceId);
			return;
		}

		if (!RemoteHealProfiles.TryGet(originalItem.ItemId, out var profile))
		{
			_log.LogWarning("[Heal] refused: {ItemId} is not in the heal-item profile set.", originalItem.ItemId);
			return;
		}

		var limbIndex = RemoteHealApplication.ResolveLimbIndex(targetData.Limbs, msg.LimbIndex);
		if (limbIndex < 0)
		{
			_log.LogWarning("[Heal] refused: {Target} has no healable limb.", target);
			return;
		}

		var consumed = PlayerCharacterAccess.CloneItem(originalItem);
		consumed.Condition -= profile.ConditionCost;
		var destroyed = consumed.Condition <= 0f;

		var newTargetData = PlayerCharacterAccess.CloneCharacter(targetData);
		var healedLimb = PlayerCharacterAccess.CloneLimb(newTargetData.Limbs[limbIndex]);
		RemoteHealApplication.Apply(newTargetData.Health!, healedLimb, profile);
		newTargetData.Limbs[limbIndex] = healedLimb;

		if (!_commit.CommitItemAfterUse(holder, consumed, destroyed))
		{
			return;
		}
		_characters.SaveTreatment(holder, target, newTargetData);

		_log.LogInformation(
			"[Heal] {Healer} heals {Target} with {ItemId} (id {InstanceId}) on limb {Limb}; item destroyed={Destroyed}.",
			healer, target, originalItem.ItemId, originalItem.InstanceId, limbIndex, destroyed);
		PublishHeal(new PlayerHealResultMsg
		{
			HealerSteamId = holder,
			OperatorSteamId = healer,
			TargetSteamId = target,
			ItemInstanceId = originalItem.InstanceId,
			ItemDestroyed = destroyed,
			ItemConditionAfter = destroyed ? 0f : consumed.Condition,
			HealedLimbIndex = limbIndex,
			Health = newTargetData.Health,
			Limbs = [.. newTargetData.Limbs],
		});
	}

	/// <summary>Kernel projection path: a heal result event arrived — surface it for the Game Adapter.</summary>
	public void FireHealReceived(PlayerHealResultMsg msg) => HealReceived?.Invoke(msg);

	private void PublishHeal(PlayerHealResultMsg msg)
	{
		// The kernel is the single authority. The committed result event is
		// broadcast through KernelEnvelope and the PlayerInteractionKernelProjection
		// raises this same event on the host (BatchCommitted) and guests
		// (BatchApplied); no legacy direct result wire remains.
		if (!_resultAuthority.TryRecordPlayerHealResult(
			_session.LocalSteamId,
			msg.HealerSteamId,
			msg.TargetSteamId,
			msg.ItemInstanceId,
			msg.ItemDestroyed,
			msg.ItemConditionAfter,
			msg.HealedLimbIndex,
			msg.Health is null ? null : PlayerInteractionKernelCodec.FromCharacterHealth(msg.Health),
			[.. msg.Limbs.Select(PlayerInteractionKernelCodec.FromCharacterLimb)],
			out _,
			out var rejection, msg.OperatorSteamId))
		{
			_log.LogWarning("[Heal] kernel result rejected {Healer} -> {Target}: {Reason} ({Message}).",
				msg.HealerSteamId, msg.TargetSteamId, rejection!.Reason, rejection.Message);
		}
	}

	private static ulong FirstHealItem(CharacterDataMsg data) => data.Items.Find(item =>
		item.SlotIndex >= 0 && item.InstanceId != 0 && RemoteHealProfiles.IsHealItem(item.ItemId))?.InstanceId ?? 0;
}
