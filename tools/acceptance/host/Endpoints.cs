using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>
/// Driver-endpoint readiness: a plain TCP connect to the ws:// URL's port. Port-only on purpose — the
/// plug-in's own answer is the suite's first handshake, so pre-screening it would cost one process per
/// client per poll.
/// </summary>
internal static class Endpoints
{
	[DllImport("iphlpapi.dll")]
	private static extern uint GetExtendedTcpTable(nint table, ref int size, bool order, int family, int tableClass, uint reserved);

	/// <summary>The owner of an IPv4 listening socket, as reported by Windows.</summary>
	internal static int? ListeningProcessId(string url)
	{
		var port = new Uri(url).Port;
		var size = 0;
		const int ipv4 = 2;
		const int pidListeners = 3;
		GetExtendedTcpTable(0, ref size, false, ipv4, pidListeners, 0);
		while (size > 0)
		{
			var table = Marshal.AllocHGlobal(size);
			try
			{
				const uint insufficientBuffer = 122;
				var result = GetExtendedTcpTable(table, ref size, false, ipv4, pidListeners, 0);
				if (result == insufficientBuffer)
				{
					continue;
				}

				if (result != 0)
				{
					return null;
				}

				var count = Marshal.ReadInt32(table);
				const int rowSize = 24;
				for (var index = 0; index < count; index++)
				{
					var row = sizeof(int) + index * rowSize;
					var networkPort = Marshal.ReadInt16(table, row + 8);
					if ((ushort)System.Net.IPAddress.NetworkToHostOrder(networkPort) == port)
					{
						return Marshal.ReadInt32(table, row + 20);
					}
				}

				return null;
			}
			finally
			{
				Marshal.FreeHGlobal(table);
			}
		}

		return null;
	}

	public static bool IsOpen(string url, int timeoutMs = 400)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
		{
			return false;
		}

		using var client = new TcpClient();
		try
		{
			return client.ConnectAsync(uri.Host, uri.Port).Wait(timeoutMs) && client.Connected;
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>One loop for every client: the slowest box decides the launch, never the sum of all of them.</summary>
	public static bool WaitAll(IReadOnlyList<(string Name, string Url)> clients, int seconds, Action<string> log, Func<bool>? stopping = null)
	{
		var deadline = DateTime.UtcNow.AddSeconds(seconds);
		var pending = new List<string>();
		foreach (var (name, _) in clients)
		{
			pending.Add(name);
		}

		while (pending.Count > 0 && DateTime.UtcNow < deadline && stopping?.Invoke() != true)
		{
			foreach (var name in pending.ToArray())
			{
				if (IsOpen(UrlOf(clients, name)))
				{
					log($"{name} endpoint up");
					pending.Remove(name);
				}
			}

			if (pending.Count > 0)
			{
				Thread.Sleep(250);
			}
		}

		return pending.Count == 0;
	}

	private static string UrlOf(IReadOnlyList<(string Name, string Url)> clients, string name)
	{
		foreach (var (candidate, url) in clients)
		{
			if (string.Equals(candidate, name, StringComparison.Ordinal))
			{
				return url;
			}
		}

		return string.Empty;
	}
}
