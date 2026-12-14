using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.ModExample;

/// <summary>
/// The example mod's console commands, in one place: the host-relayed echo (a command that runs on the host and answers the member who typed it), the local echo
/// that sends the mod's declared packet, and the weight dial for the attribute-declared dressing.
/// </summary>
/// <remarks>
/// Its own file because the console half is what a mod author copies first, and reading it should not mean scrolling past the item, liquid, tile and recipe
/// declarations. The registrations are still the framework's contract: a name, a description, a handler, parameters, an optional scope/aliases/usage — nothing the
/// mod invents.
/// </remarks>
internal static class ExampleConsoleCommands
{
	/// <summary>The weight the attribute-declared Example Dressing reports; the console dial below moves it.</summary>
	internal static float DeclaredWeight { get; private set; } = 1.5f;

	private static IModContext? s_context;

	/// <summary>Registers the mod's console surface. Called once from <c>Bind</c>.</summary>
	internal static void Register(IModContext context)
	{
		s_context = context;

		// The mixed half: a ModCommand is the flat delegate form and a ConsoleCommandDefinition carries the contract
		// (scope, parameters, aliases, usage). A mod may use either; the definition is the one that can be completed.
		context.Commands.Register(new ModCommand("whoami", c => $"requester:{c.RequesterSteamId}", isHostAction: true));

		context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"examplehost", "Ask the HOST to echo a line — the answer names who asked", HostEchoFromConsole,
			scope: CommandScope.HostRelayed,
			syntax: [new(CommandArgument.RemainingText("text"))],
			usage: "/examplehost <text>"));

		context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"exampleecho", "Send the example's declared echo packet", EchoFromConsole,
			syntax: [new(CommandArgument.RemainingText("text"))], usage: "/exampleecho <text>"));

		context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"exampleweight", "Set the weight the attribute-declared Example Dressing reports", SetDeclaredWeightFromConsole,
			syntax: [new(CommandArgument.Value("weight", CommandArgumentKind.Number, new FixedChoiceCompleter("0.5", "1"), "cuo.example.weight.hint"))],
			aliases: ["eweight"], usage: "/exampleweight <weight>"));

		// Each colour determines both the sizes offered and the sizes accepted.
		context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"exampledress", "Dress the example in a colour and a size - the sizes depend on the colour", DressFromConsole,
			syntax:
			[
				new(CommandArgument.Literal("red"), CommandArgument.Choice("size", "small", "large")),
				new(CommandArgument.Literal("green"), CommandArgument.Literal("medium")),
				new(CommandArgument.Literal("blue"), CommandArgument.Choice("size", "tiny", "huge")),
			],
			usage: "/exampledress <colour> <size>"));
	}

	private static ConsoleAnswer DressFromConsole(ICommandInvocation ctx)
	{
		var colour = ctx.Arguments[0].ToLowerInvariant();
		var size = ctx.Arguments[1].ToLowerInvariant();
		return ConsoleAnswer.Ok($"dressed the example in {colour} ({size})", "cuo.example.dress.ok", colour, size);
	}

	private static ConsoleAnswer HostEchoFromConsole(ICommandInvocation ctx)
	{
		var text = ctx.Arguments[0];
		s_context?.Logger.LogInformation("[Example] host echo for {Requester}: {Text}", ctx.RequesterSteamId, text);

		// The answer travels as a CATALOGUE KEY plus its arguments, so the member reads it in the member's own language.
		return ConsoleAnswer.Ok($"host echo for {ctx.RequesterSteamId}: {text}", "cuo.example.hostecho.answer", ctx.RequesterSteamId.ToString(), text);
	}

	private static ConsoleAnswer EchoFromConsole(ICommandInvocation ctx)
	{
		var text = ctx.Arguments[0];
		var value = ModValue.Text(text);

		// The packet is declared AnyMember + EveryOtherMember, so the sender's own copy never runs it: a guest reports it (the host and the other members run the
		// chain) and the host broadcasts it to the other members.
		var sent = ctx.Session.IsHost
			? s_context!.Packets.Broadcast(ExampleMod.EchoPacket, value)
			: s_context!.Packets.SendToHost(ExampleMod.EchoPacket, value);

		return sent
			? ctx.Session.IsHost
				? ConsoleAnswer.Ok($"Sent \"{text}\" to the other members.", "cuo.example.echo.broadcast", text)
				: ConsoleAnswer.Ok($"Sent \"{text}\" via the host.", "cuo.example.echo.sent", text)
			: ConsoleAnswer.Refused("Could not send the message. See the log.", "cuo.example.echo.refused");
	}

	private static ConsoleAnswer SetDeclaredWeightFromConsole(ICommandInvocation ctx)
	{
		if (ctx.Arguments.Count == 0
			|| !float.TryParse(ctx.Arguments[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var weight)
			|| !float.IsFinite(weight) || weight < 0f)
		{
			return ConsoleAnswer.Refused("Enter a finite, nonnegative weight.", "cuo.example.weight.invalid");
		}

		DeclaredWeight = weight;
		s_context!.Logger.LogInformation(
			"[Example] the declared dressing now reports weight {Weight}; the next item-table rebuild carries it.", weight);
		return ConsoleAnswer.Ok($"The dressing will weigh {weight} after the item table reloads.",
			"cuo.example.weight.set", weight.ToString(CultureInfo.InvariantCulture));
	}
}
