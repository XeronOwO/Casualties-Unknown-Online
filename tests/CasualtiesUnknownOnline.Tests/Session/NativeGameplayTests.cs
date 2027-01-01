using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;
using static CasualtiesUnknownOnline.Tests.Session.NativeGameplayFixture;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class NativeGameplayTests
{
	[Fact]
	public void ADeclaredPositionUsesOnlyTheIssuersViewAndOnlyOnTheSelectedSyntax()
	{
		var (_, guest, _) = Pair();
		var view = Port(guest);
		var input = new WorldCommandCompletion(view, null);
		var target = CommandArgument.Value("point", CommandArgumentKind.WorldPosition).Optional();
		var position = new ConsoleCommandTree([CommandArgument.Literal("at"), target]);
		IReadOnlyList<string> tokens = ["mod", "at"];
		Assert.False(input.ExpandPositions(position, ref tokens));
		view.Pointer = new NetVector2(-3.25f, 16);
		tokens = ["mod", "at"];
		Assert.True(input.ExpandPositions(position, ref tokens));
		Assert.Equal("-3.25,16.0", tokens[2]);
		tokens = ["mod", "at", "player"];
		Assert.True(input.ExpandPositions(position, ref tokens));
		Assert.Equal("0.0,0.0", tokens[2]);
		tokens = ["mod", "at", "1,2"];
		Assert.True(input.ExpandPositions(position, ref tokens));
		Assert.Equal("1,2", tokens[2]);
		tokens = ["mod", "say", "cursor"];
		var text = new ConsoleCommandTree([CommandArgument.Literal("say"), CommandArgument.Value("message")]);
		Assert.True(input.ExpandPositions(text, ref tokens));
		Assert.Equal("cursor", tokens[2]);
	}

	[Fact]
	public void NativeUtilityRepliesUseTheSamePlayerButTheFirstCheatWarningIsASystemNotice()
	{
		var (_, guest, _) = Pair();
		var native = new NativeConsoleInput();
		native.Bind(Console(guest));
		native.ShowAchievementWarning();
		var warning = Console(guest).Lines[^1];
		Assert.Equal(ConsoleLineKind.Info, warning.Kind);
		Assert.Equal("cheat.achievements_disabled", warning.Key);
		Assert.Null(warning.Issuer);
	}

	[Fact]
	public void EveryNativeRuntimeCommandHasAnExplicitSessionRoute()
	{
		var (host, _, _) = Pair();
		var console = (CommandConsoleService)Console(host);
		var native = new NativeConsoleInput();
		native.Bind(console);
		var root = new DirectoryInfo(AppContext.BaseDirectory);
		while (root is not null && !File.Exists(Path.Combine(root.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			root = root.Parent;
		}

		var census = File.ReadAllText(Path.Combine(root!.FullName, "docs", "design", "mechanics", "console.md"));
		var rows = Regex.Matches(census, @"^\| `([a-z0-9]+)` \(ConsoleScript.cs:.*$", RegexOptions.Multiline);
		Assert.Equal(48, rows.Select(row => row.Groups[1].Value).Distinct().Count());
		foreach (Match row in rows)
		{
			var name = row.Groups[1].Value;
			var local = native.ShouldRunNativeLocalCommand(name, false);
			if (name is "dunemode" or "spawncharacter")
			{
				Assert.Contains("Unavailable online", row.Value, StringComparison.Ordinal);
				Assert.False(local || console.OwnsCommandName(name), name);
				continue;
			}

			Assert.True(local ^ console.OwnsCommandName(name), name);
			Assert.DoesNotContain("Unknown-command", row.Value);
			Assert.Equal(local, row.Value.Contains("Native local", StringComparison.Ordinal));
		}
	}

	[Theory]
	[InlineData("coagulate")]
	[InlineData("amputate head")]
	[InlineData("reattach leftarm")]
	[InlineData("resetskills")]
	[InlineData("addxp str 25")]
	[InlineData("setbodyfield thirst 5")]
	[InlineData("setlimbfield head health 12")]
	[InlineData("addliquid water 30")]
	[InlineData("starterkit")]
	[InlineData("talk two words")]
	[InlineData("locate wall 1")]
	[InlineData("fullbright")]
	public void ImplicitOwnerIsTheGuestEvenThroughANativeBind(string command)
	{
		var (host, guest, _) = Pair();
		var native = new NativeConsoleInput();
		native.Bind(Console(guest));
		Assert.True(native.Execute(command.Split(' ')));
		Assert.Equal([command], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		Assert.Null(Console(guest).Lines[^1].Issuer);
		Assert.Equal(ConsoleLineKind.Success, Console(guest).Lines[^1].Kind);
	}

	[Fact]
	public void SelectorsAndAliasesUseOnePermissionAndOneIssuer()
	{
		var (host, guest, _) = Pair();
		Assert.True(Console(guest).TryExecute($"/xp player-{HostId} str 10"));
		Assert.Equal(["addxp str 10"], Port(host).Actions);
		Assert.Equal($"Applied /addxp to player-{HostId}.", Console(guest).Lines[^1].Text);
		Assert.True(Console(host).TryExecute("/coagulate @a"));
		Assert.Equal(["addxp str 10", "coagulate"], Port(host).Actions);
		Assert.Equal(["coagulate"], Port(guest).Actions);
		Assert.False(Console(guest).TryExecute("/saveandquit"));
		Assert.True(Console(host).TryExecute("/nukeplayerprefs"));
		Assert.Equal(2, Port(host).Actions.Count);
	}

	[Theory]
	[InlineData("dunemode", true)]
	[InlineData("DuneMode", false)]
	[InlineData("spawncharacter", true)]
	[InlineData("SpawnCharacter", false)]
	public void RetiredCommandsCannotRunOrAdvertiseThemselvesOnline(string name, bool grant)
	{
		var (host, guest, _) = Pair(grant);
		foreach (var peer in new[] { host, guest })
		{
			var console = (CommandConsoleService)Console(peer);
			var native = new NativeConsoleInput();
			native.Bind(console);
			Assert.False(console.TryExecute("/" + name));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.False(native.ShouldRunNativeLocalCommand(name, false));
			Assert.False(native.ShouldRunNativeLocalCommand(name, true));
			Assert.False(native.Execute([name]));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.DoesNotContain(console.Commands, command => command.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(console.Suggest("/" + name[..4]), row => row.Text.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.DoesNotContain(console.Suggest("/help " + name[..4]), row => row.Text.Equals(name, StringComparison.OrdinalIgnoreCase));
			Assert.True(console.TryExecute("/help " + name));
			Assert.Equal("console.command.unknown", console.Lines[^1].Key);
			Assert.False(NativeGameplayPolicy.ValidOwnerAction(name.ToLowerInvariant(), []));
			Assert.Equal(0, NativeGameplayPolicy.PositionIndex(name.ToLowerInvariant()));
			Assert.Empty(console.Suggest("/" + name + " "));
			Assert.Empty(Port(peer).Actions);
		}
	}

	[Fact]
	public void DestructiveLocalActionRequiresConfirmationAndCannotBeSentToAnotherPlayer()
	{
		// Only the in-memory recording port is installed. No game preferences are accessed.
		var (host, guest, _) = Pair();
		foreach (var line in new[] { "/nukeplayerprefs", "/nukeplayerprefs *", "/nukeplayerprefs key", "/nukeplayerprefs @a key --confirm" })
		{
			Assert.True(Console(guest).TryExecute(line));
			Assert.Equal("native.confirm_preferences", Console(guest).Lines[^1].Key);
		}

		Assert.Empty(Port(guest).Actions);
		Assert.True(Console(guest).TryExecute("/nukeplayerprefs key --confirm"));
		Assert.True(Console(guest).TryExecute("/nukeplayerprefs * --confirm"));
		Assert.Equal(["nukeplayerprefs key", "nukeplayerprefs"], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		Assert.False(NativeGameplayPolicy.ValidOwnerAction("nukeplayerprefs", []));
		Assert.False(NativeGameplayPolicy.ValidOwnerAction("nukeplayerprefs", ["key"]));
		var before = Console(guest).Lines.Count;
		Assert.True(Console(host).TryExecute("/nukeplayerprefs private-key --confirm"));
		Assert.Equal(before, Console(guest).Lines.Count);
	}

	[Fact]
	public void UngrantedSpeakerCannotChangeAnybodyElsesState()
	{
		var (host, guest, _) = Pair(grant: false);
		foreach (var line in new[] { "/xp @a int 1", "/coagulate", "/talk @a message", "/nukeplayerprefs * --confirm", "/explode 0,1" })
		{
			Assert.Equal(line.StartsWith("/talk", StringComparison.Ordinal), Console(guest).TryExecute(line));
			Assert.Equal(ConsoleLineKind.Error, Console(guest).Lines[^1].Kind);
		}

		Assert.True(Console(guest).TryExecute("/talk greetings"));
		Assert.Equal(["talk greetings"], Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}

	[Theory]
	[InlineData("/spawncategory med", "medical")]
	[InlineData("/spawncategory medical cu", "cursor")]
	[InlineData("/spawn bandage r", "random")]
	[InlineData("/spawn casualties_unknown:bandage r", "random")]
	[InlineData("/spawn beartrap cu", "cursor")]
	[InlineData("/summon entity beartrap pl", "player")]
	[InlineData("/explode p", "player")]
	[InlineData("/xp st", "str")]
	[InlineData("/experience @s re", "res")]
	[InlineData("/addxp @", "@a")]
	[InlineData("/timescale 2", "20")]
	[InlineData("/setlimbfield head h", "health")]
	[InlineData("/setlimbfield @s head h", "health")]
	public void NativeArgumentsCompleteInTheirOwnSlot(string line, string word)
	{
		var (_, guest, _) = Pair();
		var source = (CommandConsoleService)Console(guest);
		Assert.Contains(source.Suggest(line), match => match.Text == word);
	}

	[Fact]
	public void TimeScaleObeysTheManualSpeedRuleEvenForTheHost()
	{
		var (host, guest, _) = Pair();
		foreach (var node in new[] { host, guest })
		{
			Assert.True(Console(node).TryExecute("/timescale 5"));
			Assert.Equal("native.speed", Console(node).Lines[^1].Key);
			Assert.Empty(Port(node).Actions);
		}
	}

	[Fact]
	public void GuestPointerIsResolvedOnlyForSupportedCommands()
	{
		var (host, guest, _) = Pair();
		Port(guest).Pointer = new(2.25f, -5f);
		Assert.True(Console(guest).TryExecute("/explode cursor 1-2"));
		Assert.True(Console(guest).TryExecute("/floodfill cursor 4"));
		Assert.False(Console(guest).TryExecute("/spawncharacter 2 cursor"));
		Assert.Equal("console.command.unknown", Console(guest).Lines[^1].Key);
		Assert.Equal(["explode 2.25,-5.0 1-2", "floodfill 2.25,-5.0 4"], Port(host).Actions);
		Assert.Equal(["2.25,-5.0 1-2"], Port(guest).BlastEffects);
		Assert.Empty(Port(guest).Actions);
	}

	[Fact]
	public void LayerChangeSupportsOffAndRejectsInvalidStatesWithoutSendingNativeInstructions()
	{
		var (host, guest, _) = Pair();
		var console = (CommandConsoleService)Console(guest);
		Assert.Contains(console.Suggest("/applylayermodifier 1"), row => row.Text == "10" && row.DisplayText!.Contains("Solar"));
		Assert.Contains(console.Suggest("/applylayermodifier 10 "), row => row.Text == "false");
		foreach (var invalid in new[] { "-1", "19", "10 bad", "10 true false" })
		{
			Assert.True(console.TryExecute("/applylayermodifier " + invalid));
			Assert.Equal("native.invalid", console.Lines[^1].Key);
		}
		foreach (var suffix in new[] { "10", "10 true", "10 false", "10 false" })
		{
			Assert.True(console.TryExecute("/applylayermodifier " + suffix));
			Assert.Equal(suffix.EndsWith("false", StringComparison.Ordinal) ? "native.modifier_off" : "native.modifier_on",
				console.Lines[^1].Key);
		}
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
	}

	[Fact]
	public void OnlyCommittedExplosionsReplayAndTheGuestNeverWritesTheWorld()
	{
		var (host, guest, _) = Pair();
		const string options = "1-2 3-4 0.2 0 0 0 0.3 5-6 200 12 10 0.1 explosion";
		Assert.True(Console(host).TryExecute("/explode 4,5 " + options));
		Assert.Equal(["4.0,5.0 " + options], Port(guest).BlastEffects);
		Assert.True(Console(host).TryExecute("/explode 4,5"));
		Assert.Equal(2, Port(guest).BlastEffects.Count);
		Port(host).AllowApply = false;
		Assert.True(Console(host).TryExecute("/explode 4,5"));
		Assert.True(Console(host).TryExecute("/explode 4,5 4-1"));
		Assert.Equal(2, Port(guest).BlastEffects.Count);
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).BlastEffects);
	}

	[Fact]
	public void BlastReplayRequiresAnAbsolutePointAndTheCurrentHostAndLayer()
	{
		var (host, guest, network) = Pair();
		var msg = new GameplayInstructionMsg
		{
			Name = "explode",
			Generation = WorldGenerationReports.StampOf(host, layerOverride: 1),
			Issuer = HostId,
			Arguments = ["2,3"]
		};
		void Deliver() => network.Deliver(HostId, GuestId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		Deliver();
		msg.Generation = WorldGenerationReports.StampOf(host);
		network.Deliver(GuestId, HostId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		msg.Arguments = ["player"];
		Deliver();
		msg.Arguments = ["2,3", "0-NaN"];
		Deliver();
		msg.Arguments = ["2,3"];
		msg.ReceiptId = 7;
		Deliver();
		Assert.Empty(Port(guest).BlastEffects);
		Assert.Empty(Port(host).BlastEffects);
		msg.ReceiptId = 0;
		Deliver();
		Assert.Equal(["2,3"], Port(guest).BlastEffects);
		Assert.Empty(Port(guest).Actions);
	}

	[Fact]
	public void OnlyRecognizedActionsFromTheCurrentHostAndGenerationCanReachOwners()
	{
		var (host, guest, network) = Pair();
		var msg = new GameplayInstructionMsg { Name = "coagulate", Generation = WorldGenerationReports.StampOf(host, layerOverride: 3), Issuer = HostId };
		void Deliver() => network.Deliver(HostId, GuestId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		Deliver();
		msg.Generation = WorldGenerationReports.StampOf(host);
		network.Deliver(GuestId, HostId, NetPacket.Encode(NetMsg.GameplayInstruction, msg));
		msg.Name = "applylayermodifier";
		msg.Arguments = ["5"];
		Deliver();
		msg.Arguments = [];
		msg.Name = "saveandquit";
		Deliver();
		msg.Name = "spawncharacter";
		msg.Arguments = ["2", "2.25,-5.0"];
		Deliver();
		msg.Name = "addxp";
		msg.Arguments = ["int", "NaN"];
		Deliver();
		msg.Arguments = ["int", "5"];
		msg.Issuer = 0;
		Deliver();
		Assert.Empty(Port(guest).Actions);
		Assert.Empty(Port(host).Actions);
		msg.Issuer = HostId;
		Deliver();
		Assert.Equal(["addxp int 5"], Port(guest).Actions);
	}
}
