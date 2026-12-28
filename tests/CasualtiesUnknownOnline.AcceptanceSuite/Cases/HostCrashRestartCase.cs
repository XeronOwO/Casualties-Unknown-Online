using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The host-crash row: the host saves, the case kills the host process by the pid the launcher wrote,
/// the member's session ends on its own, the launcher starts the host again, and the host continues the
/// archived world and opens a session over it. The member rejoins; the stored character must be the
/// one the save cut. This is the only row allowed to kill a client: the process is the suite's own host,
/// named by pids.json, and the restart is the recovery the row reads — not a fixture convenience.
///
/// The red run skips the restart: the continue then has no process to answer it and the case fails.
/// </summary>
internal sealed class HostCrashRestartCase : AcceptanceCase
{
	private const string CrashMarker = "CrashGuest";

	public override string Name => "host-crash-restart";

	// The restart's continue restores a world that carries the pair's bags, so the next row starts from the batch's
	// empty staging bags rather than from the restored run's contents.
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.ClientRestart;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var pidsPath = context.PidsPath;
		Require(!string.IsNullOrWhiteSpace(pidsPath) && File.Exists(pidsPath), "the case needs the launcher's --pids file to name the host process");
		var pid = HostPid(pidsPath!);
		Require(pid > 0, "the launcher's pid file names no host process: " + pidsPath);

		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		using var supervisor = context.Session.HostCrashChannel();
		var permissions = supervisor is null ? null : new RememberedCheatGrants(context);
		if (permissions is not null)
		{
			await permissions.BeforeRestartAsync(cancellationToken).ConfigureAwait(false);
		}

		var memberItem = await FindItemAsync(context, cancellationToken).ConfigureAwait(false);
		var memberSlot = Text(memberItem, "slot");
		Require(memberSlot.Length > 0, "the member has no starting item to colour: " + Raw(memberItem));
		var coloured = await context.MemberRecipeAsync("item-customize-native", cancellationToken, ("slot", memberSlot), ("label", CrashMarker), ("swatch", "5")).ConfigureAwait(false);
		Require(Boolean(coloured, "ok"), "the member's colour did not apply: " + Raw(coloured));

		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		var stored = await SaveContinueCycle.ReadStoredAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("stored before the crash", stored);
		var markerId = ReadMarkerId(stored);
		Require(markerId.Length > 0 && markerId != "0", "the save did not store one identified member marker: " + Raw(stored));

		// The native half: the world the save holds. Rock cells away from the spawn pod are read
		// before the kill and must come back identical after the continue, or the restart landed
		// in another world. (Cells right beside the pod are the pod's own dynamic hull, measured
		// 2026-11-24: they read a block before the crash and air after the rebuild.)
		var cells = await context.RecipeAsync("fingerprint-cells", cancellationToken, ("count", "3"), ("minOffset", "6"), ("radius", "48")).ConfigureAwait(false);
		var goldenCells = await ReadCellsAsync(context, cells, cancellationToken).ConfigureAwait(false);
		context.Note("cells before the crash: " + goldenCells);
		Require(goldenCells.Length > 0, "no rock cell could be read before the crash: " + Raw(cells));
		var censusBefore = await context.RecipeAsync("world-object-census", cancellationToken).ConfigureAwait(false);
		context.Read("object census before the crash", censusBefore);

		var baselinesBefore = await ReadMemberBaselineCountAsync(context, cancellationToken).ConfigureAwait(false);
		context.Session.ClientExits?.Expect(pid);
		if (supervisor is null)
		{
			await KillHostAsync(pid, context, cancellationToken).ConfigureAwait(false);
		}
		else
		{
			await supervisor.StopAsync(pid, cancellationToken).ConfigureAwait(false);
			context.Note("the launcher confirmed the intentional loss of its host " + pid);
		}

		// The guest leaves when TCP closes. Wait for its world to go away as well as
		// the transport role: a role-less guest scene must not be adopted as solo.
		var ended = await WaitForStateAsync(context, context.Session.MemberUrl, IsOutOfWorldAndSession, TimeSpan.FromSeconds(25), cancellationToken).ConfigureAwait(false);
		context.Read("member after the host died", ended);
		Require(IsOutOfWorldAndSession(ended), "the member did not leave both the session and the world after the host died: " + Raw(ended));
		var baselinesAfter = await ReadMemberBaselineCountAsync(context, cancellationToken).ConfigureAwait(false);
		context.Note($"member authoritative world baselines before/after host loss: {baselinesBefore}/{baselinesAfter}");
		Require(baselinesAfter == baselinesBefore, "the departing member captured a host/solo world baseline");

		var red = string.Equals(Environment.GetEnvironmentVariable("CUO_ACCEPTANCE_RED"), Name, StringComparison.Ordinal);
		if (!red)
		{
			await context.Session.RestartHostAsync(supervisor, cancellationToken).ConfigureAwait(false);
			var newHost = HostPid(pidsPath!);
			Require(newHost > 0 && newHost != pid, "the launcher did not name a replacement host");
			context.Note("host restarted");
			var menu = await WaitForStateAsync(context, context.Session.HostUrl, state => !IsTrue(state, "inWorld"), TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
			Require(!IsTrue(menu, "inWorld"), "the restarted host did not settle outside a world: " + Raw(menu));
		}

		// With the product healthy the host continues the archived world; without the restart (the
		// red run) there is no process to answer, and this call is where the row fails.
		var restored = await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("restored line", JsonDocument.Parse("\"" + Escape(restored) + "\"").RootElement.Clone());

		// Same world, or the restart lost it: the saved rock cells and the object census must come back.
		// Chunks stream in after the continue, so the cells are polled (a not-yet-generated chunk reads
		// zero, measured 2026-11-24) rather than demanded in the frame the world returns.
		var cellsAfter = string.Empty;
		for (var wait = 0; wait < 20; wait++)
		{
			cellsAfter = await ReadCellsAsync(context, cells, cancellationToken).ConfigureAwait(false);
			if (string.Equals(cellsAfter, goldenCells, StringComparison.Ordinal))
			{
				break;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
		}

		context.Note("cells after the restart: " + cellsAfter);
		Require(string.Equals(cellsAfter, goldenCells, StringComparison.Ordinal),
			"the restarted world does not hold the cells the save held: " + goldenCells + " then " + cellsAfter);
		var censusAfter = await context.RecipeAsync("world-object-census", cancellationToken).ConfigureAwait(false);
		context.Read("object census after the restart", censusAfter);

		// The continue restores the world with no session (the host process is new). Open the
		// session over the running world through the driver's own transport sequence — the Home
		// page offers no ip.create_host until the IP transport is selected — and keep the world:
		// the restore is the reading, so unlike the setup path it is never left.
		context.Note(await context.Session.OpenHostSessionOverWorldAsync(cancellationToken).ConfigureAwait(false));
		var hosting = await WaitForStateAsync(
			context,
			context.Session.HostUrl,
			state => Text(state, "role") == "Host" && IsTrue(state, "inWorld"),
			TimeSpan.FromSeconds(20),
			cancellationToken).ConfigureAwait(false);
		context.Read("host session over the restored world", hosting);
		Require(Text(hosting, "role") == "Host" && IsTrue(hosting, "inWorld"), "the restarted host did not open a session over its restored world: " + Raw(hosting));

		await context.Session.ClearMemberSessionAsync(cancellationToken).ConfigureAwait(false);
		var rejoined = await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		context.Note("member after the host restart: " + rejoined);
		var member = await WaitForStateAsync(
			context,
			context.Session.MemberUrl,
			state => Text(state, "role") == "Guest" && IsTrue(state, "inWorld"),
			TimeSpan.FromSeconds(30),
			cancellationToken).ConfigureAwait(false);
		context.Read("member joined the restarted host", member);
		Require(Text(member, "role") == "Guest" && IsTrue(member, "inWorld"), "the member did not rejoin the restarted host: " + Raw(member));

		var storedAfter = await SaveContinueCycle.ReadStoredAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("stored after the restart", storedAfter);
		Require(ReadMarkerId(storedAfter) == markerId, "the host restart changed the stored marker's identity: " + Raw(storedAfter));
		await VerifyLiveMarkerAsync(context, markerId, cancellationToken).ConfigureAwait(false);
		if (permissions is not null)
		{
			await permissions.AfterRestartAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	private static async Task VerifyLiveMarkerAsync(CaseContext context, string markerId, CancellationToken cancellationToken)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		var deadline = Stopwatch.StartNew();
		JsonElement? marker;
		do
		{
			marker = await context.MemberRecipeAsync("body-marker", cancellationToken, ("label", CrashMarker), ("swatch", "5")).ConfigureAwait(false);
			if (Boolean(marker, "ok") && Text(marker, "count") == "1" && Text(marker, "instanceId") == markerId)
			{
				context.Read("guest body marker after the restart", marker);
				return;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(15) && await tick.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));

		throw new AssertionException("the restored marker did not reach the guest's live body: " + Raw(marker));
	}

	private static async Task KillHostAsync(int pid, CaseContext context, CancellationToken cancellationToken)
	{
		using var process = Process.GetProcessById(pid);
		var name = process.ProcessName;
		if (!string.Equals(name, "CasualtiesUnknown", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("the pid file names " + name + " (pid " + pid + "), not the game's host process");
		}

		process.Kill();
		context.Note("killed the host process " + pid);
		if (!process.WaitForExit(10_000))
		{
			throw new InvalidOperationException("the host process " + pid + " did not exit within 10 s");
		}

		await Task.Yield();
	}

	private static bool IsOutOfWorldAndSession(JsonElement state) =>
		IsTrue(state, "ok") && Text(state, "role") == "None"
		&& !IsTrue(state, "active") && !IsTrue(state, "inWorld") && !IsTrue(state, "sessionInWorld");

	private static async Task<int> ReadMemberBaselineCountAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var log = await context.MemberLogTailAsync("Captured world baseline", 1, cancellationToken).ConfigureAwait(false);
		if (Text(log, "ok") != "true" || !int.TryParse(Text(log, "count"), out var count))
		{
			throw new InvalidOperationException("the member's world baseline log could not be read: " + Raw(log));
		}

		return count;
	}

	private static async Task<JsonElement> WaitForStateAsync(
		CaseContext context,
		string url,
		Func<JsonElement, bool> until,
		TimeSpan budget,
		CancellationToken cancellationToken)
	{
		var deadline = DateTime.UtcNow + budget;
		var state = default(JsonElement);
		while (DateTime.UtcNow < deadline)
		{
			state = await context.Session.ActionAsync(url, "state", cancellationToken).ConfigureAwait(false);
			if (until(state))
			{
				return state;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(false);
		}

		return state;
	}

	internal static int HostPid(string path)
	{
		using var document = JsonDocument.Parse(File.ReadAllText(path));
		return document.RootElement.TryGetProperty("host", out var host)
			&& host.TryGetProperty("pid", out var pid)
			&& pid.ValueKind == JsonValueKind.Number
			? pid.GetInt32()
			: 0;
	}

	private static async Task<JsonElement?> FindItemAsync(CaseContext context, CancellationToken cancellationToken)
	{
		foreach (var type in new[] { "bandage", "lantern", "trashbag", "dogfood", "waterbottle" })
		{
			var reading = await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "find")).ConfigureAwait(false);
			if (Boolean(reading, "found") && Text(reading, "slot").Length > 0)
			{
				return reading;
			}
		}

		return await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", "bandage"), ("mode", "create")).ConfigureAwait(false);
	}

	private static string ReadMarkerId(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
		{
			return string.Empty;
		}

		var markers = items.EnumerateArray().Where(item => Text(item, "label") == CrashMarker && Text(item, "swatch") == "5").ToArray();
		return markers.Length == 1 ? Text(markers[0], "instanceId") : string.Empty;
	}

	private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

	private static bool IsTrue(JsonElement state, string property) =>
		state.ValueKind == JsonValueKind.Object
		&& state.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static bool IsTrue(JsonElement? state, string property) => state is { } value && IsTrue(value, property);

	/// <summary>The block value at each of the cells the scan named, host side, as one comparable string.</summary>
	private static async Task<string> ReadCellsAsync(CaseContext context, JsonElement? scan, CancellationToken cancellationToken)
	{
		var cells = scan is { } reading && reading.TryGetProperty("cells", out var list) ? list : default;
		if (cells.ValueKind != JsonValueKind.Array)
		{
			return string.Empty;
		}

		var text = new StringBuilder();
		foreach (var cell in cells.EnumerateArray())
		{
			var at = await context.RecipeAsync(
				"fingerprint-block",
				cancellationToken,
				("x", Text(cell, "x")),
				("y", Text(cell, "y")),
				("damage", "0")).ConfigureAwait(false);
			if (!Boolean(at, "ok") || Text(at, "block") is "" or "0")
			{
				return string.Empty;
			}
			if (text.Length > 0)
			{
				text.Append(';');
			}

			text.Append(Text(at, "cellX")).Append(',').Append(Text(at, "cellY")).Append('=').Append(Text(at, "block"));
		}

		return text.ToString();
	}

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString()
			: string.Empty;

	private static string Text(JsonElement element, string property) => Text((JsonElement?)element, property);

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string Raw(JsonElement? reading) => reading?.ToString() ?? "(null)";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
