using System;
using System.IO;
using System.Linq;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Networking;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Networking;

/// <summary>
/// L0 socket-level tests for the TCP IP-direct transport: host/guest connect,
/// logical peer-id mapping, bidirectional frame delivery and disconnect cleanup.
/// They run against real loopback TCP on the test machine, so they validate the
/// same transport-level hello/framing code the game uses on a LAN.
/// </summary>
[Trait("Category", "Integration")]
[Collection(LoopbackCollection.Name)]
public class IpDirectTransportTests : IDisposable
{
	private readonly IpDirectTransport _host = new(NullLogger<IpDirectTransport>.Instance);
	private readonly IpDirectTransport _guest = new(NullLogger<IpDirectTransport>.Instance);

	[Fact]
	public void HostAndGuest_ExchangeFrames_WithLogicalPeerIds()
	{
		Assert.True(_host.StartHost(0, out var error), $"host start failed: {error}");
		Assert.True(_host.BoundPort > 0, "host must expose its bound port after StartHost(0)");
		Assert.Equal(_host.BoundPort, _host.HostPort);
		Assert.True(_guest.Connect("127.0.0.1", _host.BoundPort, out error), $"guest connect failed: {error}");

		var guestId = WaitFor(() => _host.ActiveRemotePeers.SingleOrDefault(), () => _host.ActiveRemotePeers.Count > 0);
		Assert.NotEqual(0ul, guestId);
		Assert.NotEqual(IpDirectTransport.HostPeerId, guestId);
		Assert.True(_guest.ActiveRemotePeers.Contains(IpDirectTransport.HostPeerId), "guest must see host id 1");
		Assert.Equal(_host.BoundPort, _guest.HostPort);
		Assert.Equal(0, _guest.BoundPort);
		Assert.NotEqual(0ul, _guest.LocalPeerId);
		Assert.NotEqual(IpDirectTransport.HostPeerId, _guest.LocalPeerId);

		var hostPayload = new byte[] { 0xAA, 0xBB, 0xCC };
		byte[]? guestReceived = null;
		_guest.MessageReceived += (from, data) =>
		{
			if (from == IpDirectTransport.HostPeerId)
			{
				guestReceived = data;
			}
		};

		Assert.True(_host.SendTo(guestId, hostPayload, reliable: true));
		WaitFor(() => guestReceived != null, () => guestReceived is not null, pump: () => _guest.Poll(), timeoutMs: 5000);
		Assert.Equal(hostPayload, guestReceived);

		var guestPayload = new byte[] { 0x01, 0x02, 0x03 };
		byte[]? hostReceived = null;
		_host.MessageReceived += (from, data) =>
		{
			if (from == guestId)
			{
				hostReceived = data;
			}
		};

		Assert.True(_guest.SendTo(IpDirectTransport.HostPeerId, guestPayload, reliable: true));
		WaitFor(() => hostReceived != null, () => hostReceived is not null, pump: () => _host.Poll(), timeoutMs: 5000);
		Assert.Equal(guestPayload, hostReceived);
	}

	[Fact]
	public void GuestDisconnect_RemovesPeerFromHostActiveList()
	{
		Assert.True(_host.StartHost(0, out var error), $"host start failed: {error}");
		Assert.True(_guest.Connect("127.0.0.1", _host.BoundPort, out error), $"guest connect failed: {error}");
		var guestId = WaitFor(() => _host.ActiveRemotePeers.SingleOrDefault(), () => _host.ActiveRemotePeers.Count > 0);
		Assert.NotEqual(0ul, guestId);

		_guest.Disconnect();
		WaitFor(() => !_host.ActiveRemotePeers.Contains(guestId), () => !_host.ActiveRemotePeers.Contains(guestId), timeoutMs: 5000);

		Assert.Empty(_host.ActiveRemotePeers);
		Assert.Equal(0, _guest.HostPort);
		_host.Disconnect();
		Assert.Equal(0, _host.HostPort);
		Assert.Equal(0, _host.BoundPort);
	}

	[Fact]
	public void OneKey_OneConnection_ReconnectKeepsTheIdAndOrdersTheDisconnectBeforeNewData()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		_guest.UseIdentityFile(path);
		Assert.True(_host.StartHost(0, out var error), error);
		Assert.True(_guest.Connect("127.0.0.1", _host.BoundPort, out error), error);
		var first = _guest.LocalPeerId;
		Assert.Equal(_guest.LocalFingerprint, _host.VerifiedFingerprint(first));
		using var next = new IpDirectTransport(NullLogger<IpDirectTransport>.Instance);
		next.UseIdentityFile(path);
		Assert.False(next.Connect("127.0.0.1", _host.BoundPort, out _));
		_guest.Disconnect();
		WaitFor(() => true, () => !_host.IsConnected(first));
		Assert.Null(_host.VerifiedFingerprint(first));
		Assert.True(next.Connect("127.0.0.1", _host.BoundPort, out error), error);
		Assert.Equal(first, next.LocalPeerId);
		var events = "";
		_host.PeerDisconnected += _ => events += "left";
		_host.MessageReceived += (_, _) => events += "data";
		Assert.True(next.SendTo(IpDirectTransport.HostPeerId, [1], true));
		WaitFor(() => true, () => events.Contains("data"), _host.Poll);
		Assert.Equal("leftdata", events);
	}

	[Fact]
	public void Proof_IsBoundToTheCurrentConnectionBothKeysAndTheSigningRole()
	{
		var host = IpDirectIdentity.Open(null);
		var guest = IpDirectIdentity.Open(null);
		var a = IpDirectHandshake.Hello(host);
		var b = IpDirectHandshake.Hello(guest);
		var signature = guest.Sign(IpDirectHandshake.Transcript(a, b, false));
		Assert.Equal(guest.Fingerprint, IpDirectHandshake.Verify(a, b, false, signature, out var id));
		Assert.Equal(guest.PeerId, id);
		Assert.Throws<InvalidDataException>(() => IpDirectHandshake.Verify(IpDirectHandshake.Hello(host), b, false, signature, out _));
		Assert.Throws<InvalidDataException>(() => IpDirectHandshake.Verify(a, b, true, signature, out _));
		Assert.Throws<InvalidDataException>(() => IpDirectHandshake.Verify(a, IpDirectHandshake.Hello(host), false, signature, out _));
	}

	[Fact]
	public void DamagedKeyFile_IsNotReplaced()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		IpDirectIdentity.Open(path);
		var bytes = File.ReadAllBytes(path);
		bytes[0] ^= 1;
		File.WriteAllBytes(path, bytes);
		Assert.Throws<InvalidDataException>(() => IpDirectIdentity.Open(path));
		Assert.Equal(bytes, File.ReadAllBytes(path));
	}

	public void Dispose()
	{
		_guest.Disconnect();
		_host.Disconnect();
	}

	private static T WaitFor<T>(Func<T> getValue, Func<bool> condition, Action? pump = null, int timeoutMs = 5000)
	{
		var deadline = Environment.TickCount + timeoutMs;
		while (Environment.TickCount < deadline)
		{
			pump?.Invoke();
			if (condition())
			{
				return getValue();
			}

			Thread.Sleep(10);
		}

		Assert.True(condition(), "condition timed out");
		return getValue();
	}
}
