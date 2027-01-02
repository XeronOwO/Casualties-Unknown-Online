using System;
using System.Net.Sockets;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>
/// Owns one outgoing socket until the game thread accepts the result. Closing it interrupts
/// either connect or handshake. A cancelled worker can finish only into this detached object.
/// </summary>
internal sealed class IpDirectDial(string host, int port, IpDirectIdentity identity)
{
	private const int ConnectTimeoutMs = 5000;
	private volatile bool _completed;

	internal string Host => host;
	internal int Port => port;
	internal TcpClient Client { get; } = new();
	internal bool Completed => _completed;
	internal string? Fingerprint { get; private set; }
	internal string Error { get; private set; } = "";

	internal void Run()
	{
		try
		{
			var connect = Client.BeginConnect(host, port, null, null);
			using var signal = connect.AsyncWaitHandle;
			if (!signal.WaitOne(ConnectTimeoutMs))
			{
				throw new TimeoutException($"Connection to {host}:{port} timed out.");
			}

			Client.EndConnect(connect);
			Client.NoDelay = true;
			Fingerprint = IpDirectHandshake.Connect(Client.GetStream(), identity);
		}
		catch (Exception ex)
		{
			Client.Close();
			Error = ex.Message;
		}
		finally
		{
			_completed = true;
		}
	}
}
