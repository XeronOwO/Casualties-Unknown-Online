using CasualtiesUnknownOnline.AcceptanceSuite.Cases;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>One mark per participating process, shared by counting and failure diagnostics.</summary>
internal sealed class ClientLogWindow
{
	internal sealed record Client(string Side, string Url, long Offset = -1, string? Problem = null);

	private ClientLogWindow(Client[] clients)
	{
		Clients = clients;
	}

	internal IReadOnlyList<Client> Clients { get; }

	internal static ClientLogWindow Unmarked(Options options, bool includeAlt)
	{
		var clients = new List<Client> { new("host", options.HostUrl), new("member", options.MemberUrl) };
		if (includeAlt)
		{
			clients.Add(new Client("alt", options.AltUrl));
		}
		return new ClientLogWindow([.. clients]);
	}

	internal static async Task<ClientLogWindow> MarkAsync(Options options, bool includeAlt,
		Func<string, CancellationToken, Task<long>> mark, CancellationToken token)
	{
		var window = Unmarked(options, includeAlt);
		var marked = await Task.WhenAll(window.Clients.Select(MarkClientAsync)).ConfigureAwait(false);
		return new ClientLogWindow(marked);

		async Task<Client> MarkClientAsync(Client client)
		{
			try
			{
				var offset = await mark(client.Url, token).ConfigureAwait(false);
				return client with { Offset = offset };
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				return client with { Problem = $"{client.Side} log mark failed: {exception.Message}" };
			}
		}
	}

	internal async Task<CaseLogs> ReadAsync(Func<string, long, CancellationToken, Task<LogCounts>> count)
	{
		var readings = await Task.WhenAll(Clients.Select(ReadClientAsync)).ConfigureAwait(false);
		var problems = string.Join(" / ", readings.Select(r => r.Problem).OfType<string>());
		return new CaseLogs(readings[0].Value, readings[1].Value, readings.Length == 3 ? readings[2].Value : null,
			problems.Length == 0 ? null : problems);

		async Task<(LogCounts? Value, string? Problem)> ReadClientAsync(Client client)
		{
			if (client.Offset < 0)
			{
				return (null, client.Problem ?? $"{client.Side} log was not marked");
			}
			try
			{
				return (await count(client.Url, client.Offset, CancellationToken.None).ConfigureAwait(false), null);
			}
			catch (Exception exception) when (exception is DriverException or IOException or InvalidOperationException)
			{
				return (null, $"{client.Side} log count failed: {exception.Message}");
			}
		}
	}
}

/// <summary>A deliberate fault must produce both expected host errors, in order, and no others.</summary>
internal sealed record ExpectedHostErrors(string First, string Second)
{
	internal bool Matches(LogCounts host) => host.Errors == 2 && MatchesLine(host.FirstError, First)
		&& MatchesLine(host.SecondError, Second);

	private static bool MatchesLine(string text, string expected)
	{
		// The first error can include its stack. Only its header identifies the event.
		var line = text.Split('\n', 2)[0].TrimEnd('\r');
		return line.StartsWith("[Error", StringComparison.Ordinal) && line.EndsWith("] " + expected, StringComparison.Ordinal);
	}
}

internal sealed record CaseLogs(LogCounts? Host, LogCounts? Member, LogCounts? Alt, string? Problem = null)
{
	internal string? Judge(AcceptanceCase acceptanceCase, ExpectedHostErrors? expected = null)
	{
		if (Problem != null)
		{
			return Problem;
		}
		if (Host == null || Member == null || (acceptanceCase is TwoMemberCase && Alt == null))
		{
			return "a required client log count is unavailable";
		}

		var hostMatches = expected?.Matches(Host) ?? Host.Errors == 0;
		if (!hostMatches || Member.Errors != 0 || Alt is { Errors: > 0 })
		{
			var wanted = expected == null ? "no errors" : $"only these host errors in order: {expected.First} / {expected.Second}";
			return $"log errors: expected {wanted}, host ({Host.Errors}): {Host.FirstError} {Host.SecondError}, member ({Member.Errors}): {Member.FirstError}"
				+ (Alt == null ? "" : $", alt ({Alt.Errors}): {Alt.FirstError}");
		}
		var warnings = Host.Warnings + Member.Warnings + (Alt?.Warnings ?? 0);
		if (acceptanceCase.AllowedWarnings >= 0 && warnings > acceptanceCase.AllowedWarnings)
		{
			return $"log warnings: {warnings} (allowed {acceptanceCase.AllowedWarnings}), host: {Host.FirstWarning}, member: {Member.FirstWarning}"
				+ (Alt == null ? "" : $", alt: {Alt.FirstWarning}");
		}
		return null;
	}
}

/// <summary>Log traffic during setup, teardown and between cases belongs to the suite.</summary>
internal sealed record SuiteLogs(LogCounts? HostTotal, LogCounts? MemberTotal, LogCounts? AltTotal,
	LogCounts? HostOutside, LogCounts? MemberOutside, LogCounts? AltOutside, string? Problem)
{
	public int OutsideErrors => (HostOutside?.Errors ?? 0) + (MemberOutside?.Errors ?? 0) + (AltOutside?.Errors ?? 0);

	public int OutsideWarnings => (HostOutside?.Warnings ?? 0) + (MemberOutside?.Warnings ?? 0) + (AltOutside?.Warnings ?? 0);

	internal static SuiteLogs From(CaseLogs total, IReadOnlyList<CaseLogs> cases)
	{
		return new SuiteLogs(total.Host, total.Member, total.Alt,
			Outside(total.Host, row => row.Host), Outside(total.Member, row => row.Member), Outside(total.Alt, row => row.Alt), total.Problem);

		LogCounts? Outside(LogCounts? all, Func<CaseLogs, LogCounts?> select)
		{
			if (all == null)
			{
				return null;
			}
			var counts = cases.Select(select).OfType<LogCounts>().ToArray();
			var warnings = counts.Sum(c => c.Warnings);
			var errors = counts.Sum(c => c.Errors);
			// Subtracting counts cannot locate the first sample when both windows have messages.
			return new LogCounts(Math.Max(0, all.Warnings - warnings), Math.Max(0, all.Errors - errors),
				warnings == 0 ? all.FirstWarning : "", errors == 0 ? all.FirstError : "", errors == 0 ? all.SecondError : "");
		}
	}
}
