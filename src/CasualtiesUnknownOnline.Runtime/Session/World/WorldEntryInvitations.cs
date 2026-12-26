using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Host entry ordering for a fresh game, a continued run, or a single returning member.</summary>
internal sealed class WorldEntryInvitations(
	ISessionControl session,
	PacketSender sender,
	KernelWorldGenerationSource generations,
	IKernelProtocolControl kernel,
	PlayerKernelStatusProjection playerStatus,
	ILogger<WorldService> log)
{
	internal bool FreshRun { get; set; }
	internal LoadingParty Loading { get; } = new(session, sender);

	internal void InviteAwaiting(bool isTutorial, ulong runEpoch, bool retry)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			return;
		}

		var invitation = Prepare(isTutorial, runEpoch);
		if (invitation.RunBaselineFollows)
		{
			playerStatus.EnsureEntryRoster();
		}

		var invited = 0;
		foreach (var member in session.Members)
		{
			if (member.AwaitingWorldEntry && Send(member.SteamId, invitation, retry))
			{
				invited++;
			}
		}

		if (invited > 0)
		{
			log.LogInformation("World join sent to {Members} member(s) (tutorial: {Tutorial}, run {Epoch}, baseline follows: {Baseline}, fresh run: {FreshRun}).",
				invited, isTutorial, runEpoch, invitation.RunBaselineFollows, FreshRun);
		}
	}

	internal void InviteMember(ulong steamId, ulong runEpoch, bool isTutorial)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			return;
		}

		if (!session.TryGetMember(steamId, out var member) || !member.Handshaken || member.InWorld)
		{
			log.LogDebug("[Respawn] targeted world join to {Peer} skipped (not a handshaken menu-side member).", steamId);
			return;
		}

		var invitation = Prepare(isTutorial, runEpoch);
		if (invitation.RunBaselineFollows)
		{
			playerStatus.EnsureEntryRoster(steamId);
		}

		if (Send(steamId, invitation, retry: false))
		{
			log.LogInformation("[Respawn] sent targeted world join to {Peer} (tutorial: {Tutorial}, run {Epoch}, baseline follows: {Baseline}).",
				steamId, isTutorial, runEpoch, invitation.RunBaselineFollows);
		}
	}

	private WorldJoinMsg Prepare(bool isTutorial, ulong runEpoch)
	{
		return new WorldJoinMsg
		{
			IsTutorial = isTutorial,
			RunEpoch = runEpoch,
			RunBaselineFollows = generations.Current is not null,
			FreshRun = FreshRun,
		};
	}

	private bool Send(ulong member, WorldJoinMsg invitation, bool retry)
	{
		// The receiver must learn the run epoch before its checkpoint. A failed invite
		// leaves both messages for the next attempt.
		if (!sender.TrySend(member, NetMsg.WorldJoin, invitation))
		{
			return false;
		}

		Loading.Invited(member, retry);
		if (invitation.RunBaselineFollows)
		{
			kernel.SendCheckpoint(member, entryRetry: retry);
		}

		return true;
	}
}
