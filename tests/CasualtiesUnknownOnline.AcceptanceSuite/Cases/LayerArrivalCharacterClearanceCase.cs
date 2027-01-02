using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>Check the tenth-layer entrance with two different native character collider sizes.</summary>
internal sealed class LayerArrivalCharacterClearanceCase(bool replay = false) : AcceptanceCase
{
	private const int HostCharacter = 2;
	private const int MemberCharacter = 1;
	private const int TenthLayerDepth = 9;

	public override string Name => replay ? "layer-arrival-replay" : "layer-arrival-character-clearance";
	public override CaseCost Cost => CaseCost.NewWorld;
	public override bool StartsOwnWorld => true;
	public override bool LeavesTheRunChanged => true;

	public override async Task RunAsync(CaseContext context, CancellationToken token)
	{
		Require(!string.IsNullOrWhiteSpace(context.SaveRoot), "the layer-arrival character fixture needs isolated saves");
		try
		{
			await StartMixedCharacterRunAsync(context, replay ? "paradise" : "unchipped", token);
			await context.Session.CloseWindowAsync(context.Session.HostUrl, token);
			await context.Session.CloseWindowAsync(context.Session.MemberUrl, token);
			context.Note("waiting for both clients to settle on the first layer after mixed-character selection");
			var initial = await WaitForDepthAsync(context, 0, token);
			context.Read("host initial layer", initial[0]);
			context.Read("guest initial layer", initial[1]);
			Require(initial.All(state => state is { } reading && Flag(reading, "ok") && Number(reading, "biomeDepth") == 0
				&& !Flag(reading, "generating") && !Flag(reading, "regenerating") && Flag(reading, "worldExists")),
				"the fresh mixed-character run did not start in the first layer: host " + initial[0] + " guest " + initial[1]);
			for (var depth = 1; depth <= TenthLayerDepth; depth++)
			{
				await using var probe = replay && depth == TenthLayerDepth ? new LandingReplayProbe(context) : null;
				if (probe != null)
				{
					await probe.ArmAsync(token);
				}

				var command = await context.RecipeAsync("native-console-route", token, ("line", "skiplayer"));
				context.Read("host native skiplayer toward depth " + depth, command);
				Require(Flag(command, "ok") && command is { } answer
					&& answer.GetProperty("lastHistory").GetString() == "skiplayer",
					"the host's original console did not execute skiplayer: " + command);
				var pair = await WaitForDepthAsync(context, depth, token);
				context.Read("host layer depth " + depth, pair[0]);
				context.Read("guest layer depth " + depth, pair[1]);
				if (probe != null)
				{
					await probe.CompareAsync(token);
				}
			}

			var bodies = await Task.WhenAll(context.RecipeAsync("body-read", token), context.MemberRecipeAsync("body-read", token));
			context.Read("host tenth-layer body", bodies[0]);
			context.Read("guest tenth-layer body", bodies[1]);
			var hostBody = Body(bodies[0]);
			var guestBody = Body(bodies[1]);
			Require(Flag(bodies[0], "inWorld") && Flag(bodies[1], "inWorld")
				&& Flag(hostBody, "standing") && Flag(guestBody, "standing"),
				"both different-sized characters must be standing in layer 10: host " + bodies[0] + " guest " + bodies[1]);

			var characters = await Task.WhenAll(context.RecipeAsync("character-read", token), context.MemberRecipeAsync("character-read", token));
			context.Read("host tenth-layer character", characters[0]);
			context.Read("guest tenth-layer character", characters[1]);
			Require(Number(characters[0], "charType") == HostCharacter && Number(characters[1], "charType") == MemberCharacter,
				"the layer 10 fixture did not retain its Dune/Milky pair: host " + characters[0] + " guest " + characters[1]);

			var hostX = hostBody.GetProperty("positionX").GetDouble();
			var hostY = hostBody.GetProperty("positionY").GetDouble();
			var guestX = guestBody.GetProperty("positionX").GetDouble();
			var guestY = guestBody.GetProperty("positionY").GetDouble();
			Require(Math.Abs(hostX - guestX) <= 0.1 && Math.Abs(hostY - guestY) <= 0.5,
				"the tenth-layer entrances diverged: host (" + hostX + ", " + hostY + ") guest (" + guestX + ", " + guestY + ")");

			var clearances = await WaitForClearanceAsync(context, token);
			context.Read("host tenth-layer spawn clearance", clearances[0]);
			context.Read("guest tenth-layer spawn clearance", clearances[1]);
			Require(clearances.All(reading => reading is { } item && Flag(item, "ok") && Number(item, "depth") == TenthLayerDepth
				&& Flag(item, "ground") && !Flag(item, "blocked")),
				"a layer 10 body was not grounded with a clear standing collider: host " + clearances[0] + " guest " + clearances[1]);

			var fingerprints = await Task.WhenAll(context.RecipeAsync("world-fingerprint", token),
				context.MemberRecipeAsync("world-fingerprint", token));
			context.Read("host tenth-layer terrain", fingerprints[0]);
			context.Read("guest tenth-layer terrain", fingerprints[1]);
			Require(Flag(fingerprints[0], "ok") && Flag(fingerprints[1], "ok")
				&& fingerprints[0] is { } hostTerrain && fingerprints[1] is { } guestTerrain
				&& hostTerrain.GetProperty("fingerprint").GetString() == guestTerrain.GetProperty("fingerprint").GetString(),
				"the tenth-layer terrain differs across clients: host " + fingerprints[0] + " guest " + fingerprints[1]);
		}
		finally
		{
			await RestoreMenuSelectionsAsync(context);
		}
	}

	internal static async Task StartMixedCharacterRunAsync(CaseContext context, string preset, CancellationToken token)
	{
		await context.Session.LeaveMemberSessionAndWorldAsync(token);
		context.Note(await context.Session.EnsureHostSessionAsync(token));
		var memberSession = Task.Run(async () =>
		{
			await context.Session.ClearMemberSessionAsync(token);
			return await context.Session.EnsureMemberSessionAsync(token);
		}, token);

		var picker = await CharacterChoiceCase.WaitForPickerAsync(context, token);
		context.Read("host native character picker", picker);
		var buttons = Text(picker, "buttons").Split(',');
		var tooltips = Text(picker, "tooltips").Split(',');
		Require(Flag(picker, "hasInstance") && buttons.Length == 3 && buttons.All(value => value == "true")
			&& tooltips.Length == 3 && tooltips.All(value => value == "false"),
			"the host's native multiplayer picker did not offer all three characters: " + picker);

		var hostPick = await context.Session.ActionAsync(context.Session.HostUrl, "pick-character", token,
			("-Argument", HostCharacter.ToString(CultureInfo.InvariantCulture)));
		context.Read("host native character selection", hostPick);
		Require(Flag(hostPick, "ok") && Flag(hostPick, "instance") && Number(hostPick, "selected") == HostCharacter,
			"the native host picker did not select Dune: " + hostPick);

		context.Note(await memberSession);
		context.Note(await context.Session.RequestHostStartAsync(token, preset));
		var memberPick = await CharacterChoiceCase.ConfirmMemberChoiceAsync(context, MemberCharacter, token);
		context.Read("guest native character confirmation", memberPick);
		Require(Flag(memberPick, "visible") && Flag(memberPick, "confirmed") && Number(memberPick, "selected") == MemberCharacter,
			"the guest did not confirm Milky through the visible native picker: " + memberPick);

		await context.Session.WaitForMemberInCurrentRunAsync(token);
		await Task.WhenAll(context.WaitForHostBodyAsync(token), context.WaitForMemberBodyAsync(token));
	}

	private static async Task<JsonElement?[]> WaitForDepthAsync(CaseContext context, int depth, CancellationToken token)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var deadline = Stopwatch.StartNew();
		JsonElement?[] states;
		do
		{
			states = await Task.WhenAll(context.RecipeAsync("layer-state", token), context.MemberRecipeAsync("layer-state", token));
			if (states.All(state => state is { } reading && Flag(reading, "ok") && Number(reading, "biomeDepth") == depth
				&& !Flag(reading, "generating") && !Flag(reading, "regenerating") && Flag(reading, "worldExists")))
			{
				return states;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(45) && await tick.WaitForNextTickAsync(token));

		throw new AssertionException("the host and guest did not settle on layer depth " + depth
			+ ": host " + states[0] + " guest " + states[1]);
	}

	private static async Task<JsonElement?[]> WaitForClearanceAsync(CaseContext context, CancellationToken token)
	{
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
		var deadline = Stopwatch.StartNew();
		JsonElement?[] clearances;
		do
		{
			clearances = await Task.WhenAll(context.RecipeAsync("spawn-clearance", token), context.MemberRecipeAsync("spawn-clearance", token));
			if (clearances.All(reading => reading is { } item && Flag(item, "ok") && Number(item, "depth") == TenthLayerDepth
				&& Flag(item, "ground") && !Flag(item, "blocked")))
			{
				return clearances;
			}
		}
		while (deadline.Elapsed < TimeSpan.FromSeconds(10) && await tick.WaitForNextTickAsync(token));

		return clearances;
	}

	internal static async Task RestoreMenuSelectionsAsync(CaseContext context)
	{
		using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
		try
		{
			await context.Session.LeaveMemberSessionAndWorldAsync(cleanup.Token);
		}
		catch (Exception exception)
		{
			context.Note("guest could not be returned to the menu before character reset: " + exception.Message);
		}

		try
		{
			var host = await context.Session.ActionAsync(context.Session.HostUrl, "state", cleanup.Token);
			if (Flag(host, "inWorld"))
			{
				await context.Session.ActionAsync(context.Session.HostUrl, "leave-world", cleanup.Token);
				if (!await context.Session.WaitWorldExitAsync(context.Session.HostUrl, cleanup.Token))
				{
					context.Note("host did not return to the menu before character reset");
				}
			}
		}
		catch (Exception exception)
		{
			context.Note("host could not be returned to the menu before character reset: " + exception.Message);
		}

		foreach (var (role, url) in new[] { ("host", context.Session.HostUrl), ("guest", context.Session.MemberUrl) })
		{
			try
			{
				var reset = await context.Session.ActionAsync(url, "pick-character", cleanup.Token, ("-Argument", "0"));
				if (!Flag(reset, "ok") || Number(reset, "selected") != 0)
				{
					context.Note(role + " default character reset was not confirmed: " + reset);
				}
			}
			catch (Exception exception)
			{
				context.Note(role + " default character reset could not run: " + exception.Message);
			}
		}
	}

	private static JsonElement Body(JsonElement? state) => state is { } reading && reading.TryGetProperty("localBody", out var body)
		? body
		: throw new AssertionException("a client did not report its local body: " + state);

	private static string Text(JsonElement? state, string key) => state is { ValueKind: JsonValueKind.Object } row
		&& row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString() ?? string.Empty
			: string.Empty;

	private static int Number(JsonElement? state, string key) => state is { ValueKind: JsonValueKind.Object } row
		&& row.TryGetProperty(key, out var value) && value.TryGetInt32(out var number) ? number : -1;

	private static bool Flag(JsonElement? state, string key) => state is { ValueKind: JsonValueKind.Object } row
		&& row.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new AssertionException(message);
		}
	}
}
