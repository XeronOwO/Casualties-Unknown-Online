using System.Collections.Concurrent;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>HotRepl replaces the previous socket when another client connects to the same endpoint.</summary>
internal sealed class DriverConnections(int timeoutMs) : IAsyncDisposable
{
	private readonly ConcurrentDictionary<string, DriverClient> _clients = new(StringComparer.OrdinalIgnoreCase);

	internal DriverClient For(string url) =>
		_clients.GetOrAdd(url, static (endpoint, timeout) => new DriverClient(endpoint, timeout), timeoutMs);

	internal async ValueTask ForgetAsync(string url)
	{
		if (_clients.TryRemove(url, out var stale))
		{
			await stale.DisposeAsync().ConfigureAwait(false);
		}
	}

	public async ValueTask DisposeAsync()
	{
		foreach (var url in _clients.Keys)
		{
			await ForgetAsync(url).ConfigureAwait(false);
		}
	}
}
