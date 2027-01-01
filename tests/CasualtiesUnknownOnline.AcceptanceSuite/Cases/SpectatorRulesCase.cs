using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.RemoteInventoryFixture;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Use the non-cheat HUD as an ordinary member, then exercise the host override.</summary>
internal sealed class SpectatorRulesCase : AcceptanceCase
{
	public override string Name => "spectator-rules";
	public override CaseLeftovers Leaves => CaseLeftovers.Body | CaseLeftovers.Rules | CaseLeftovers.Position;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		var run = context.Session;
		var fixture = new RemoteInventoryFixture(context);
		var host = run.HostUrl;
		var guest = run.MemberUrl;
		Require(!string.IsNullOrEmpty(context.SaveRoot), "requires a disposable world");
		await context.WaitForCustodyAsync(token);
		var original = await fixture.ReadAsync(host, "host-rules-read", token);
		var changes = new HashSet<string>();
		var subject = "@a[id=" + context.MemberId + "]";
		try
		{
			foreach (var side in new[] { host, guest })
			{
				await run.CloseWindowAsync(side, token);
				await fixture.ReadAsync(side, "console-close", token);
			}
			await Set("allowMemberCheatVerbs", false);
			await Set("allowVoluntaryWake", true);
			await Set("allowSpectating", true);
			await Set("allowSpectatorFreeCamera", false);
			await Set("spectatorMirrorEffects", true);
			await Command(host, "/heal @a");
			await View(guest, x => Flag(x, "conscious") && !Flag(x, "canWatch"), "healthy member");
			var independent = await Command(guest, "/freecam");
			Require(Text(independent, "key") == "cheat.refused.switch_closed", "independent free camera " + independent);
			await Nap(guest, "prepare-nap");
			await Nap(guest, "nap");
			await View(guest, x => Flag(x, "sleeping") && Flag(x, "canWatch"), "native nap");
			await ClickHudAsync(fixture, guest, "Watch teammate", "观战队友", token);
			var watch = await View(guest, x => Following(x) && Flag(x, "sleeping") && Flag(x, "mirror"), "nap follow");
			Require(!Flag(watch, "canFreeFly") && !Flag(watch, "command"), "ordinary watch bypassed the host");
			var refused = await Command(guest, "/spectate freefly on");
			Require(Text(refused, "key") == "spectator.answer.freefly_disabled", "free camera refusal " + refused);
			var native = await Command(guest, "/freecam");
			Require(Text(native, "key") == "spectator.answer.freefly_disabled", "native camera bypassed rules " + native);
			await ClickHudAsync(fixture, guest, "Return", "返回自身", token);
			await View(guest, x => Released(x) && Flag(x, "sleeping"), "back without waking");
			await ClickHudAsync(fixture, guest, "Watch teammate", "观战队友", token);
			await ClickHudAsync(fixture, guest, "Wake up", "现在醒来", token);
			await View(guest, x => !Flag(x, "sleeping"), "wake action ended sleep");
			await View(guest, x => Released(x) && !Flag(x, "sleeping") && Flag(x, "conscious"), "wake while following");

			await Nap(guest, "forced");
			await ClickHudAsync(fixture, guest, "Watch teammate", "观战队友", token);
			await Set("allowSpectatorFreeCamera", true);
			await Force(host, "0", "24");
			await View(guest, x => Following(x) && Flag(x, "crisis") && Number(x, "blackAmount") > 0.3f, "target blackout and sound");
			await Set("spectatorMirrorEffects", false);
			await View(guest, x => Following(x) && Clean(x), "effects off while following");
			await Set("spectatorMirrorEffects", true);
			await View(guest, x => Flag(x, "crisis") && Number(x, "blackAmount") > 0.3f, "effects restored");
			await ClickHudAsync(fixture, guest, "Free camera", "自由镜头", token);
			var free = await View(guest, x => Flag(x, "free") && Clean(x), "free view clears target effects");
			try
			{
				await fixture.ReadAsync(guest, "virtual-key", token, ("key", "RightArrow"), ("down", "1"));
				await View(guest, x => Flag(x, "free") && Clean(x) && Math.Abs(Number(x, "cameraX") - Number(free, "cameraX")) > 1f,
					"camera actually moved");
			}
			finally
			{
				await fixture.ReadAsync(guest, "virtual-key", CancellationToken.None, ("key", "RightArrow"), ("down", "0"));
			}
			await Set("allowSpectatorFreeCamera", false);
			await View(guest, x => Following(x) && !Flag(x, "free") && Flag(x, "crisis"), "free revoked");
			await Set("allowSpectating", false);
			await View(guest, x => Released(x) && Flag(x, "sleeping") && !Flag(x, "canWatch"), "observation revoked");
			await Command(host, "/heal @a");
			await Nap(guest, "awake");
			await Nap(host, "awake");
			await Set("allowSpectating", true);
			await Force(guest, "0", "24");
			await ClickHudAsync(fixture, guest, "Watch teammate", "观战队友", token);
			await View(guest, x => Following(x) && !Flag(x, "conscious") && !Flag(x, "sleeping"), "unconscious follow");
			await Command(host, "/heal @a");
			await View(guest, x => Released(x) && Flag(x, "conscious"), "recovered");

			await Command(host, "/kill " + subject);
			await View(guest, x => Flag(x, "deathScreen") && !Flag(x, "alive"), "death screen");
			await ClickHudAsync(fixture, guest, "receipt", "receipt", token);
			await ClickHudAsync(fixture, guest, "Watch the others (spectator mode)", "观看其他人（观察者模式）", token);
			await View(guest, x => Following(x) && !Flag(x, "deathScreen"), "dead member following");
			await Command(host, "/heal @a");
			await View(guest, x => Released(x) && Flag(x, "alive") && !Flag(x, "deathScreen"), "revived");

			await Nap(host, "voluntary");
			await ClickHudAsync(fixture, host, "Watch teammate", "观战队友", token);
			await View(host, Following, "ordinary host follow");
			await Command(host, "/gamemode spectator");
			await Set("allowSpectating", false);
			await Nap(host, "awake");
			await Command(host, "/freecam");
			await View(host, x => Flag(x, "command") && Flag(x, "free") && Clean(x), "command takes priority");
			await Command(host, "/gamemode survivor");
			await View(host, x => Released(x) && !Flag(x, "canWatch"), "override released");
			await Set("allowSpectating", true);
			await Nap(host, "forced");
			await ClickHudAsync(fixture, host, "Watch teammate", "观战队友", token);
			await View(host, Following, "before target loss");
			await Command(host, "/kill " + subject);
			await View(host, x => Released(x) && !Flag(x, "canWatch"), "lost target");
			await Command(host, "/heal @a");
			context.Note("Ordinary follow, clean free camera, recovery, death, target loss and explicit override passed.");
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
			await Command(host, "/gamemode survivor", cleanup.Token);
			await Command(host, "/heal @a", cleanup.Token);
			foreach (var side in new[] { host, guest })
			{
				await fixture.ReadAsync(side, "sleep-wake-probe", cleanup.Token, ("mode", "awake"));
			}
			foreach (var key in changes)
			{
				await Command(host, "/gamerule " + key + " " + Text(original, key).ToLowerInvariant(), cleanup.Token);
			}
		}

		Task<JsonElement> Command(string side, string line, CancellationToken? ct = null) =>
			fixture.ReadAsync(side, "console-run", ct ?? token, ("line", line));

		async Task Set(string key, bool value)
		{
			changes.Add(key);
			await Command(host, "/gamerule " + key + (value ? " true" : " false"));
			await UntilAsync(() => fixture.ReadAsync(guest, "host-rules-read", token), x => Flag(x, key) == value, key, token);
		}

		Task<JsonElement> Nap(string side, string mode) => fixture.ReadAsync(side, "sleep-wake-probe", token, ("mode", mode));

		Task<JsonElement> Force(string side, string consciousness, string brain) =>
			fixture.ReadAsync(side, "body-force", token, ("sleep", "0"), ("consciousness", consciousness), ("energy", "0"),
				("brainHealth", brain), ("badSleepAmount", "-1"), ("idleTime", "-1"), ("intelligence", "-1"),
				("heartRate", "-1"), ("bloodPressure", "-1"), ("bloodOxygen", "-1"), ("strength", "-1"));

		async Task<JsonElement> View(string side, Func<JsonElement, bool> ready, string label)
		{
			var state = await UntilAsync(() => fixture.ReadAsync(side, "spectator-read", token),
				x => ready(x) && WithinWorld(x), label, token);
			context.Read((side == host ? "host " : "member ") + label, state);
			return state;
		}
	}

	internal static async Task ClickHudAsync(RemoteInventoryFixture fixture, string side, string en, string zh, CancellationToken token)
	{
		var previous = default(JsonElement);
		await UntilAsync(() => fixture.ReadAsync(side, "spectator-read", token), s =>
		{
			var current = s.GetProperty("controls").EnumerateObject().FirstOrDefault(k => k.Name == en || k.Name == zh).Value;
			var stable = current.ValueKind == JsonValueKind.Array && previous.ValueKind == JsonValueKind.Array
				&& Math.Abs(current[0].GetSingle() - previous[0].GetSingle()) < 1
				&& Math.Abs(current[1].GetSingle() - previous[1].GetSingle()) < 1;
			previous = current;
			return stable;
		}, en, token);
		var point = previous;
		var x = point[0].GetSingle().ToString("0", CultureInfo.InvariantCulture);
		var y = point[1].GetSingle().ToString("0", CultureInfo.InvariantCulture);
		Task<JsonElement> Pointer(string mode) => fixture.ReadAsync(side, "virtual-input", CancellationToken.None,
			("mode", mode), ("x", x), ("y", y), ("button", "0"));
		try
		{
			await Pointer("move");
			await Pointer("press");
			var pressed = await fixture.ReadAsync(side, "spectator-read", token);
			await UntilAsync(() => fixture.ReadAsync(side, "spectator-read", token),
				s => Number(s, "frame") > Number(pressed, "frame") + 1, "pressed " + en, token);
		}
		finally
		{
			await Pointer("release");
			await Pointer("uninstall");
		}
	}

	private static bool Clean(JsonElement x) => !Flag(x, "mirror") && !Flag(x, "crisis") && !Flag(x, "ecgActive")
		&& Number(x, "blackAmount") == 0f && Number(x, "consciousnessFadeAlpha") == 0f && Number(x, "vignetteAlpha") == 0f
		&& Number(x, "shaderBrainDamage") == 0f && Number(x, "shaderPain") == 0f && Number(x, "shaderBlur") == 0f;

	private static bool Flag(JsonElement x, string key) => x.GetProperty(key).GetBoolean();

	internal static bool WithinWorld(JsonElement x) =>
		Math.Abs(Number(x, "cameraX")) <= Number(x, "limitX") + 0.05
		&& Math.Abs(Number(x, "cameraY")) <= Number(x, "limitY") + 0.05
		&& !Flag(x, "parkedLineInView");

	private static bool Following(JsonElement x) => Flag(x, "gateActive") && Flag(x, "hudBodyIsWound")
		&& !Flag(x, "woundBodyIsCamera") && Text(x, "watching") != "0";

	private static bool Released(JsonElement x) => !Flag(x, "gateActive") && !Flag(x, "spectator")
		&& !Flag(x, "crisis") && !Flag(x, "mirror") && Text(x, "watching") == "0" && Flag(x, "woundBodyIsCamera");
}
