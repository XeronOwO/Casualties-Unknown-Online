using System;
using CasualtiesUnknownOnline.Runtime.Session;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// L0 locks for the deferred menu-return request: a caller only sets one-shot
/// intent (mode + origin); the seam decides whether to act on it.
/// </summary>
public class RunMenuReturnRequestTests
{
	[Theory]
	[InlineData(SessionRole.Host, false)]
	[InlineData(SessionRole.Guest, true)]
	[InlineData(SessionRole.None, true)]
	public void ClosingOutsideAHostedWorld_DoesNotQueueASave(SessionRole role, bool inWorld)
	{
		var request = new RunMenuReturnRequest();
		Assert.False(request.TryDeferRoomClose(role, inWorld, () => throw new InvalidOperationException()));
		Assert.False(request.IsPending);
	}

	[Fact]
	public void CloseRoom_KeepsTheSessionUntilTheLeaveCompletes_AndDisconnectsOnce()
	{
		var request = new RunMenuReturnRequest();
		var closed = 0;
		bool Close()
		{
			closed++;
			// Both transports synchronously notify the adapter during disconnect.
			request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.SessionTeardown);
			return true;
		}

		Assert.True(request.TryDeferRoomClose(SessionRole.Host, true, Close));
		Assert.True(request.TryDeferRoomClose(SessionRole.Host, true, Close));
		Assert.Equal(RunMenuReturnMode.SaveAndMenu, request.Pending);
		Assert.Equal(RunMenuReturnFlush.Leave, RunMenuReturnPolicy.DecideFlush(request.Pending, request.Origin, true, true, true));
		Assert.Equal(0, closed);
		Assert.True(request.Complete());
		Assert.False(request.IsPending);
		Assert.True(request.Complete());
		Assert.Equal(1, closed);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void CloseRoom_DoesNotDisconnectANewSession(bool teardown)
	{
		var request = new RunMenuReturnRequest();
		Assert.True(request.TryDeferRoomClose(SessionRole.Host, true, () => throw new InvalidOperationException()));
		if (teardown)
		{
			request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.SessionTeardown);
		}
		else
		{
			request.Clear();
		}

		request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.PlayerLeave);
		Assert.True(request.Complete());
	}

	[Fact]
	public void CloseRoom_TeardownAfterTheWorldDisappearsCancelsTheLeave()
	{
		var request = new RunMenuReturnRequest();
		Assert.True(request.TryDeferRoomClose(SessionRole.Host, true, () => throw new InvalidOperationException()));
		request.Request(RunMenuReturnMode.None, RunMenuReturnOrigin.SessionTeardown);
		Assert.False(request.IsPending);
		Assert.True(request.Complete());
	}

	[Fact]
	public void Request_ThenPending_YieldsTheModeAndOrigin()
	{
		var request = new RunMenuReturnRequest();

		request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.PlayerLeave);

		Assert.True(request.IsPending);
		Assert.Equal(RunMenuReturnMode.SaveAndMenu, request.Pending);
		Assert.Equal(RunMenuReturnOrigin.PlayerLeave, request.Origin);
	}

	[Fact]
	public void Clear_EndsTheRequest()
	{
		var request = new RunMenuReturnRequest();
		request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.SessionTeardown);

		request.Clear();

		Assert.False(request.IsPending);
		Assert.Equal(RunMenuReturnMode.None, request.Pending);
	}

	[Fact]
	public void Request_None_DoesNotArm()
	{
		var request = new RunMenuReturnRequest();

		request.Request(RunMenuReturnMode.None, RunMenuReturnOrigin.PlayerLeave);

		Assert.False(request.IsPending);
		Assert.Equal(RunMenuReturnMode.None, request.Pending);
	}

	[Fact]
	public void Request_OverwritesThePendingModeAndOrigin()
	{
		// The record is a single slot: the newest ask wins (a menu return supersedes
		// an older teardown request for the same leave).
		var request = new RunMenuReturnRequest();
		request.Request(RunMenuReturnMode.SaveAndMenu, RunMenuReturnOrigin.SessionTeardown);

		request.Request(RunMenuReturnMode.MenuOnly, RunMenuReturnOrigin.PlayerLeave);

		Assert.Equal(RunMenuReturnMode.MenuOnly, request.Pending);
		Assert.Equal(RunMenuReturnOrigin.PlayerLeave, request.Origin);
	}
}
