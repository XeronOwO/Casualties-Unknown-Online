using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class PrivateChatTests
{
	private static IChatControl Chat(TestNode node) => node.Services.GetRequiredService<IChatControl>();
	private static ICommandControl Console(TestNode node) => node.Services.GetRequiredService<ICommandControl>();
	private static ICommandCompletionSource Completion(TestNode node) => node.Services.GetRequiredService<ICommandCompletionSource>();

	[Fact]
	public void GuestToGuest_OnlyParticipantsSeeOneCopyAndNothingEntersRecall()
	{
		using var w = ItemSimWorld.Create();
		foreach (var node in w.Driver.Nodes)
		{
			Console(node).Clear();
			node.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(2, 3));
		}

		w.Driver.TickUntil(() => ChatPolicy.IsPeer(w.G1.Session, w.G2.SteamId) && ChatPolicy.IsPeer(w.G2.Session, w.G1.SteamId), 3000);
		((ISessionControl)w.G1.Session).GetOrCreateMember(w.G2.SteamId).DisplayName = "John Doe";
		var input = w.G1.Services.GetRequiredService<ConsoleInputSession>();
		input.Open();
		input.SetInput("/tell \"John D");
		Assert.True(input.CycleCompletion());
		Assert.Equal("/tell \"John Doe\"", input.Input);
		input.SetInput("/tell Joh");
		Assert.True(input.CycleCompletion());
		Assert.Equal("/tell \"John Doe\"", input.Input);
		const string body = "hello   \"there\" {0} /help";
		input.InsertText(" " + body);
		Assert.Equal("console.hint.private_to", input.Hint?.Key);
		Assert.Equal("John Doe", Assert.Single(input.Hint!.Args));
		Assert.Empty(input.LiveSuggestions);
		Assert.True(input.Submit());
		Assert.Empty(input.History);
		w.Driver.TickUntil(() => Chat(w.G1).Recent.Count > 0 && Chat(w.G2).Recent.Count > 0, 1000);
		var expected = new ChatLine(w.G1.SteamId, body, w.G2.SteamId);
		Assert.Equal(expected, Assert.Single(Chat(w.G1).Recent));
		Assert.Equal(expected, Assert.Single(Chat(w.G2).Recent));
		Assert.Equal("console.chat.outgoing", Console(w.G1).Lines.Last().Key);
		Assert.Contains(body, Console(w.G2).Lines.Last().Text);
		Assert.True(Console(w.Host).TryExecute("public"));
		w.Driver.TickUntil(() => Chat(w.G2).Recent.Count == 2, 1000);
		Assert.True(Console(w.G2).TryExecute("/w 2001 received"));
		w.Driver.TickUntil(() => Chat(w.G1).Recent.Count == 3 && Chat(w.G2).Recent.Count == 3, 1000);
		Assert.Equal("received", Chat(w.G1).Recent.Last().Text);
		Assert.Equal("public", Assert.Single(Chat(w.Host).Recent).Text);
		Assert.DoesNotContain(Console(w.Host).Lines, l => l.Kind == ConsoleLineKind.Private);
		Assert.Equal(2, w.ReceivedCount(w.G1, NetMsg.PrivateChat));
		Assert.Equal(2, w.ReceivedCount(w.G2, NetMsg.PrivateChat));
		input.InsertText("/msg 3001 draft");
		input.InsertChar('!');
		w.G1.Session.EndSession();
		Assert.False(input.IsOpen);
		Assert.Empty(input.Input);
		Assert.False(input.CanUndo);
		Assert.Empty(Chat(w.G1).Recent);
	}

	[Fact]
	public void HostExchange_IsLocalizedAndNeverTransmittedToTheBystander()
	{
		var language = new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" });
		using var w = ItemSimWorld.Create(s => s.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(language)));
		var host = Console(w.Host);
		var guest = Console(w.G1);
		host.Clear();
		guest.Clear();
		Assert.True(host.TryExecute("/w 0x7D1 你好"));
		w.Driver.TickUntil(() => Chat(w.G1).Recent.Count == 1, 1000);
		Assert.Contains("发给", Assert.Single(host.Lines).Text);
		Assert.Contains("来自", Assert.Single(guest.Lines).Text);
		Assert.True(guest.TryExecute("/msg 1001 早上好"));
		w.Driver.TickUntil(() => Chat(w.Host).Recent.Count == 2 && guest.Lines.Count > 1, 1000);
		Assert.Equal("早上好", Chat(w.Host).Recent.Last().Text);
		Assert.Equal(2, host.Lines.Count);
		Assert.Equal(2, guest.Lines.Count);
		Assert.Equal(0, w.ReceivedCount(w.G2, NetMsg.PrivateChat));
		Assert.Equal(0, w.ReceivedCount(w.G2, NetMsg.Chat));
		Assert.Empty(Chat(w.G2).Recent);
		Assert.True(guest.TryExecute("/help w"));
		Assert.Contains("/msg <玩家名或 ID> <消息>", guest.Lines.Last().Text);
	}

	[Fact]
	public void DuplicateNames_OfferOnlyUnambiguousAddressesAndRefuseTheName()
	{
		using var w = ItemSimWorld.Create();
		Listen(w);
		foreach (var member in w.Host.Session.Members)
		{
			member.DisplayName = member.SteamId == 2001 ? "Kim" : "kim";
		}

		var matches = Completion(w.Host).Suggest("/w ki");
		Assert.Equal(["2001", "3001"], matches.Select(x => x.Text).OrderBy(x => x));
		Assert.All(matches, x => Assert.Contains(x.Text, x.DisplayText));
		Assert.Equal("console.chat.ambiguous", Completion(w.Host).GetHint("/w Kim hello")?.Key);
		Assert.False(Console(w.Host).TryExecute("/msg Kim hello"));
		Assert.Equal("console.chat.ambiguous", Console(w.Host).Lines.Last().Key);
		Assert.Empty(Chat(w.Host).Recent);
		Assert.True(Console(w.Host).TryExecute("/msg 3001 hello"));
		Assert.Equal("[To kim (3001)] hello", Console(w.Host).Lines.Last().Text);
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.PrivateChat));
	}

	[Fact]
	public void StalePresence_ReturnsOnlyARefusalToAuthor()
	{
		using var w = ItemSimWorld.Create();
		Listen(w);
		((ISessionControl)w.G1.Session).GetOrCreateMember(4001).Handshaken = true;
		var console = Console(w.G1);
		console.Clear();
		Assert.True(console.TryExecute("/msg 4001 secret"));
		w.Driver.TickUntil(() => console.Lines.Count > 0, 1000);
		Assert.Equal("console.chat.failed", Assert.Single(console.Lines).Key);
		Assert.Empty(Chat(w.G1).Recent);
		Assert.Empty(Chat(w.Host).Recent);
		Assert.Equal(0, w.ReceivedCount(w.G2, NetMsg.PrivateChat));
	}

	[Fact]
	public void MalformedOrSpoofedFrames_CannotFallBackToBroadcast()
	{
		using var w = ItemSimWorld.Create();
		Listen(w);
		var packets = w.G1.Services.GetRequiredService<PacketSender>();
		foreach (var (author, recipient, text) in new[] { (3001UL, 1001UL, "spoof"), (2001UL, 0UL, "missing"),
			(2001UL, 3001UL, "line\nbreak"), (2001UL, 3001UL, "line\u2028break"),
			(2001UL, 2001UL, "self"), (2001UL, 3001UL, new string('x', 201)), (2001UL, 3001UL, " ") })
		{
			packets.Send(w.Host.SteamId, NetMsg.PrivateChat, new PrivateChatMsg { SenderSteamId = author, RecipientSteamId = recipient, Text = text });
		}

		w.Host.Services.GetRequiredService<PacketSender>().Send(w.G2.SteamId, NetMsg.PrivateChat,
			new PrivateChatMsg { SenderSteamId = w.G1.SteamId, RecipientSteamId = w.Host.SteamId, Text = "wrong destination" });
		Assert.True(Chat(w.G1).TrySend("barrier"));
		w.Driver.TickUntil(() => Chat(w.G2).Recent.Any(l => l.Text == "barrier"), 1000);
		foreach (var node in w.Driver.Nodes)
		{
			Assert.Equal("barrier", Assert.Single(Chat(node).Recent).Text);
		}
	}

	private static void Listen(ItemSimWorld world)
	{
		foreach (var node in world.Driver.Nodes)
		{
			Console(node).Clear();
		}
	}

	[Theory]
	[InlineData("/msg 1001 hello", "console.chat.to_self")]
	[InlineData("/msg 2001", "console.hint.usage")]
	[InlineData("/tell @a hello", "console.chat.unavailable")]
	[InlineData("/msg 2001 ", "console.chat.length")]
	public void InvalidPrivateCommands_AreNeverPublic(string input, string key)
	{
		using var w = ItemSimWorld.Create();
		var console = Console(w.Host);
		console.Clear();
		Assert.False(console.TryExecute(input.EndsWith(' ') ? input + new string('x', 201) : input));
		Assert.Equal(key, Assert.Single(console.Lines).Key);
		Assert.Empty(Chat(w.Host).Recent);
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.Chat));
		Assert.Equal(0, w.ReceivedCount(w.G1, NetMsg.PrivateChat));
	}
}
