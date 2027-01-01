using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;
using static CasualtiesUnknownOnline.Tests.Session.NativeGameplayFixture;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class CommandReceiptsTests
{
	[Fact]
	public void OnlyTheSelectedOwnerCanConfirmOnceInTheOriginalLayer()
	{
		var (host, guest, _) = Pair();
		var console = Console(host);
		var observer = Console(guest);
		var receipts = host.Services.GetRequiredService<CommandReceipts>();
		var generation = new WorldGenerationMsg { RunEpoch = 8, LayerIndex = 2 };
		var applied = new CommandAppliedMsg { Applied = true };
		var before = console.Lines.Count;
		var seen = observer.Lines.Count;
		var pending = receipts.Run(HostId, "tp", generation, [GuestId], ConsoleAnswer.Ok("Teleported.", "travel.group", "1"),
			(_, id) => { applied.ReceiptId = id; return true; });
		Assert.False(pending.HasText);
		receipts.Accept(3001, applied, generation);
		applied.ModId = "another_mod";
		receipts.Accept(GuestId, applied, generation);
		applied.ModId = null;
		receipts.Accept(GuestId, applied, new WorldGenerationMsg { RunEpoch = 8, LayerIndex = 3 });
		Assert.Equal(before, console.Lines.Count);
		Assert.Equal(seen, observer.Lines.Count);
		receipts.Accept(GuestId, applied, generation);
		receipts.Accept(GuestId, applied, generation);
		Assert.Equal("travel.group", Assert.Single(console.Lines.Skip(before)).Key);
		var result = Assert.Single(observer.Lines.Skip(seen));
		Assert.Equal(ConsoleLineKind.Observed, result.Kind);
		Assert.Equal("player-1001: " + console.Lines[^1].Text, result.Text);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AFailedOrMissingOwnerReplyStaysPrivateAndCannotBecomeASuccess(bool timeout)
	{
		var (host, guest, _) = Pair();
		var sender = Console(guest);
		var observer = Console(host);
		var receipts = host.Services.GetRequiredService<CommandReceipts>();
		var generation = new WorldGenerationMsg { RunEpoch = 7, LayerIndex = 1 };
		var result = new CommandAppliedMsg { Applied = false };
		var at = sender.Lines.Count;
		var seen = observer.Lines.Count;
		receipts.Run(GuestId, "noclip", generation, [GuestId], ConsoleAnswer.Ok("Applied."),
			(_, id) => { result.ReceiptId = id; return true; });
		if (timeout)
		{
			host.Clock.Advance(31_000);
			host.Services.GetRequiredService<CommandRelayHub>().Expire(host.Clock.NowMs);
		}
		else
		{
			receipts.Accept(GuestId, result, generation);
		}

		result.Applied = true;
		receipts.Accept(GuestId, result, generation);
		var line = Assert.Single(sender.Lines.Skip(at));
		Assert.Equal(ConsoleLineKind.Error, line.Kind);
		Assert.Equal(timeout ? "command.owner_timeout" : "command.owner_failed", line.Key);
		Assert.Equal(seen, observer.Lines.Count);
	}
}
