using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Each player makes a local lab choice after the same native conversation.</summary>
internal sealed class LabPartyCase(LabPartyCase.Roster roster) : AcceptanceCase
{
	internal enum Roster { ChippedHost, ChippedGuest, BothChipped, BothUnchipped }

	public override string Name => roster switch
	{
		Roster.ChippedHost => "lab-chipped-host",
		Roster.ChippedGuest => "lab-chipped-guest",
		Roster.BothChipped => "lab-all-chipped",
		_ => "lab-all-unchipped",
	};

	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		await LayerStaging.LeaveEndingLabAsync(context, token, includeCargoLayer: true).ConfigureAwait(false);
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token)).ConfigureAwait(false);
		var descent = await context.RecipeAsync("stage-layer-descent", token, ("depth", "10")).ConfigureAwait(false);
		Require(descent?.GetProperty("ok").GetBoolean() == true, $"Laboratory descent failed: {descent}");
		var arrival = await Task.WhenAll(LastLayerGateCase.WaitForLayerAsync(context, token),
			LastLayerGateCase.WaitForLayerAsync(context, token, member: true)).ConfigureAwait(false);
		Require(arrival.All(state => state?.GetProperty("endLab").GetBoolean() == true), "Both players must arrive in the lab.");
		context.Note(await context.Session.CloseOurPanelAsync(token).ConfigureAwait(false));

		var host = new Participant(context, false, token);
		var guest = new Participant(context, true, token);
		var mixed = roster is Roster.ChippedHost or Roster.ChippedGuest;
		var chipped = roster == Roster.ChippedGuest ? guest : host;
		var free = roster == Roster.ChippedGuest ? host : guest;
		await Task.WhenAll(
			host.PrepareAsync(roster is Roster.ChippedGuest or Roster.BothUnchipped),
			guest.PrepareAsync(roster is Roster.ChippedHost or Roster.BothUnchipped)).ConfigureAwait(false);
		var speaking = await LastLayerGateCase.WaitForLabDialogueRenderingAsync(context, token).ConfigureAwait(false);
		Require(speaking.All(state => Hint(state) == ""), "Guidance obscured the researcher's dialogue.");
		foreach (var reading in speaking)
		{
			Require(!HasDuplicateDialogue(reading), "A remote story bubble overlapped the local conversation.");
		}
		var ready = await Task.WhenAll(host.AfterDialogueAsync(mixed), guest.AfterDialogueAsync(mixed)).ConfigureAwait(false);
		Require(ready.All(state => !Flag(state, "normal") && !Flag(state, "doingEscape") && !Flag(state, "frozen")),
			"Someone left before walking to the door.");
		if (mixed)
		{
			await CheckMixedAsync(chipped, free).ConfigureAwait(false);
		}
		else if (roster == Roster.BothChipped)
		{
			await guest.DoorAsync().ConfigureAwait(false);
			await guest.DismissAndWaitAsync().ConfigureAwait(false);
			await EndingCase.CheckStoryWaitAsync(context, member: true, token).ConfigureAwait(false);
			await host.WalkToDoorAndFinishAsync().ConfigureAwait(false);
			await Task.WhenAll(host.FinishAsync(), guest.FinishAsync()).ConfigureAwait(false);
		}
		else
		{
			Require(ready.All(state => Flag(state, "open") && !Flag(state, "blockItemUsage")), "Uniform escape was locked.");
			await guest.ShootAsync().ConfigureAwait(false);
			await Task.WhenAll(host.EscapingAsync(), guest.EscapingAsync()).ConfigureAwait(false);
			await host.FinishEscapeAsync(waiting: true).ConfigureAwait(false);
			await EndingCase.CheckStoryWaitAsync(context, member: false, token).ConfigureAwait(false);
			await guest.FinishEscapeAsync(waiting: false).ConfigureAwait(false);
			await Task.WhenAll(host.FinishAsync(), guest.FinishAsync()).ConfigureAwait(false);
		}
	}

	private static async Task CheckMixedAsync(Participant chipped, Participant free)
	{
		var denied = await free.ReadAsync("hit").ConfigureAwait(false);
		Require(!Flag(denied, "doingEscape") && !Flag(denied, "open") && Flag(denied, "blockItemUsage"),
			"An early hit entered escape.");
		await chipped.DoorAsync().ConfigureAwait(false);
		await free.WaitAsync("attack released", state => Flag(state, "open") && !Flag(state, "blockItemUsage")
			&& !Flag(state, "doingEscape") && Hint(state).Length > 0).ConfigureAwait(false);
		var left = await chipped.WaitAsync("local door note", state => Flag(state, "normal") && Flag(state, "note")
			&& !Flag(state, "simulated") && !Flag(state, "visible") && !Flag(state, "receipt")).ConfigureAwait(false);
		Require(Hint(left) == "", "Door guidance stayed over the personal note.");
		await free.ShootAsync().ConfigureAwait(false);
		await free.EscapingAsync().ConfigureAwait(false);
		await chipped.WatchAsync().ConfigureAwait(false);
		await free.FinishEscapeAsync(waiting: false).ConfigureAwait(false);
		await Task.WhenAll(chipped.FinishAsync(), free.FinishAsync()).ConfigureAwait(false);
	}

	private sealed class Participant(CaseContext context, bool guest, CancellationToken token)
	{
		private readonly string _side = guest ? "guest" : "host";

		private Task<JsonElement?> RecipeAsync(string recipe, string mode) => guest
			? context.MemberRecipeAsync(recipe, token, ("mode", mode))
			: context.RecipeAsync(recipe, token, ("mode", mode));

		internal async Task<JsonElement> ReadAsync(string mode)
		{
			var result = await RecipeAsync("lab-dialogue", mode).ConfigureAwait(false);
			return result ?? throw new AssertionException($"{_side} lab reading is missing.");
		}

		internal async Task PrepareAsync(bool unchipped)
		{
			// The same native switch a mod uses, after world creation and without changing the shared preset.
			var state = await ReadAsync(unchipped ? "remove" : "chip").ConfigureAwait(false);
			Require(Flag(state, "unchipped") == unchipped, $"{_side} did not change chip status.");
			await LastLayerGateCase.WalkIntoCutsceneAsync(context, guest, token).ConfigureAwait(false);
		}

		internal Task<JsonElement> AfterDialogueAsync(bool mixed) =>
			WaitAsync("after dialogue", state => Flag(state, "known") && Flag(state, "mixed") == mixed
				&& state.GetProperty("phase").GetString() is "ReadyToShoot" or "AwaitingDoor"
				&& (Hint(state).Length > 0) == mixed, async () =>
			{
				await context.Session.RecipeAtAsync(guest ? context.Session.MemberUrl : context.Session.HostUrl,
					"cutscene-skip", null, token).ConfigureAwait(false);
			}, 55);

		internal async Task DoorAsync()
		{
			var initial = await ReadAsync("read").ConfigureAwait(false);
			Require(!Flag(initial, "unchipped") && Flag(initial, "blockItemUsage"), "A chipped player's hands should remain locked.");
			var direction = initial.GetProperty("exitX").GetDouble() < initial.GetProperty("x").GetDouble() ? "left" : "right";
			var url = guest ? context.Session.MemberUrl : context.Session.HostUrl;
			try
			{
				await BodyMovement.KeyAsync(context, url, direction, "down", token).ConfigureAwait(false);
				await WaitAsync("walked through door", state => Flag(state, "normal")).ConfigureAwait(false);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await BodyMovement.KeyAsync(context, url, direction, "up", cleanup.Token).ConfigureAwait(false);
			}
		}


		internal async Task ShootAsync()
		{
			var shot = await RecipeAsync("lab-escape-state", "fire").ConfigureAwait(false);
			context.Read(_side + " fired", shot);
			Require(shot is { } state && Flag(state, "fired"), $"{_side} could not hit the researcher: {shot}");
		}

		internal Task<JsonElement> EscapingAsync() =>
			WaitAsync("escaping", state => Flag(state, "doingEscape") && !Flag(state, "blockItemUsage")
				&& state.GetProperty("phase").GetString() == "Escaping" && Hint(state) == "");

		private async Task DismissAsync()
		{
			await RecipeAsync("lab-biopod", "dismiss").ConfigureAwait(false);
		}

		internal Task<JsonElement> DismissAndWaitAsync() =>
			WaitAsync("waiting at door", state => state.GetProperty("outcome").GetInt32() == 1
				&& Flag(state, "waiting") && Flag(state, "frozen") && !Flag(state, "receipt"), DismissAsync);

		internal async Task WalkToDoorAndFinishAsync()
		{
			await DoorAsync().ConfigureAwait(false);
			await WaitAsync("door ending", state => state.GetProperty("outcome").GetInt32() == 1, DismissAsync).ConfigureAwait(false);
		}

		internal async Task WatchAsync()
		{
			await WaitAsync("personal receipt", state => state.GetProperty("outcome").GetInt32() == 1
				&& Flag(state, "receipt") && !Flag(state, "waiting"), DismissAsync).ConfigureAwait(false);
			await ReadAsync("watch").ConfigureAwait(false);
			await WaitAsync("spectating", state => Flag(state, "watching") && !Flag(state, "simulated")).ConfigureAwait(false);
		}

		internal async Task FinishEscapeAsync(bool waiting)
		{
			var note = await RecipeAsync("surface-ending", "escape-note").ConfigureAwait(false);
			Require(note is { } response && Flag(response, "ok"), $"{_side} could not open the escape note: {note}");
			try
			{
				await WaitAsync("escape ending", state => state.GetProperty("outcome").GetInt32() == 2
					&& (!waiting || (Flag(state, "waiting") && !Flag(state, "receipt") && Flag(state, "frozen"))), async () =>
				{
					await RecipeAsync("surface-ending", "advance").ConfigureAwait(false);
				}, 35).ConfigureAwait(false);
			}
			finally
			{
				using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				await context.Session.RecipeAtAsync(guest ? context.Session.MemberUrl : context.Session.HostUrl,
					"surface-ending", new Dictionary<string, string> { ["mode"] = "release" }, cleanup.Token).ConfigureAwait(false);
			}
		}

		internal Task<JsonElement> FinishAsync() =>
			WaitAsync("party finished", state => Flag(state, "finished") && Flag(state, "receipt") && !Flag(state, "watching"));

		internal async Task<JsonElement> WaitAsync(string label, Func<JsonElement, bool> ready,
			Func<Task>? advance = null, int seconds = 20)
		{
			var elapsed = Stopwatch.StartNew();
			using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
			JsonElement state;
			do
			{
				state = await ReadAsync("read").ConfigureAwait(false);
				if (ready(state))
				{
					context.Read(_side + " " + label, state);
					return state;
				}
				if (advance != null)
				{
					await advance().ConfigureAwait(false);
				}
			} while (elapsed.Elapsed.TotalSeconds < seconds && await poll.WaitForNextTickAsync(token).ConfigureAwait(false));

			context.Read(_side + " timeout " + label, state);
			throw new AssertionException($"{_side} did not reach {label}: {state}");
		}
	}

	private static bool HasDuplicateDialogue(JsonElement reading) =>
		reading.GetProperty("speakers").EnumerateArray().Any(speaker =>
			speaker.GetProperty("role").GetString() == "remote" && Flag(speaker, "speaking")
				&& !string.IsNullOrWhiteSpace(speaker.GetProperty("renderedLine").GetString()));

	private static bool Flag(JsonElement state, string key) =>
		state.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

	private static string Hint(JsonElement state) => state.GetProperty("StoryHint").GetString() ?? "";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
