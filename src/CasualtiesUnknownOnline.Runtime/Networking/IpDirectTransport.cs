using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>
/// A TCP-based non-Steam transport for LAN / port-forward / VPN hosting.
/// The host routes as 1. Both sides prove their identity before any session frame
/// is accepted. Guests route by a fingerprint prefix; the host binds that prefix
/// to the full fingerprint for the session. All TCP frames are reliable.
/// </summary>
public sealed class IpDirectTransport(ILogger<IpDirectTransport> log) : INetworkTransport, IPeerDisconnectSource, ICuoService, IDisposable
{
	public const ulong HostPeerId = 1;

	private const int MaxFrameSize = 1024 * 1024;
	private IpDirectDial? _pending;
	private string? _keyFile;
	private IpDirectIdentity? _identity;

	private readonly object _sync = new();
	private readonly Dictionary<ulong, IpConnection> _connections = [];
	private readonly Dictionary<ulong, string> _authenticated = [];
	private readonly ConcurrentQueue<(IpConnection Source, byte[]? Data)> _events = new();

	private TcpListener? _listener;
	private Thread? _acceptThread;
	private volatile bool _running;
	private bool _isHost;
	private ulong _localPeerId;

	/// <summary>Raised on the Unity main thread via <see cref="Poll"/>.</summary>
	public event Action<ulong, byte[]>? MessageReceived;

	/// <summary>Raised on the Unity main thread via <see cref="Poll"/> when a peer's TCP connection closes.</summary>
	public event Action<ulong>? PeerDisconnected;

	public bool IsRunning => _running;

	public bool IsHost => _isHost;

	/// <summary>The local logical peer id. Host = 1; guest = the random id sent in the connect hello.</summary>
	public ulong LocalPeerId => _localPeerId;

	/// <summary>The port this host bound or this guest dialled, zero when disconnected.</summary>
	public int HostPort { get; private set; }

	/// <summary>The actual listener port, including an OS-assigned port. Guests have no listener.</summary>
	public int BoundPort => IsHost ? HostPort : 0;

	/// <summary>Remote logical peer ids currently connected (guest list on the host; host id on the guest).</summary>
	public IReadOnlyCollection<ulong> ActiveRemotePeers
	{
		get
		{
			lock (_sync)
			{
				return [.. _connections.Keys];
			}
		}
	}

	public void UseIdentityFile(string path)
	{
		if (_identity is not null)
		{
			throw new InvalidOperationException("The active IP-direct identity cannot be replaced.");
		}

		_keyFile = path ?? throw new ArgumentNullException(nameof(path));
	}

	internal string? LocalFingerprint => _identity?.Fingerprint;

	internal IpDirectIdentity Identity => _identity ??= IpDirectIdentity.Open(_keyFile);

	internal string? VerifiedFingerprint(ulong peerId)
	{
		lock (_sync)
		{
			return _connections.ContainsKey(peerId) && _authenticated.TryGetValue(peerId, out var fingerprint)
				? fingerprint : null;
		}
	}

	public bool StartHost(int port, out string error)
	{
		lock (_sync)
		{
			if (_running || _pending != null)
			{
				error = "IP direct session is already running.";
				return false;
			}
		}

		TcpListener listener;
		try
		{
			_identity ??= IpDirectIdentity.Open(_keyFile);
			listener = new TcpListener(IPAddress.Any, port);
			listener.Start();
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}

		var boundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
		lock (_sync)
		{
			_listener = listener;
			_isHost = true;
			_localPeerId = HostPeerId;
			HostPort = boundPort;
			_running = true;
		}

		_acceptThread = new Thread(() => AcceptLoop(listener))
		{
			IsBackground = true,
			Name = "CUO-IpAccept",
		};
		_acceptThread.Start();
		log.LogInformation("IP direct host started on port {Port} (peer id {Peer}).", boundPort, HostPeerId);
		error = "";
		return true;
	}

	public bool Connect(string host, int port, out string error)
	{
		if (!TryDial(host, port, out var attempt, out error))
		{
			return false;
		}

		attempt.Run();
		return FinishConnect(attempt, out error);
	}

	internal bool TryDial(string host, int port, out IpDirectDial attempt, out string error)
	{
		lock (_sync)
		{
			attempt = null!;
			if (_running || _pending != null)
			{
				error = "IP direct session is already running.";
				return false;
			}

			try
			{
				_pending = attempt = new IpDirectDial(host, port, Identity);
				error = "";
				return true;
			}
			catch (Exception ex)
			{
				error = ex.Message;
				return false;
			}
		}
	}

	internal void CancelConnect(IpDirectDial attempt)
	{
		lock (_sync)
		{
			if (attempt != _pending)
			{
				return;
			}

			_pending = null;
		}

		attempt.Client.Close();
	}

	internal bool FinishConnect(IpDirectDial attempt, out string error)
	{
		lock (_sync)
		{
			if (attempt != _pending || !attempt.Completed)
			{
				error = "Connection is no longer pending.";
				return false;
			}

			_pending = null;
			if (attempt.Fingerprint is not { } fingerprint)
			{
				error = attempt.Error;
				return false;
			}

			var connection = new IpConnection(HostPeerId, attempt.Client, attempt.Client.GetStream());
			_connections[HostPeerId] = connection;
			_authenticated[HostPeerId] = fingerprint;
			_isHost = false;
			_localPeerId = Identity.PeerId;
			HostPort = attempt.Port;
			_running = true;
			StartReadLoop(connection);
		}

		log.LogInformation("IP direct connected to {Host}:{Port} as peer {Peer}.", attempt.Host, attempt.Port, _localPeerId);
		error = "";
		return true;
	}

	public bool SendTo(ulong peerId, byte[] data, bool reliable)
	{
		if (!_running)
		{
			return false;
		}

		lock (_sync)
		{
			if (!_connections.ContainsKey(peerId))
			{
				return false;
			}
		}

		try
		{
			var frame = new byte[4 + data.Length];
			IpDirectFrames.WriteInt32(frame, 0, data.Length);
			Buffer.BlockCopy(data, 0, frame, 4, data.Length);

			return WriteFrame(peerId, frame);
		}
		catch (Exception ex)
		{
			log.LogWarning(ex, "IP direct send to {Peer} failed — closing the peer connection.", peerId);
			DisconnectPeer(peerId);
			return false;
		}
	}

	/// <summary>Writes an already-framed payload under the connection's write lock.</summary>
	private bool WriteFrame(ulong peerId, byte[] frame)
	{
		IpConnection connection;
		lock (_sync)
		{
			if (!_connections.TryGetValue(peerId, out connection!))
			{
				return false;
			}
		}

		try
		{
			lock (connection.WriteLock)
			{
				connection.Stream.Write(frame, 0, frame.Length);
				connection.Stream.Flush();
			}

			return true;
		}
		catch (Exception ex)
		{
			log.LogWarning(ex, "IP direct send to {Peer} failed — closing the peer connection.", peerId);
			DisconnectPeer(peerId, connection);
			return false;
		}
	}

	/// <summary>Drains incoming frames and disconnect notifications on the Unity main thread.</summary>
	public void Poll()
	{
		while (_events.TryDequeue(out var message))
		{
			var peer = message.Source.PeerId;
			if (message.Data is null)
			{
				PeerDisconnected?.Invoke(peer);
			}
			else
			{
				MessageReceived?.Invoke(peer, message.Data);
			}
		}
	}

	public void Disconnect()
	{
		TcpListener? listener;
		List<IpConnection> connections;
		lock (_sync)
		{
			_running = false;
			_pending?.Client.Close();
			_pending = null;
			listener = _listener;
			_listener = null;
			connections = [.. _connections.Values];
			_connections.Clear();
			_authenticated.Clear();
			_events.Clear();
			_isHost = false;
			_localPeerId = 0;
			HostPort = 0;
		}

		try
		{
			listener?.Stop();
		}
		catch (Exception ex)
		{
			log.LogDebug(ex, "IP direct listener stop failed (already closed?).");
		}

		foreach (var connection in connections)
		{
			connection.Close();
		}

		log.LogInformation("IP direct session disconnected.");
	}

	public void Dispose() => Disconnect();

	void ICuoService.Initialize()
	{
	}

	void ICuoService.Start()
	{
	}

	void ICuoService.Update() => Poll();

	void ICuoService.Stop() => Disconnect();

	private void AcceptLoop(TcpListener listener)
	{
		while (_running)
		{
			TcpClient client;
			try
			{
				client = listener.AcceptTcpClient();
			}
			catch
			{
				return; // listener stopped
			}

			try
			{
				client.NoDelay = true;
				var stream = client.GetStream();
				var fingerprint = IpDirectHandshake.Accept(stream, _identity!, out var peerId, out var confirmation);
				var connection = new IpConnection(peerId, client, stream);
				lock (_sync)
				{
					if (_listener != listener || _connections.ContainsKey(peerId)
						|| (_authenticated.TryGetValue(peerId, out var known) && known != fingerprint))
					{
						client.Close();
						continue;
					}

					stream.Write(confirmation, 0, confirmation.Length);
					_authenticated[peerId] = fingerprint;
					_connections[peerId] = connection;
				}

				StartReadLoop(connection);
				log.LogInformation("IP direct guest {Peer} connected from {Endpoint}.",
					peerId, client.Client.RemoteEndPoint);
			}
			catch (Exception ex)
			{
				log.LogDebug(ex, "IP direct accept/hello failed for a connection.");
				try
				{
					client.Close();
				}
				catch
				{
					// already closed
				}
			}
		}
	}

	private void StartReadLoop(IpConnection connection)
	{
		var thread = new Thread(() => ReadLoop(connection))
		{
			IsBackground = true,
			Name = $"CUO-IpRead-{connection.PeerId}",
		};
		thread.Start();
	}

	private void ReadLoop(IpConnection connection)
	{
		var peerId = connection.PeerId;
		var stream = connection.Stream;
		try
		{
			while (_running)
			{
				var lengthBytes = IpDirectFrames.ReadExactly(stream, 4, 0);
				if (lengthBytes is null)
				{
					break;
				}

				var length = IpDirectFrames.ReadInt32(lengthBytes, 0);
				if (length <= 0 || length > MaxFrameSize)
				{
					log.LogWarning("IP direct peer {Peer} sent an invalid frame length {Length} — closing.", peerId, length);
					break;
				}

				var payload = IpDirectFrames.ReadExactly(stream, length, 0);
				if (payload is null)
				{
					break;
				}

				lock (_sync)
				{
					if (!_connections.TryGetValue(peerId, out var current) || current != connection)
					{
						break;
					}

					_events.Enqueue((connection, payload));
				}
			}
		}
		catch (Exception ex)
		{
			log.LogDebug(ex, "IP direct read loop for peer {Peer} ended.", peerId);
		}
		finally
		{
			DisconnectPeer(peerId, connection);
		}
	}

	/// <summary>Whether a live connection to <paramref name="peerId"/> is held right now.</summary>
	public bool IsConnected(ulong peerId)
	{
		lock (_sync)
		{
			return _connections.ContainsKey(peerId);
		}
	}

	/// <summary>
	/// Drops the connection held for <paramref name="peerId"/>. With
	/// <paramref name="expected"/> the removal happens only when the entry IS that connection:
	/// a read loop that ends after its peer reconnected must not remove the fresh entry, and
	/// must not report the peer as gone (measured 2026-11-14: a guest joining the host's second
	/// session ended the new session when the first loop's cleanup removed the new link).
	/// </summary>
	private void DisconnectPeer(ulong peerId, IpConnection? expected = null)
	{
		IpConnection? victim = null;
		lock (_sync)
		{
			if (_connections.TryGetValue(peerId, out var current) && (expected is null || ReferenceEquals(current, expected)))
			{
				_connections.Remove(peerId);
				victim = current;
				_events.Enqueue((current, null));
			}
		}

		if (victim is null)
		{
			return;
		}

		victim.Close();
	}

	private sealed class IpConnection : IDisposable
	{
		internal IpConnection(ulong peerId, TcpClient client, NetworkStream stream)
		{
			PeerId = peerId;
			Client = client;
			Stream = stream;
		}

		internal ulong PeerId { get; }

		internal TcpClient Client { get; }

		internal NetworkStream Stream { get; }

		internal object WriteLock { get; } = new();

		internal void Close()
		{
			try
			{
				Stream.Close();
			}
			catch
			{
				// already closed
			}

			try
			{
				Client.Close();
			}
			catch
			{
				// already closed
			}
		}

		public void Dispose() => Close();
	}
}
