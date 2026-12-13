using System;
using System.Globalization;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// What the host's refusal of one member console write did to this client: the item
/// it named, why the host refused, and whether the recorded state went back onto the
/// local object.
///
/// <para>
/// It exists so the operator reads the answer where they typed the command. A
/// console write is applied locally and reported, so the host's verdict arrives
/// LATER than the command's own answer: without this line the player would read
/// "written" and never learn that the host disagreed, while the value quietly
/// returned to what it was.
/// </para>
/// </summary>
/// <param name="InstanceId">The item the refused write named.</param>
/// <param name="DefinitionId">Its definition, so the line names the item the way every other line of the verb does.</param>
/// <param name="Reason">Why the host refused it.</param>
/// <param name="Restore">What the local scene answered when the recorded state was put back.</param>
public readonly record struct ItemDataWriteRefusal(
	ulong InstanceId,
	string DefinitionId,
	RejectionReason Reason,
	LocalItemWriteResult Restore)
{
	internal object?[] LineArgs(Func<string, string> lookup)
	{
		var why = Reason switch
		{
			RejectionReason.HostRuleDenied => lookup("data.rollback.switch_off"),
			RejectionReason.CheatPermissionDenied => lookup("data.rollback.permission"),
			RejectionReason.NotAuthorized => lookup("data.rollback.holder"),
			RejectionReason.UnknownAggregate => lookup("data.rollback.unknown"),
			RejectionReason.InvalidTransition => lookup("data.rollback.readonly"),
			RejectionReason.WrongRevision => lookup("data.rollback.changed"),
			_ => Reason.ToString(),
		};
		var status = Restore switch
		{
			LocalItemWriteResult.Applied => lookup("data.rollback.restored"),
			LocalItemWriteResult.Unavailable => lookup("data.rollback.unavailable"),
			_ => string.Format(CultureInfo.InvariantCulture, lookup("data.rollback.failed"), Restore),
		};
		return [InstanceId, DefinitionId, why, status];
	}

	/// <summary>The console line's text: the refusal in the operator's words, and what happened to the value they wrote.</summary>
	internal string Describe()
	{
		var why = Reason switch
		{
			RejectionReason.HostRuleDenied => "this host's cheat switch is closed to members",
			RejectionReason.CheatPermissionDenied => "the host's cheat-permission roster does not name you — it grants the cheat verbs with /op",
			RejectionReason.NotAuthorized => "the record does not put that item in your hands",
			RejectionReason.UnknownAggregate => "this session records no judged item under that id",
			RejectionReason.InvalidTransition => "the item's recorded state does not take a write",
			RejectionReason.WrongRevision => "the host's record of that item moved on",
			_ => Reason.ToString(),
		};

		return Restore switch
		{
			LocalItemWriteResult.Applied =>
				$"The host refused the write to #{InstanceId} {DefinitionId} ({why}) — the recorded value is back on this client.",
			LocalItemWriteResult.Unavailable =>
				$"The host refused the write to #{InstanceId} {DefinitionId} ({why}), and this build has no Game Adapter, so it cannot name the recorded state to put back — the two sides may disagree until the next report of that item.",
			_ =>
				$"The host refused the write to #{InstanceId} {DefinitionId} ({why}), and this client could NOT put the recorded value back ({Restore}) — the two sides may disagree until the next report of that item.",
		};
	}
}
