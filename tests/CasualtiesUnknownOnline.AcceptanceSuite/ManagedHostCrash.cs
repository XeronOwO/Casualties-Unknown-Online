using System.Diagnostics;
using System.IO.Pipes;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>The owning launcher verifies the live handle for each normal restart or crash test.</summary>
internal sealed class ManagedHostCrash(string? pipeName = null) : IDisposable
{
	private const string Variable = "CUO_ACCEPTANCE_CRASH_PIPE";
	private readonly NamedPipeClientStream _client = new(".", pipeName ?? Environment.GetEnvironmentVariable(Variable)
		?? throw new InvalidOperationException("The managed crash case needs its original launcher."),
		PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
	private StreamReader? _reader;
	private StreamWriter? _writer;

	internal Task StopAsync(int pid, CancellationToken token) => ConnectAsync("stop", pid, token);

	internal Task CloseAsync(int pid, CancellationToken token) => ConnectAsync("close", pid, token);

	private async Task ConnectAsync(string operation, int pid, CancellationToken token)
	{
		await _client.ConnectAsync(5000, token).ConfigureAwait(false);
		_reader = new StreamReader(_client, leaveOpen: true);
		_writer = new StreamWriter(_client, leaveOpen: true) { AutoFlush = true };
		await RequestAsync($"{operation} {pid}", token).ConfigureAwait(false);
	}

	internal Task RestartAsync(CancellationToken token) => RequestAsync("restart", token);

	private async Task RequestAsync(string command, CancellationToken token)
	{
		await _writer!.WriteLineAsync(command.AsMemory(), token).ConfigureAwait(false);
		var result = await _reader!.ReadLineAsync(token).ConfigureAwait(false);
		if (result != "ok")
		{
			throw new InvalidOperationException(result ?? "The original launcher disconnected during the crash case.");
		}
	}

	public void Dispose()
	{
		_reader?.Dispose();
		_writer?.Dispose();
		_client.Dispose();
	}

	internal static string? NameFor(ProcessStartInfo start) => start.Environment[Variable];

	internal static async Task ServeAsync(ProcessStartInfo start, Action<int> stop, Action restart, CancellationToken token, Action<int>? close = null)
	{
		var name = "cuo-crash-" + Guid.NewGuid().ToString("N");
		using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
			PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
		start.Environment[Variable] = name;
		try
		{
			do
			{
				await pipe.WaitForConnectionAsync(token).ConfigureAwait(false);
				if (!await ServeOneAsync().ConfigureAwait(false))
				{
					return;
				}
				pipe.Disconnect();
			}
			while (!token.IsCancellationRequested);
		}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
		{
			// Most suites finish without exercising this case.
		}
		catch (IOException) when (!pipe.IsConnected || token.IsCancellationRequested)
		{
			// A cancelled or failed case can close the channel before its reply.
		}

		async Task<bool> ServeOneAsync()
		{
			using var input = new StreamReader(pipe, leaveOpen: true);
			using var output = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
			try
			{
				var command = await input.ReadLineAsync(token).ConfigureAwait(false);
				if (command?.Split(' ') is not [var operation, var value] || !int.TryParse(value, out var pid) || pid <= 0)
				{
					throw new InvalidOperationException("Expected the original managed host identifier.");
				}
				token.ThrowIfCancellationRequested();
				var finish = operation switch
				{
					"stop" => stop,
					"close" when close != null => close,
					_ => throw new InvalidOperationException("Unsupported managed host operation."),
				};
				finish(pid);
				await output.WriteLineAsync("ok").ConfigureAwait(false);
				if (await input.ReadLineAsync(token).ConfigureAwait(false) != "restart")
				{
					return false;
				}
				token.ThrowIfCancellationRequested();
				restart();
				await output.WriteLineAsync("ok").ConfigureAwait(false);
				return operation == "close";
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				await output.WriteLineAsync("Managed restart failed: " + ex.Message).ConfigureAwait(false);
				return false;
			}
		}
	}
}
