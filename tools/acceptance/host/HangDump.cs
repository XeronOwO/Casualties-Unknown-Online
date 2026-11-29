using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CasualtiesUnknownOnline.AcceptanceHost;

internal static class HangDump
{
	private const uint MiniDumpWithThreadInfo = 0x1000;

	public static void Capture(Process game, string destination)
	{
		try
		{
			if (game.HasExited)
			{
				Console.Error.WriteLine($"[interruption] PID {game.Id} exited before its dump could be captured.");
				return;
			}

			// Keep DbgHelp in a separate process so it can be stopped without delaying client cleanup.
			var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
			startInfo.ArgumentList.Add(typeof(HangDump).Assembly.Location);
			startInfo.ArgumentList.Add("capture-hang-dump");
			startInfo.ArgumentList.Add(game.Id.ToString(CultureInfo.InvariantCulture));
			startInfo.ArgumentList.Add(game.StartTime.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture));
			startInfo.ArgumentList.Add(Path.GetFullPath(destination));
			using var writer = Process.Start(startInfo) ?? throw new InvalidOperationException("The hang dump writer did not start.");
			if (!writer.WaitForExit(8_000))
			{
				writer.Kill();
				Console.Error.WriteLine($"[interruption] Dump writer for PID {game.Id} exceeded 8 seconds.");
				return;
			}

			if (writer.ExitCode == 0)
			{
				Console.WriteLine($"[interruption] Saved {Path.GetFileName(destination)} for PID {game.Id}.");
			}
			else
			{
				Console.Error.WriteLine($"[interruption] Dump writer for PID {game.Id} exited with code {writer.ExitCode}.");
			}
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
		{
			Console.Error.WriteLine($"[interruption] Could not save {Path.GetFileName(destination)}: {exception.Message}");
		}
	}

	public static int Write(string[] args)
	{
		if (args.Length != 3 || !int.TryParse(args[0], CultureInfo.InvariantCulture, out var pid)
			|| !long.TryParse(args[1], CultureInfo.InvariantCulture, out var started))
		{
			return 64;
		}

		using var game = Process.GetProcessById(pid);
		var handle = game.SafeHandle;
		if (game.HasExited || !string.Equals(game.ProcessName, "CasualtiesUnknown", StringComparison.OrdinalIgnoreCase)
			|| game.StartTime.ToFileTimeUtc() != started)
		{
			throw new InvalidOperationException("The dump target no longer matches the owned game process.");
		}

		var destination = args[2];
		var partial = destination + ".partial";
		using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
		{
			if (!MiniDumpWriteDump(handle, pid, file.SafeFileHandle, MiniDumpWithThreadInfo, 0, 0, 0))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
		}

		File.Move(partial, destination);
		return 0;
	}

	[DllImport("DbgHelp.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool MiniDumpWriteDump(SafeProcessHandle process, int pid, SafeFileHandle file, uint dumpType,
		nint exception, nint userStreams, nint callback);
}
