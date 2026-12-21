using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Handlers;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class TraderStateLogTests
{
	[Fact]
	public void AlternatingShopsShareTheSampleWindowButNotTheirPreviousStock()
	{
		var handler = new TraderStateHandler(NullLogger<TraderStateHandler>.Instance);
		var generation = new WorldGenerationMsg { RunEpoch = 2, LayerIndex = 3 };
		var a = new TraderStateMsg { Position = new(1, 5), Origin = new(1, 5), Items = [new()] };
		var b = new TraderStateMsg { Position = new(2, 5), Items = [new(), new()] };
		Assert.True(handler.ShouldLog(7, generation, a, 0, out _));
		for (var tick = 0; tick < 6; tick++)
		{
			Assert.False(handler.ShouldLog(7, generation, b, tick * 5000, out _));
			Assert.False(handler.ShouldLog(7, generation, a, tick * 5000, out _));
		}

		Assert.True(handler.ShouldLog(7, generation, b, 30000, out var held));
		Assert.Equal(12, held);
		a.Position = new(4, 8);
		a.DidMove = true;
		Assert.True(handler.ShouldLog(7, generation, a, 30001, out _));
		a.Items = [];
		Assert.True(handler.ShouldLog(7, generation, a, 30002, out _));
		b.RejectedAction = 1;
		Assert.True(handler.ShouldLog(7, generation, b, 30003, out _));
		Assert.True(handler.ShouldLog(7, generation, b, 30004, out _));
		generation.LayerIndex++;
		Assert.True(handler.ShouldLog(7, generation, a, 30005, out var first));
		Assert.Equal(0, first);
	}
}
