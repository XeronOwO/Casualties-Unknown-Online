using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>
/// The driver socket: the acceptance channel's eval protocol. One frame in (`eval`, an id and a
/// snippet), one answer out (`eval_result` with the snippet's JSON value, or `eval_error` with the
/// reason); frames belonging to another id are skipped. A snippet that answers nothing is an error
/// here, because a case that silently reads nothing would otherwise pass on a missing answer.
/// </summary>
internal sealed partial class DriverClient(string url, int evalTimeoutMs = 60_000) : IAsyncDisposable
{
	private ClientWebSocket _socket = new();
	private readonly int _evalTimeoutMs = evalTimeoutMs;
	// One socket carries one question at a time: a frame is matched to its answer by id and every other frame is
	// dropped, so two callers that share an endpoint each discard the other's answer and both wait out the deadline.
	// Measured 2026-11-29 on the member endpoint after the suite's reads were made concurrent: HotRepl logged
	// "Client connected" then "Socket error ... 远程主机强迫关闭了一个现有的连接", while the suite read "the client closed
	// the connection before answering" from the clear-then-rejoin step of the save-continue row. Different endpoints
	// still go at once; this gate only serialises the frames of one.
	private readonly SemaphoreSlim _oneAtATime = new(1, 1);

	public string Url { get; } = url;

	internal async Task EnsureConnectedAsync(CancellationToken cancellationToken)
	{
		await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await ConnectIfNeededAsync(cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_oneAtATime.Release();
		}
	}

	private async Task ConnectIfNeededAsync(CancellationToken cancellationToken)
	{
		if (_socket.State == WebSocketState.Open)
		{
			return;
		}
		if (_socket.State != WebSocketState.None)
		{
			_socket.Dispose();
			_socket = new ClientWebSocket();
		}
		// The driver is a loopback socket, and this machine's system proxy (a local Clash) answers a
		// CONNECT for 127.0.0.1 with a refusal: the socket then fails before the game is ever asked.
		// A loopback endpoint must never go through a proxy (measured: the suite refused 18591 while
		// a direct ClientWebSocket to the same URL answered).
		_socket.Options.Proxy = null;
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		deadline.CancelAfter(TimeSpan.FromSeconds(15));
		var ready = false;
		try
		{
			await _socket.ConnectAsync(new Uri(Url), deadline.Token).ConfigureAwait(false);
			await SelectEvaluatorAsync(deadline.Token).ConfigureAwait(false);
			ready = true;
		}
		catch (JsonException exception)
		{
			throw new DriverException("invalid JSON in the evaluator handshake", exception);
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new DriverTimeoutException($"the driver at {Url} did not complete the connection and evaluator handshake within 15 s", exception);
		}
		catch (Exception exception) when (exception is WebSocketException or IOException)
		{
			cancellationToken.ThrowIfCancellationRequested();
			// A client that is down is a case finding, not a suite crash: every caller records a
			// DriverException as the row's problem (2026-11-20: the host-crash row killed the host driver and
			// the raw WebSocketException escaped the suite's log read at Suite.cs:346).
			throw new DriverException($"the driver at {Url} did not answer: {exception.Message}", exception);
		}
		finally
		{
			// The socket may still be open after the evaluator rejected the handshake.
			if (!ready)
			{
				_socket.Dispose();
			}
		}
	}

	/// <summary>
	/// The 1.0.2 game no longer ships Mono.CSharp, so HotRepl's default Mono evaluator cannot compile a
	/// snippet. Its Roslyn evaluator is shipped with the plugin; select it per connection before the first
	/// eval. The driver snippets are still written in the one-expression shape both evaluators accept.
	/// </summary>
	private async Task SelectEvaluatorAsync(CancellationToken cancellationToken)
	{
		var id = Guid.NewGuid().ToString("N");
		var frame = JsonSerializer.Serialize(new { type = "select_evaluator", id, evaluator = "Roslyn.Script" });
		await SendAsync(frame, cancellationToken).ConfigureAwait(false);
		while (true)
		{
			var text = await ReceiveAsync(cancellationToken).ConfigureAwait(false);
			using var document = JsonDocument.Parse(text);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				throw new DriverException("invalid JSON frame in the evaluator handshake");
			}
			if (!root.TryGetProperty("id", out var idElement)
				|| idElement.ValueKind != JsonValueKind.String
				|| !string.Equals(idElement.GetString(), id, StringComparison.Ordinal))
			{
				continue;
			}

			var type = root.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String ? typeElement.GetString() : null;
			if (string.Equals(type, "select_evaluator_result", StringComparison.Ordinal)
				&& root.TryGetProperty("success", out var success)
				&& success.ValueKind == JsonValueKind.True)
			{
				return;
			}

			var detail = root.TryGetProperty("error", out var error) ? error.GetRawText() : text;
			throw new DriverException($"the client refused the Roslyn evaluator: {detail}");
		}
	}

	/// <summary>Replay only known observations. A lost reply cannot tell us whether an action ran.</summary>
	public async Task<JsonElement?> EvalAsync(string code, string label, CancellationToken cancellationToken,
		bool allowNoValue = false, bool replaySafe = false)
	{
		await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await ConnectIfNeededAsync(cancellationToken).ConfigureAwait(false);
			return await EvalQueuedAsync(code, label, cancellationToken, allowNoValue, replaySafe).ConfigureAwait(false);
		}
		catch (JsonException exception)
		{
			throw new DriverException($"the driver returned invalid JSON for '{label}'", exception);
		}
		finally
		{
			_oneAtATime.Release();
		}
	}

	private async Task<JsonElement?> EvalQueuedAsync(string code, string label, CancellationToken cancellationToken, bool allowNoValue, bool replaySafe)
	{
		try
		{
			return await EvalOnceAsync(code, label, cancellationToken, allowNoValue).ConfigureAwait(false);
		}
		catch (OperationCanceledException cancelled) when (!cancellationToken.IsCancellationRequested)
		{
			// The suite's own deadline, not the caller's cancel: the client's game thread never reached
			// the eval. Name it so the row fails with a reading instead of hanging the batch.
			throw NeverAnswered(label, cancelled);
		}
		catch (Exception exception) when (exception is WebSocketException or IOException)
		{
			_socket.Dispose();
			cancellationToken.ThrowIfCancellationRequested();
			if (!replaySafe)
			{
				throw new DriverException($"the outcome of '{label}' is unknown after a disconnect. The action was not repeated.", exception);
			}
			try
			{
				await ConnectIfNeededAsync(cancellationToken).ConfigureAwait(false);
				return await EvalOnceAsync(code, label, cancellationToken, allowNoValue).ConfigureAwait(false);
			}
			catch (OperationCanceledException cancelled) when (!cancellationToken.IsCancellationRequested)
			{
				throw NeverAnswered(label, cancelled);
			}
			catch (Exception retry) when (retry is WebSocketException or IOException)
			{
				cancellationToken.ThrowIfCancellationRequested();
				throw new DriverException($"the driver at {Url} dropped while answering '{label}': {retry.Message}", retry);
			}
		}
	}

	/// <summary>The client was asked and never answered: its game thread is busy, or the socket stalled.</summary>
	private DriverTimeoutException NeverAnswered(string label, Exception inner) =>
		new($"the driver at {Url} never answered '{label}' within {_evalTimeoutMs + 15_000} ms — its game thread is busy while the client keeps running", inner);

	private async Task<JsonElement?> EvalOnceAsync(string code, string label, CancellationToken cancellationToken, bool allowNoValue)
	{
		var id = Guid.NewGuid().ToString("N");
		var frame = JsonSerializer.Serialize(new { type = "eval", id, code, timeoutMs = _evalTimeoutMs });

		// The eval budget travels with the request, but a client whose game thread never gets to the
		// eval cannot enforce it, and a suite that waits on the socket forever turns one spinning client
		// into a batch with no result (2026-11-21: the full run sat inside `starting-supplies` for ten
		// minutes while all three clients burned a core each and wrote nothing). The suite owns the
		// deadline for both halves of the round trip.
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		deadline.CancelAfter(TimeSpan.FromMilliseconds(_evalTimeoutMs + 15_000));
		await SendAsync(frame, deadline.Token).ConfigureAwait(false);

		while (true)
		{
			var text = await ReceiveAsync(deadline.Token).ConfigureAwait(false);
			using var document = JsonDocument.Parse(text);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				throw new DriverException($"invalid JSON frame for '{label}'");
			}
			if (!root.TryGetProperty("id", out var idElement)
				|| idElement.ValueKind != JsonValueKind.String
				|| !string.Equals(idElement.GetString(), id, StringComparison.Ordinal))
			{
				continue;
			}

			if (!root.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
			{
				throw new DriverException($"invalid JSON frame for '{label}'");
			}
			var type = typeElement.GetString();
			if (string.Equals(type, "eval_result", StringComparison.Ordinal))
			{
				if (root.TryGetProperty("truncated", out var truncated) && truncated.ValueKind == JsonValueKind.True)
				{
					throw new DriverException($"eval '{label}' answered with a truncated value; the answer is not usable");
				}

				if (!root.TryGetProperty("value", out var value)
					|| value.ValueKind != JsonValueKind.String
					|| string.IsNullOrEmpty(value.GetString()))
				{
					if (allowNoValue)
					{
						return null;
					}

					throw new DriverException($"eval '{label}' returned no value");
				}

				using var inner = JsonDocument.Parse(value.GetString()!);
				return inner.RootElement.Clone();
			}

			if (string.Equals(type, "eval_error", StringComparison.Ordinal))
			{
				var detail = root.TryGetProperty("error", out var error) ? error.GetRawText() : "(no error object)";
				throw new DriverException($"eval '{label}' failed: {detail}");
			}
		}
	}

	/// <summary>
	/// Run one committed recipe from <c>tools/acceptance/recipes</c>: its <c>{{s:key}}</c> placeholders
	/// become string literals and its <c>{{n:key}}</c> ones numbers, both exactly once, as the driver
	/// does — a value the recipe never uses, or a placeholder without a value, fails before the client
	/// sees the snippet.
	/// </summary>
	public async Task<JsonElement?> RecipeAsync(string name, IReadOnlyDictionary<string, string>? args, CancellationToken cancellationToken)
	{
		var path = Path.Combine(RepositoryPaths.Root, "tools", "acceptance", "recipes", name + ".cs");
		var code = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
		var used = new HashSet<string>(StringComparer.Ordinal);
		var expanded = PlaceholderPattern().Replace(code, match =>
		{
			var kind = match.Groups["kind"].Value;
			var key = match.Groups["key"].Value;
			if (!(args?.TryGetValue(key, out var value) ?? false))
			{
				throw new DriverException($"the recipe '{name}' needs an argument for '{key}'");
			}

			if (!used.Add(key))
			{
				throw new DriverException($"the recipe '{name}' places '{key}' more than once");
			}

			if (kind == "n")
			{
				if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
				{
					throw new DriverException($"the recipe '{name}' reads '{key}' as a number, but its value is '{value}'");
				}

				return value;
			}

			return JsonSerializer.Serialize(value);
		});
		return await EvalAsync(expanded, name, cancellationToken).ConfigureAwait(false);
	}

	private async Task SendAsync(string frame, CancellationToken cancellationToken)
	{
		var bytes = Encoding.UTF8.GetBytes(frame);
		await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
	}

	private async Task<string> ReceiveAsync(CancellationToken cancellationToken)
	{
		var buffer = new byte[64 * 1024];
		using var stream = new MemoryStream();
		while (true)
		{
			var result = await _socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
			if (result.MessageType == WebSocketMessageType.Close)
			{
				throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely, "the client closed the connection before answering");
			}

			stream.Write(buffer, 0, result.Count);
			if (result.EndOfMessage)
			{
				return Encoding.UTF8.GetString(stream.ToArray());
			}
		}
	}

	public async ValueTask DisposeAsync()
	{
		try
		{
			if (_socket.State == WebSocketState.Open)
			{
				using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(1));
				await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", deadline.Token).ConfigureAwait(false);
			}
		}
		catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
		{
			// The socket is released even when the peer cannot complete the close.
		}
		finally
		{
			_socket.Dispose();
		}
	}

	[GeneratedRegex(@"\{\{(?<kind>[sn]):(?<key>[A-Za-z0-9-]+)\}\}")]
	private static partial Regex PlaceholderPattern();
}

/// <summary>
/// A driver call that could not be answered. Not sealed: <see cref="ClientEndedException"/> carries the
/// exit code of a client that had already ended, and every existing handler of an unanswered call must
/// keep handling it.
/// </summary>
internal class DriverException : Exception
{
	public DriverException(string message)
		: base(message)
	{
	}

	public DriverException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}

internal sealed class DriverTimeoutException(string message, Exception innerException) : DriverException(message, innerException);

/// <summary>The repository root: the nearest ancestor of the binary that names the solution.</summary>
internal static class RepositoryPaths
{
	public static string Root { get; } = Find();

	private static string Find()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
			{
				return directory.FullName;
			}

			directory = directory.Parent;
		}

		throw new InvalidOperationException("the acceptance suite could not find the repository root above " + AppContext.BaseDirectory);
	}
}
