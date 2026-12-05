using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Draw through the displayed backpack's native release, with the initial pickup staged.</summary>
internal sealed class MedicalBloodDrawCase : AcceptanceCase
{
	public override string Name => "medical-blood-draw";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Bag | CaseLeftovers.Hands | CaseLeftovers.Position | CaseLeftovers.Rules;

	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var host = context.Session.HostUrl;
		var member = context.Session.MemberUrl;
		await context.WaitForHostBodyAsync(cancellationToken).ConfigureAwait(false);
		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);
		var hostId = Text(await State(host, cancellationToken).ConfigureAwait(false), "steamId");
		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		Require(members.Length == 1 && hostId is not ("" or "0"), "blood draw needs one host and one member");
		context.Note(await context.Session.BringTheMemberBesideTheHostAsync(Name, cancellationToken,
			allowCloseWithoutSight: false, requireMemberSight: true).ConfigureAwait(false));
		var original = Text(await Recipe(host, "host-rules-read", cancellationToken).ConfigureAwait(false), "remoteBackpackAccess");
		Require(original is "allow" or "unconscious_or_dead" or "deny", "no original backpack rule to restore");
		try
		{
			await SetRule("allow", cancellationToken).ConfigureAwait(false);
			await Draw(host, member, hostId, members[0], 0).ConfigureAwait(false);
			await Draw(member, host, members[0], hostId, 250).ConfigureAwait(false);
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(10));
			await SetRule(original, cleanup.Token).ConfigureAwait(false);
		}

		async Task Draw(string actor, string donor, string actorId, string donorId, int initialMl)
		{
			var token = cancellationToken;
			var label = actor == host ? "host draw" : "member draw";
			var control = $"member.open_backpack.{ulong.Parse(donorId, CultureInfo.InvariantCulture):X}";
			var cleared = await Recipe(actor, "clear-carried", token, ("slots", "6")).ConfigureAwait(false);
			Require(True(cleared, "ok"), "could not make space for the fixture bag: " + cleared);
			var staged = await Probe(actor, "grant", token, ml: initialMl).ConfigureAwait(false);
			var id = Text(staged, "id");
			Require(True(staged, "ok") && id is not ("" or "0"), "could not stage the native bag: " + staged);
			var kernelBefore = await Await(() => Probe(host, "kernel", token, id),
				row => HeldBy(row, actorId, initialMl), "initial authoritative bag", token).ConfigureAwait(false);
			context.Read(label + " bag before", kernelBefore);
			var sight = await Recipe(actor, "visibility-read", token, ("target", donorId)).ConfigureAwait(false);
			Require(True(sight, "clear"), "no line of sight for " + label + ": " + sight);
			try
			{
				await Await(() => Recipe(actor, "close-wound-view", token), NativePanelsClosed, "closed native panels", token).ConfigureAwait(false);
				await context.Session.ActionAsync(actor, "open-window", token).ConfigureAwait(false);
				await Await(() => State(actor, token), row => HasControl(row, "tab.players"), "Players tab", token).ConfigureAwait(false);
				await Click(actor, "tab.players", token).ConfigureAwait(false);
				await Await(() => State(actor, token), row => HasControl(row, control), "teammate backpack control", token).ConfigureAwait(false);
				await Click(actor, control, token).ConfigureAwait(false);
				// The native ring eases to full scale on Unity frames; a boxed
				// client was still visibly opening (scale .891841) at the old limit.
				await Await(() => Probe(actor, "focus", token), row => Text(row, "focus") == donorId && True(row, "radial")
					&& True(row, "ready") && !True(row, "readOnly"), "live writable backpack", token,
					seconds: 24).ConfigureAwait(false);
				// Anchor the virtual pointer before creating the drag. Native HandleWhileDragging
				// closes the ring when its pointer starts far away, even when the view was open.
				var initialAim = await Probe(actor, "focus", token).ConfigureAwait(false);
				Require(InViewport(initialAim), "the opened view has no in-frame centre: " + initialAim);
				await MovePointer(initialAim).ConfigureAwait(false);
				var held = await Probe(actor, "hold", token, id).ConfigureAwait(false);
				Require(True(held, "ok") && Number(held, "ml") == initialMl && Number(held, "bloodMl") == initialMl, "wrong native bag or fill: " + held);
				var before = await Probe(donor, "body", token).ConfigureAwait(false);
				var actorBefore = await Probe(actor, "body", token).ConfigureAwait(false);
				Require(True(before, "alive") && True(before, "conscious") && Number(before, "blood") >= 60, "donor is not a healthy conscious fixture: " + before);
				var expected = Number(before, "blood") - (750 - initialMl) / 25d;
				var aim = await Await(async () =>
				{
					var point = await Probe(actor, "focus", token).ConfigureAwait(false);
					if (ReadyToAim(point) && InViewport(point))
					{
						await MovePointer(point).ConfigureAwait(false);
					}

					return await Probe(actor, "focus", token).ConfigureAwait(false);
				}, row => ReadyToAim(row) && True(row, "under") && InViewport(row), "the held bag and native centre under the pointer", token).ConfigureAwait(false);
				var mark = AcceptanceLog.Mark(context.HostLogPath);
				var release = await Recipe(actor, "drag-release", token, ("x", Text(aim, "x")), ("y", Text(aim, "y"))).ConfigureAwait(false);

				bool ReadyToAim(JsonElement? row) => Text(row, "drag") == id && Text(row, "focus") == donorId
					&& True(row, "radial") && True(row, "ready") && !True(row, "readOnly");
				async Task MovePointer(JsonElement? point)
				{
					var pointer = await Recipe(actor, "virtual-input", token, ("mode", "move"), ("x", Text(point, "x")), ("y", Text(point, "y")), ("button", "0")).ConfigureAwait(false);
					Require(True(pointer, "ok") && True(pointer, "installed"), "could not stage the centre pointer: " + pointer);
				}
				context.Read(label + " release", release);
				Require(True(release, "ok") && Text(release, "thrown").Length == 0 && Text(release, "after") == "none"
					&& Text(release, "centreUnderPointer") == "True" && Text(release, "mode") == "DisplayedBackpack"
					&& Text(release, "focusedSteamId") == donorId && Text(release, "casts").Split('|').Contains("RadialCenter"), "not a consumed native centre release: " + release);
				var commit = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, $"[ItemUse] blood draw {actorId} -> {donorId}, bag {id}: donor ",
					TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
				Require(commit is not null, "the host has no scoped settlement for this release");
				var kernelAfter = await Await(() => Probe(host, "kernel", token, id), row => HeldBy(row, actorId, 750), "settled authoritative bag", token).ConfigureAwait(false);
				var nativeAfter = await Await(() => Probe(actor, "bag", token, id), row => True(row, "ok") && Number(row, "ml") == 750
					&& Number(row, "bloodMl") == 750 && Number(row, "space") == 0, "settled native bag", token).ConfigureAwait(false);
				var donorAfter = await Await(() => Probe(donor, "body", token), row => True(row, "alive")
					&& Math.Abs(Number(row, "blood") - expected) < .35, "donor's own post-draw blood", token).ConfigureAwait(false);
				var actorAfter = await Probe(actor, "body", token).ConfigureAwait(false);
				Require(Math.Abs(Number(actorAfter, "blood") - Number(actorBefore, "blood")) < .5, "the operator's blood unexpectedly changed: " + actorAfter);
				context.Read(label + " donor before", before);
				context.Read(label + " donor after", donorAfter);
				context.Read(label + " authoritative bag after", kernelAfter);
				context.Read(label + " native bag after", nativeAfter);
				context.Note(commit!);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(14));
				var ct = cleanup.Token;
				try
				{
					await Probe(actor, "clear-drag", ct, id).ConfigureAwait(false);
					await context.Session.ActionAsync(actor, "close-window", ct).ConfigureAwait(false);
					// Closing is fixture cleanup, not part of the blood-draw verdict.
					// Call the existing close path on the view this draw opened rather
					// than waiting for a staged key edge while another panel may be modal.
					var closed = await Probe(actor, "close-view", ct, donorId).ConfigureAwait(false);
					Require(True(closed, "ok"), "could not close the staged remote view: " + closed);
					await Await(() => Probe(actor, "focus", ct), row => Text(row, "focus") == "0" && !True(row, "radial"), "closed backpack", ct).ConfigureAwait(false);
				}
				finally
				{
					await Recipe(actor, "virtual-input", ct, ("mode", "uninstall"), ("x", "0"), ("y", "0"), ("button", "0")).ConfigureAwait(false);
				}
			}
		}

		async Task SetRule(string value, CancellationToken token)
		{
			var result = await Recipe(host, "console-run", token, ("line", "/gamerule remote_backpack_access " + value)).ConfigureAwait(false);
			Require(True(result, "accepted"), "backpack rule command failed: " + result);
			await Await(() => Recipe(member, "host-rules-read", token), row => True(row, "announced") && Text(row, "remoteBackpackAccess") == value,
				"member backpack rule " + value, token).ConfigureAwait(false);
		}

		async Task Click(string url, string controlId, CancellationToken token) =>
			Require(True(await context.Session.ActionAsync(url, "click", token, ("-Control", controlId)).ConfigureAwait(false), "ok"), "could not click " + controlId);
		async Task<JsonElement?> State(string url, CancellationToken token) =>
			await context.Session.ActionAsync(url, "state", token).ConfigureAwait(false);
		Task<JsonElement?> Probe(string url, string mode, CancellationToken token, string id = "0", int ml = 0) =>
			Recipe(url, "blood-draw", token, ("mode", mode), ("id", id), ("ml", ml.ToString(CultureInfo.InvariantCulture)));
		Task<JsonElement?> Recipe(string url, string name, CancellationToken token, params (string Key, string Value)[] args) =>
			context.Session.RecipeAtAsync(url, name, args.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), token);
	}

	private static bool InViewport(JsonElement? row) => Number(row, "x") > 0 && Number(row, "x") < Number(row, "width") &&
		Number(row, "y") > 0 && Number(row, "y") < Number(row, "height");

	private static bool NativePanelsClosed(JsonElement? row) => True(row, "ok") &&
		Property(row, "woundView").ValueKind == JsonValueKind.False && Property(row, "crafting").ValueKind == JsonValueKind.False && Property(row, "trade").ValueKind == JsonValueKind.False;

	private static bool HeldBy(JsonElement? row, string owner, int ml) => True(row, "ok") && True(row, "bloodOnly") &&
		Text(row, "location") == "Carried" && Text(row, "owner") == owner && Number(row, "ml") == ml;

	private static bool HasControl(JsonElement? row, string id) => Property(row, "controls") is { ValueKind: JsonValueKind.Array } controls &&
		controls.EnumerateArray().Any(control => control.GetString() == id);

	private static async Task<JsonElement?> Await(Func<Task<JsonElement?>> read, Func<JsonElement?, bool> ready, string label,
		CancellationToken token, double seconds = 9)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
		var clock = Stopwatch.StartNew();
		JsonElement? last;
		do
		{
			last = await read().ConfigureAwait(false);
			if (ready(last))
			{
				return last;
			}
		} while (clock.Elapsed.TotalSeconds < seconds && await timer.WaitForNextTickAsync(token).ConfigureAwait(false));

		throw new AssertionException(label + " did not settle: " + last);
	}

	private static JsonElement Property(JsonElement? row, string key) =>
		row is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(key, out var property) ? property : default;
	private static bool True(JsonElement? row, string key) => Property(row, key).ValueKind == JsonValueKind.True;
	private static string Text(JsonElement? row, string key) => Property(row, key).ToString();
	private static double Number(JsonElement? row, string key) =>
		Property(row, key) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : double.NaN;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
