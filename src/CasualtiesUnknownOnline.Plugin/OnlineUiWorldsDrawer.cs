using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The Worlds page (decision 198): the worlds the repository holds, the backup archives of
/// one of them, and the restore that replaces a world's live snapshot with an archive the
/// player picks. This is the picker the repository's <c>index.json</c> was already built for.
///
/// Two rules shape the whole page:
/// <list type="number">
/// <item>it READS on demand. Listing worlds walks the repository's folders and their backup
/// files, and the page is rebuilt on every frame the window is open — so the rows live in the
/// window state and are reloaded only when <see cref="IWorldLibrary.Revision"/> moved (the
/// first build, every committed cut of any trigger, every management action) or when Refresh is
/// clicked. A list left open on screen therefore follows the world, while a frame that changes
/// nothing touches no directory;</item>
/// <item>it only ARMS what it may not do itself. A restore replaces the snapshot of a world
/// the player is not currently playing, at a frame boundary, exactly once — so the click
/// records the intent through <see cref="IWorldLibrary.TryRequestRestore"/> and the pump does
/// the promotion. That is also why a restore takes two clicks: the first picks the archive,
/// the second confirms, and the archive of the state being replaced is written by the very
/// same action.</item>
/// </list>
///
/// The refusals and results this page shows come from the Runtime and are shown verbatim,
/// exactly like the console shows a cut report: one wording, one owner.
///
/// <para>
/// Since ticket online-ui-art-and-controls-overhaul (S2b) the page builds a display list instead of
/// drawing itself; every button is a row on the game's own control and its click comes back as an
/// intent carrying the id registered here.
/// </para>
/// </summary>
internal static class OnlineUiWorldsDrawer
{
	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var library = ctx.WorldLibrary;
		if (library is null || !library.IsEnabled)
		{
			page.Muted(ctx.T("worlds.unavailable"));
			return;
		}

		var state = ctx.State;

		// ONE staleness rule for every way the data can move: the library bumps its revision on
		// every committed cut (any trigger — a /save, the autosave, a layer boundary, a menu
		// return), on every management action, and this starts at -1 so the first build loads.
		if (state.SeenRevision != library.Revision)
		{
			Reload(ctx, library);
		}

		BuildHeader(ctx, page, library);
		BuildStatus(ctx, page, library);
		BuildWorlds(ctx, page, library);
	}

	/// <summary>The page's heading and the Reload control that belongs on its line: built through
	/// <see cref="OnlineUiPageBuilder.Section(string, OnlineUiElementModel[])"/>, so the heading keeps the room
	/// every other heading on every page owns (the acceptance pass found one heading without it).</summary>
	private static void BuildHeader(OnlineUiContext ctx, OnlineUiPageBuilder page, IWorldLibrary library)
	{
		page.Section(
			ctx.T("worlds.section"),
			page.ButtonElement("worlds.refresh", ctx.T("worlds.refresh"), () => Reload(ctx, library), width: 110f));
		page.Muted(ctx.F("worlds.retention", library.BackupRetention));
		if (!library.CanManage)
		{
			ctx.State.PendingWorldAction = null;
			return;
		}

		// The ceiling is the player's: the same number the line names, typed here and written to the config
		// file, so the page and the file cannot disagree.
		page.Row(
			page.LabelElement(ctx.T("worlds.retention_edit"), OnlineUiTextStyle.Muted, OnlineUiTheme.Muted),
			page.NumberFieldElement(
				"worlds.retention.number",
				library.BackupRetention,
				SaveOptions.MinBackupRetentionCount,
				SaveOptions.MaxBackupRetentionCount,
				keep => library.TrySetBackupRetention((int)keep, out _),
				width: 90f));
	}

	/// <summary>The one line that says what the last action did — or why it did nothing.</summary>
	private static void BuildStatus(OnlineUiContext ctx, OnlineUiPageBuilder page, IWorldLibrary library)
	{
		if (!library.CanManage)
		{
			page.Muted(ctx.T("worlds.host_only"));
			return;
		}

		if (library.HasArmedRestore)
		{
			page.Status(ctx.T("worlds.restore_queued"), OnlineUiTheme.Warning);
			return;
		}

		if (library.LastReport is { } report)
		{
			page.Status(
				ctx.F("worlds.last_action", report.Detail),
				report.Succeeded ? OnlineUiTheme.Positive : OnlineUiTheme.Error);
		}
	}

	private static void BuildWorlds(OnlineUiContext ctx, OnlineUiPageBuilder page, IWorldLibrary library)
	{
		var state = ctx.State;
		var rows = state.WorldRows;
		if (rows.Count == 0)
		{
			page.Muted(ctx.T("worlds.empty"));
			return;
		}

		// Five runs fit the window; the rest are one click away, so a long archive does not turn
		// the page into a scroll bar with a list attached.
		const int newestShown = 5;
		var older = state.WorldsShowAll ? 0 : Math.Max(0, rows.Count - newestShown);
		foreach (var row in state.WorldsShowAll ? rows : rows.Take(newestShown))
		{
			BuildWorldRow(ctx, page, library, row);

			// A run's save points stay folded under it until the player asks: the list is runs,
			// and the backups of the expanded run are the only ones on the page.
			if (string.Equals(state.BackupRowsWorldId, row.World.WorldId, StringComparison.Ordinal))
			{
				BuildBackups(ctx, page, library);
			}

			page.Space();
		}

		if (older > 0)
		{
			page.Row(
				page.ButtonElement(
					"worlds.show_older",
					ctx.F("worlds.show_older", older),
					() => state.WorldsShowAll = true,
					width: 260f));
			page.Space();
		}
	}

	private static string LayerText(OnlineUiContext ctx, int layerIndex) =>
		layerIndex <= 0 ? ctx.T("worlds.layer_surface") : ctx.F("worlds.layer_depth", layerIndex);

	private static void BuildWorldRow(OnlineUiContext ctx, OnlineUiPageBuilder page, IWorldLibrary library, WorldLibraryEntry row)
	{
		var state = ctx.State;
		var worldId = row.World.WorldId;
		var canManage = library.CanManage;
		var elements = new List<OnlineUiElementModel>(4) { page.LabelElement(row.World.DisplayName) };
		if (!row.HasSnapshot)
		{
			elements.Add(page.LabelElement(ctx.T("worlds.no_snapshot"), OnlineUiTextStyle.Muted, OnlineUiTheme.Muted));
		}
		else if (row.IsSelected)
		{
			elements.Add(page.LabelElement(ctx.T("worlds.continue_target"), OnlineUiTextStyle.Muted, OnlineUiTheme.Muted));
		}
		else if (canManage)
		{
			// A refusal is not swallowed: the library records it and the status line above shows
			// its reason on the next frame.
			elements.Add(page.ButtonElement(
				$"worlds.select.{row.World.WorldId}",
				ctx.T("worlds.select"),
				() => library.TrySelectWorld(row.World.WorldId, out _),
				width: 180f));
		}

		var expanded = state.BackupRowsWorldId == worldId;
		elements.Add(page.ButtonElement(
			$"worlds.backups.{worldId}",
			expanded ? ctx.T("worlds.hide_backups") : ctx.F("worlds.show_backups", row.BackupCount),
			() => ReadBackups(state, library, expanded ? "" : worldId),
			width: 180f,
			selected: expanded));

		var delete = (WorldMaintenanceKind.DeleteWorld, worldId, "");
		if (canManage && state.PendingWorldAction != delete)
		{
			elements.Add(page.ButtonElement(
				$"worlds.delete_run.{worldId}",
				ctx.T("worlds.delete_run"),
				() => state.PendingWorldAction = delete,
				width: 110f));
		}

		page.Row([.. elements]);
		page.Muted(ctx.F(
			"worlds.row_detail",
			LayerText(ctx, row.World.LayerIndex),
			row.World.PlayerCount,
			row.BackupCount,
			LocalTime(row.World.LastSavedUtc)));

		if (canManage && state.PendingWorldAction == delete)
		{
			page.Status(ctx.F("worlds.delete_run_confirm", row.World.DisplayName), OnlineUiTheme.Warning);
			page.Row(
				page.ButtonElement(
					$"worlds.delete_run_cancel.{worldId}",
					ctx.T("worlds.delete_cancel"),
					() => state.PendingWorldAction = null,
					width: 110f),
				page.ButtonElement(
					$"worlds.delete_run_yes.{worldId}",
					ctx.T("worlds.delete_yes"),
					() =>
					{
						if (state.PendingWorldAction == delete)
						{
							state.PendingWorldAction = null;
							library.TryDeleteWorld(worldId, ctx.WorldPresence?.IsInWorldOrGenerating ?? false, out _);
						}
					},
					width: 120f));
		}
	}

	/// <summary>How far a run's save points step in from the run's own row, in canvas units.</summary>
	private const float BlockIndent = 26f;

	private static void BuildBackups(OnlineUiContext ctx, OnlineUiPageBuilder page, IWorldLibrary library)
	{
		var state = ctx.State;
		var worldId = state.BackupRowsWorldId;
		page.IndentedRow(BlockIndent, page.LabelElement(ctx.T("worlds.save_points"), OnlineUiTextStyle.Muted, OnlineUiTheme.Muted));
		if (state.BackupRows.Count == 0)
		{
			page.IndentedRow(BlockIndent, page.LabelElement(ctx.T("worlds.backups_empty"), OnlineUiTextStyle.Muted, OnlineUiTheme.Muted));
			return;
		}

		for (var index = 0; index < state.BackupRows.Count; index++)
		{
			var (backup, size) = state.BackupRows[index];
			var label = ctx.F("worlds.backup_row", ctx.T(KindKeyOf(backup.Kind)), LocalTime(backup.Stamp), size);
			if (!library.CanManage)
			{
				page.IndentedRow(BlockIndent, page.LabelElement(label));
				continue;
			}

			// The newest save point is the repository's protected recovery copy.
			BuildBackupRow(ctx, page, library, worldId, backup.FileName, label, canDelete: index > 0);
		}
	}

	private static void BuildBackupRow(
		OnlineUiContext ctx,
		OnlineUiPageBuilder page,
		IWorldLibrary library,
		string worldId,
		string fileName,
		string label,
		bool canDelete)
	{
		var state = ctx.State;
		var restore = (WorldMaintenanceKind.Restore, worldId, fileName);
		var delete = (WorldMaintenanceKind.DeleteBackup, worldId, fileName);
		var id = $"{worldId}.{fileName}";
		if (state.PendingWorldAction == restore || (canDelete && state.PendingWorldAction == delete))
		{
			var restoring = state.PendingWorldAction == restore;
			var prompt = restoring ? ctx.F("worlds.restore_confirm", label) : ctx.F("worlds.delete_backup_confirm", label);
			page.IndentedRow(BlockIndent, page.LabelElement(prompt, OnlineUiTextStyle.Default, OnlineUiTheme.Warning));
			page.IndentedRow(
				BlockIndent,
				page.ButtonElement(
					restoring ? $"worlds.restore_cancel.{id}" : $"worlds.delete_backup_cancel.{id}",
					restoring ? ctx.T("worlds.restore_cancel") : ctx.T("worlds.delete_cancel"),
					() => state.PendingWorldAction = null,
					width: 110f),
				page.ButtonElement(
					restoring ? $"worlds.restore_yes.{id}" : $"worlds.delete_backup_yes.{id}",
					restoring ? ctx.T("worlds.restore_confirm_yes") : ctx.T("worlds.delete_yes"),
					() =>
					{
						if (state.PendingWorldAction != (restoring ? restore : delete))
						{
							return;
						}

						state.PendingWorldAction = null;
						if (restoring)
						{
							library.TryRequestRestore(worldId, fileName, ctx.WorldPresence?.IsInWorldOrGenerating ?? false, out _);
						}
						else
						{
							library.TryDeleteBackup(worldId, fileName, out _);
						}
					},
					width: 150f));
			return;
		}

		var name = page.LabelElement(label);
		var restoreButton = page.ButtonElement(
			$"worlds.restore.{id}",
			ctx.T("worlds.restore"),
			() => state.PendingWorldAction = restore,
			width: 120f);
		if (!canDelete)
		{
			page.IndentedRow(BlockIndent, name, restoreButton);
			return;
		}

		page.IndentedRow(
			BlockIndent,
			name,
			restoreButton,
			page.ButtonElement(
				$"worlds.delete_backup.{id}",
				ctx.T("worlds.delete_backup"),
				() => state.PendingWorldAction = delete,
				width: 140f));
	}

	private static void Reload(OnlineUiContext ctx, IWorldLibrary library)
	{
		var state = ctx.State;
		state.WorldRows = [.. library.ListWorlds()
			.Where(row => row.HasSnapshot || row.BackupCount > 0)
			.OrderByDescending(row => row.World.LastSavedUtc)];
		var expanded = state.WorldRows.Any(row => row.World.WorldId == state.BackupRowsWorldId);
		ReadBackups(state, library, expanded ? state.BackupRowsWorldId : "");
		state.SeenRevision = library.Revision;
	}

	private static void ReadBackups(OnlineUiWindowState state, IWorldLibrary library, string worldId)
	{
		state.PendingWorldAction = null;
		state.BackupRowsWorldId = worldId;
		state.BackupRows = worldId.Length == 0
			? []
			: [.. library.ListBackups(worldId).Select(backup => (backup, SizeMb(backup)))];
	}

	private static string KindKeyOf(WorldCutKind kind) => kind switch
	{
		WorldCutKind.LayerEnd => "worlds.kind.layer_end",
		WorldCutKind.Auto => "worlds.kind.auto",
		_ => "worlds.kind.mid_run",
	};

	/// <summary>
	/// An archive's size in whole megabytes: what a player needs to judge "another one of
	/// these", not a byte count. An archive that cannot be measured is reported as such
	/// instead of as 0.
	/// </summary>
	private static string SizeMb(WorldBackup backup)
	{
		try
		{
			var megabytes = new FileInfo(backup.FullPath).Length / (1024.0 * 1024.0);
			return megabytes.ToString("0.0", CultureInfo.InvariantCulture);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return "?";
		}
	}

	/// <summary>
	/// A stored timestamp in the player's own local time. Both shapes the archive uses are
	/// parsed by their own format and never guessed; text that is neither is shown as it is.
	/// </summary>
	private static string LocalTime(string stored)
	{
		if (SaveArchiveFormat.TryParseUtc(stored, out var utc))
		{
			return Local(utc);
		}

		return DateTime.TryParseExact(
			stored,
			SaveArchiveFormat.BackupStampFormat,
			CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
			out var stamp)
			? Local(stamp)
			: stored;
	}

	private static string Local(DateTime utc) => utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
}
