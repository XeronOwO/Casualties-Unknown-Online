using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

[Trait("Category", "Integration")]
public class ChatSubmissionTests
{
	[Theory]
	[InlineData(false, "", "console.chat.not_sent")]
	[InlineData(true, "", "console.chat.not_sent")]
	[InlineData(false, "/tell 1001 ", "console.chat.unavailable")]
	[InlineData(true, "/w 2001 ", "console.chat.unavailable")]
	public void FailedTransportKeepsDraftCaretAndUndoWithoutEchoOrRecall(bool fromHost, string prefix, string key)
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(1001, 2001, 9001);
		var author = fromHost ? host : guest;
		var other = fromHost ? guest : host;
		var editor = Open(author);
		var console = author.Services.GetRequiredService<ICommandControl>();
		console.Clear();
		editor.InsertText(prefix + "一条 消息");
		editor.MoveCursorLeft();
		network.SetFaults(author.SteamId, other.SteamId, new LinkFaults { Down = true });
		Assert.False(editor.SubmitOrClose());
		Assert.True(editor.IsOpen);
		Assert.Equal(prefix + "一条 消息", editor.Input);
		Assert.Equal(editor.Input.Length - 1, editor.Cursor);
		Assert.True(editor.CanUndo);
		Assert.Empty(editor.History);
		Assert.Empty(Chat(author).Recent);
		Assert.Empty(Chat(other).Recent);
		Assert.Equal(key, Assert.Single(console.Lines).Key);

		network.ClearFaults(author.SteamId, other.SteamId);
		Assert.True(editor.SubmitOrClose());
		Assert.Empty(editor.Input);
		Assert.False(editor.CanUndo);
		Assert.Equal(prefix.Length == 0 ? 1 : 0, editor.History.Count);
		Assert.Equal("一条 消息", Assert.Single(Chat(author).Recent).Text);
		Assert.Equal("一条 消息", Assert.Single(Chat(other).Recent).Text);
	}

	[Fact]
	public void HostPartialFailureShowsOneLocalCopyAndDoesNotInviteADuplicateSend()
	{
		using var w = ItemSimWorld.Create();
		var editor = Open(w.Host);
		var first = Chat(w.G1);
		var second = Chat(w.G2);
		var console = w.Host.Services.GetRequiredService<ICommandControl>();
		console.Clear();
		w.Host.Transport.Network.SetFaults(w.Host.SteamId, w.G1.SteamId, new LinkFaults { Down = true });
		editor.InsertText("ready");
		Assert.True(editor.Submit());
		Assert.Empty(editor.Input);
		Assert.Equal(["ready"], editor.History);
		Assert.Empty(first.Recent);
		Assert.Equal("ready", Assert.Single(second.Recent).Text);
		Assert.Equal(["console.chat.self", "console.chat.partial"], console.Lines.Select(line => line.Key));
		Assert.Equal("1", Assert.Single(console.Lines[^1].Args!));
	}

	[Theory]
	[InlineData("")]
	[InlineData("/msg 2001 ")]
	public void LimitAppliesToTheBodyOnlyAndCanBeCorrectedInPlace(string prefix)
	{
		var (host, guest) = TestNode.CreatePair(1001, 2001, 9001);
		var receiver = Chat(guest);
		var editor = Open(host);
		var body = new string('界', ChatPolicy.MaxLength);
		editor.InsertText(prefix + body + "x");
		editor.SetCursor(prefix.Length + 1);
		Assert.Equal("console.hint.too_long", editor.Hint?.Key);
		Assert.Equal(201, editor.Hint!.Args[1]);
		editor.MoveEnd();
		Assert.False(editor.Submit());
		Assert.Empty(editor.History);
		Assert.Equal(prefix + body + "x", editor.Input);
		Assert.Equal("console.chat.length", host.Services.GetRequiredService<ICommandControl>().Lines[^1].Key);
		Assert.True(editor.Backspace());
		Assert.Equal("console.hint.length", editor.Hint?.Key);
		Assert.True(editor.Submit());
		Assert.Equal(body, Assert.Single(receiver.Recent).Text);
		Assert.True(editor.SubmitOrClose());
		Assert.False(editor.IsOpen);
	}

	[Fact]
	public void SessionEndClosesOnceAndForgetsThePrivateDraft()
	{
		var (_, guest) = TestNode.CreatePair(1001, 2001, 9001);
		var editor = Open(guest);
		var closed = 0;
		editor.Closed += () => closed++;
		editor.InsertText("/msg 1001");
		Assert.False(editor.Submit());
		Assert.Equal("/msg 1001", editor.Input);
		guest.Session.EndSession();
		editor.Close();
		Assert.Equal(1, closed);
		Assert.Empty(editor.History);
		Assert.Empty(editor.Input);
		Assert.False(editor.CanUndo);
	}

	private static IChatControl Chat(TestNode node) => node.Services.GetRequiredService<IChatControl>();

	private static ConsoleInputSession Open(TestNode author)
	{
		var editor = author.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open(plainChat: true);
		return editor;
	}
}
