using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The console's REPORT half: the lines the console prints for things that happened to this client rather than lines the player typed. A cut resolved after
/// <c>/save</c> returned, the Continue click's account, the host's answer to a member's <c>/give</c>, <c>/summon</c>, <c>/heal</c> or <c>/gamerule</c>, the write
/// verb's late verdict, a grant of starting supplies — each is a publisher's event, and each becomes one or more console lines here.
/// </summary>
/// <remarks>
/// Its own type for two reasons. The console service is the editor of the line and the owner of the panel; translating a report into lines is content, not
/// editing, and it changes for reasons the editor's work does not. And the service stood at 684 lines against a 600-line aggregate limit: the report family is
/// the cohesive block that leaves it.
///
/// <para>
/// It owns the subscriptions as well as the handlers, so the console has one thing to attach and one to detach. Every publisher is an event on a service the
/// console already holds; nothing here polls and nothing here owns state.
/// </para>
/// </remarks>
internal sealed class ConsoleReportWriter(IConsoleLineSink lines, ISessionControl session)
{
	private Action? _detach;

	/// <summary>Subscribes every report the console prints. The publishers are the console's own collaborators, handed in once and held by the detach action.</summary>
	internal void Attach(
		IWorldSaveControl saves,
		WorldRestoreAudit restoreAudit,
		IStartingSupplyControl startingSupplies,
		ItemStateSettlement settlement,
		IPlayerInteractionControl interaction,
		IWorldSummonControl summon,
		IHealResetControl heal,
		IHostRuleChangeControl rules)
	{
		saves.CutReported += OnCutReported;
		saves.RestoreReported += OnRestoreReported;
		restoreAudit.Reported += OnRestoreLiveWrite;
		startingSupplies.Reported += OnStartingSuppliesReported;
		settlement.Refused += OnItemDataWriteRefused;
		interaction.GiveAnswered += OnGiveAnswered;
		summon.Answered += OnSummonAnswered;
		heal.Answered += OnHealResetAnswered;
		heal.Applied += OnHealResetApplied;
		rules.Answered += OnGameRuleAnswered;

		_detach = () =>
		{
			saves.CutReported -= OnCutReported;
			saves.RestoreReported -= OnRestoreReported;
			restoreAudit.Reported -= OnRestoreLiveWrite;
			startingSupplies.Reported -= OnStartingSuppliesReported;
			settlement.Refused -= OnItemDataWriteRefused;
			interaction.GiveAnswered -= OnGiveAnswered;
			summon.Answered -= OnSummonAnswered;
			heal.Answered -= OnHealResetAnswered;
			heal.Applied -= OnHealResetApplied;
			rules.Answered -= OnGameRuleAnswered;
		};
	}

	/// <summary>Unsubscribes everything <see cref="Attach"/> subscribed. Safe to call twice.</summary>
	internal void Detach()
	{
		_detach?.Invoke();
		_detach = null;
	}

	/// <summary>
	/// A host answer that carries catalogue PARTS: each part is one line, rendered by THIS client's catalogue, so the member reads the answer in the member's
	/// language (the answer half of the localization rule). An answer with no parts — a shape the producing side has not converted yet — falls back to the text
	/// the host sent, which is why the text field stays.
	/// </summary>
	private void AddAnswerParts(IReadOnlyList<ConsoleAnswerPartMsg>? parts, string fallback, ConsoleLineKind kind)
	{
		if (parts is not { Count: > 0 })
		{
			lines.AddLine(fallback, kind, notifiable: true);
			return;
		}

		foreach (var part in parts)
		{
			lines.AddKeyedLine(part.Key, fallback, kind, [.. part.Args]);
		}
	}

	/// <summary>The cut the frame-end seam resolved — only the cuts the player asked for (a layer advance or an interval autosave is logged, not printed).</summary>
	private void OnCutReported(WorldCutReport report)
	{
		if (!report.PlayerInitiated || report.Result == WorldCutResult.Deferred)
		{
			return;
		}

		if (report.Captured && report.Write is { } write && report.Retention is { } retention)
		{
			lines.AddKeyedLine("save.report.written", $"cut written (world {report.WorldId} at revision {write.Revision}, layer {write.Layer})",
				ConsoleLineKind.Success, report.WorldId, write.Revision.ToString(CultureInfo.InvariantCulture), Count(write.Layer));
			lines.AddKeyedHistoryLine("save.report.contents",
				$"{write.Files} file(s), {write.BlockRows} world-block row(s), {write.TransientRows} transient row(s), backup {write.BackupPath}",
				Count(write.Files), Count(write.BlockRows), Count(write.TransientRows), write.BackupPath);
			lines.AddKeyedHistoryLine("save.report.retention", $"{retention.Kept.Count} archive(s) kept, {retention.Deleted.Count} pruned",
				Count(retention.Kept.Count), Count(retention.Deleted.Count));
			foreach (var failure in retention.Failures)
			{
				lines.AddKeyedHistoryLine("save.report.prune_failed", $"Could not prune backup: {failure}", failure);
			}

			if (write.PlacementCorrections > 0)
			{
				lines.AddKeyedHistoryLine("save.report.corrections", $"{write.PlacementCorrections} member-item placement correction(s)", Count(write.PlacementCorrections));
			}
		}
		else if (!report.Captured && report.Refusal is { } refusal)
		{
			lines.AddKeyedLine(refusal.Key, $"cut refused ({report.Summary})", ConsoleLineKind.Error, [.. refusal.Args]);
		}
		else if (report.Captured)
		{
			lines.AddKeyedLine("save.report.captured", $"cut written ({report.Summary})", ConsoleLineKind.Success, report.Summary);
		}
		else
		{
			lines.AddKeyedLine("save.report.refused", $"cut refused ({report.Summary})", ConsoleLineKind.Error, report.Summary);
		}

		foreach (var state in report.DroppedStates)
		{
			lines.AddKeyedHistoryLine("save.report.dropped", $"NOT carried: {state}", state);
		}

		static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// The Continue click's account (§6: no silent loss). The DISPOSITION becomes the one notification the player is interrupted by, and the account itself — the
	/// one-line summary with its per-domain counts, then one line per skipped content id, refused claimant, unbindable native field and backup fallback — goes
	/// into the history behind it, where it can be read without pushing the player's other notices out of the closed console's newest-few window.
	/// </summary>
	private void OnRestoreReported(WorldRestoreReport report)
	{
		switch (report.Result)
		{
			case WorldRestoreReport.Disposition.Refused:
				lines.AddKeyedLine("restore.notice.refused", $"CUO continue refused: {report.Summary}", ConsoleLineKind.Error,
					lookup => [report.Cause switch
					{
						WorldRestoreReport.Failure.NoRepository => lookup("restore.reason.no_repository"),
						WorldRestoreReport.Failure.NoWorld => lookup("restore.reason.no_world"),
						WorldRestoreReport.Failure.Lease => lookup("restore.reason.lease"),
						WorldRestoreReport.Failure.Read => lookup("restore.reason.read"),
						WorldRestoreReport.Failure.Decode => lookup("restore.reason.decode"),
						WorldRestoreReport.Failure.Apply => lookup("restore.reason.apply"),
						_ => report.Summary,
					}]);
				break;
			case WorldRestoreReport.Disposition.Abandoned:
				lines.AddKeyedLine("restore.notice.abandoned", $"CUO continue abandoned: {report.Summary}", ConsoleLineKind.Error);
				break;
			default:
				if (report.Clean)
				{
					lines.AddKeyedLine("restore.notice.clean", $"CUO restored world {report.WorldId}: nothing was lost.", ConsoleLineKind.Success, report.WorldId);
				}
				else
				{
					lines.AddKeyedLine("restore.notice.damage", $"CUO restored world {report.WorldId} with {report.Details.Count} damaged item(s).",
						ConsoleLineKind.Error, report.WorldId, report.Details.Count.ToString(CultureInfo.InvariantCulture));
				}
				break;
		}

		// Keep the original diagnostics, including the archive name, counts and failure detail.
		if (report.Result != WorldRestoreReport.Disposition.Refused || report.Cause is WorldRestoreReport.Failure.Lease
			or WorldRestoreReport.Failure.Read or WorldRestoreReport.Failure.Decode or WorldRestoreReport.Failure.Apply)
		{
			lines.AddLine(report.Summary, ConsoleLineKind.Info, notifiable: false);
		}

		foreach (var detail in report.Details)
		{
			lines.AddLine(detail, ConsoleLineKind.Info, notifiable: false);
		}
	}

	/// <summary>The live-world half of a restore: the world-entry seam wrote — or could not write — the restored facts.</summary>
	private void OnRestoreLiveWrite(WorldRestoreLiveWriteReport report)
	{
		if (!report.Complete)
		{
			lines.AddKeyedLine("restore.notice.incomplete", $"CUO restore of world {report.WorldId}: {report.Summary}",
				ConsoleLineKind.Error, report.WorldId);
			lines.AddLine(report.Summary, ConsoleLineKind.Info, notifiable: false);
		}
		else
		{
			lines.AddKeyedLine("restore.notice.applied", $"CUO restore of world {report.WorldId}: {report.Summary}", ConsoleLineKind.Success, report.WorldId);
		}
	}

	/// <summary>
	/// The host refused a console item-data write this client had already typed. The answer arrives after the verb's own line — the write is applied locally and
	/// reported, so the verdict is a round trip behind it — and it belongs in the console because that is where the operator is reading: the value they wrote is
	/// no longer there, and this is the only line that says so. Always an error line.
	/// </summary>
	private void OnItemDataWriteRefused(ItemDataWriteRefusal refusal) =>
		lines.AddKeyedLine("data.rollback.notice", refusal.Describe(), ConsoleLineKind.Error, refusal.LineArgs);

	/// <summary>The host's answer to this member's <c>/give</c>: the item, where it landed and the state it was given, printed where the verb was typed.</summary>
	private void OnGiveAnswered(PlayerInventoryGiveResultMsg msg) =>
		AddAnswerParts(msg.Parts, msg.Answer, msg.Applied ? ConsoleLineKind.Success : ConsoleLineKind.Error);

	/// <summary>The host's answer to this member's <c>/summon</c> — the created object and its point, or the refusal.</summary>
	private void OnSummonAnswered(WorldSummonResultMsg msg) =>
		AddAnswerParts(msg.Parts, msg.Answer, msg.Applied ? ConsoleLineKind.Success : ConsoleLineKind.Error);

	/// <summary>The host's answer to this member's <c>/heal</c> — what was reset, revived or restored, or the refusal that answered it.</summary>
	private void OnHealResetAnswered(HealResetResultMsg msg) =>
		AddAnswerParts(msg.Parts, msg.Answer, msg.Applied ? ConsoleLineKind.Success : ConsoleLineKind.Error);

	/// <summary>The host's answer to this member's <c>/gamerule</c> — the value the host's entry holds.</summary>
	private void OnGameRuleAnswered(HostRuleChangeResultMsg msg) =>
		AddAnswerParts(msg.Parts, msg.Answer, msg.Applied ? ConsoleLineKind.Success : ConsoleLineKind.Error);

	/// <summary>
	/// The host reset THIS client's body. A member's reset is never its own command's return — the host instructs, this client applies — so this notice is the only
	/// line on the player's screen that says what happened; an incomplete reset is announced as an error.
	/// </summary>
	private void OnHealResetApplied(HealResetNotice notice)
	{
		var actor = ConsolePlayerName.Capture(session, notice.OperatorSteamId);
		var result = notice.Outcome;
		if (!result.Applied)
		{
			lines.AddKeyedLine("heal.notice.refused", notice.Text, ConsoleLineKind.Error,
				lookup => [actor.Render(lookup), lookup(BodyVerbAnswers.ResetRefusalKey(result))]);
			return;
		}

		lines.AddKeyedLine("heal.notice.applied", notice.Text, ConsoleLineKind.Success, lookup =>
		{
			var details = new List<string>();
			if (result.WasDead)
			{
				details.Add(lookup("heal.notice.revived"));
			}
			if (result.RestoredLimbs > 0)
			{
				details.Add(string.Format(CultureInfo.InvariantCulture, lookup("heal.answer.clause_limbs_restored"), result.RestoredLimbs));
			}
			if (result.HollowCleared)
			{
				details.Add(lookup("heal.answer.clause_hollow_cleared"));
			}
			return [actor.Render(lookup), details.Count == 0 ? "" : " " + string.Join(" ", details)];
		});
	}

	private void OnStartingSuppliesReported(StartingSupplyGrantReport report) =>
		lines.AddKeyedLine(
			report.LineKey(),
			report.Describe(),
			report.Outcome == StartingSupplyGrantReport.Disposition.Granted && report.Complete
				? ConsoleLineKind.Success
				: report.Outcome == StartingSupplyGrantReport.Disposition.Granted
					? ConsoleLineKind.Error
					: ConsoleLineKind.Info,
			report.LineArgs);
}
