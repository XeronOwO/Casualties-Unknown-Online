using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.Win32;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Restores Unity's native display preferences after the desktop acceptance process exits.</summary>
internal static class DesktopDisplayPreferences
{
	private const string WatchCommand = "watch-desktop-display";
	private static readonly string Journal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		"CasualtiesUnknownOnline", "Acceptance", "desktop-display.json");

	private sealed record Receipt(int Pid, long Started, string RegistryPath, Dictionary<string, int> Preferences);

	internal static Process StartWatcher(string gameDir, Process game)
	{
		using var guard = TakeGuard();
		try
		{
			if (ReadReceipt() is { } interrupted)
			{
				using var previous = FindProcess(interrupted.Pid, interrupted.Started);
				if (previous is not null)
				{
					throw new CommandFailure(2, "A desktop acceptance client still owns the display preferences.");
				}

				Restore(interrupted);
			}

			var identity = File.ReadAllLines(Path.Combine(gameDir, "CasualtiesUnknown_Data", "app.info"));
			if (identity.Length < 2 || identity.Take(2).Any(part => string.IsNullOrWhiteSpace(part) || part.Contains('\\')))
			{
				throw new InvalidOperationException("The game install does not name its Unity company and product in app.info.");
			}

			var path = $@"Software\{identity[0]}\{identity[1]}";
			using var key = Registry.CurrentUser.OpenSubKey(path);
			var receipt = new Receipt(game.Id, game.StartTime.ToFileTimeUtc(), path,
				DisplayValues(key).ToDictionary(name => name, name => (int)key!.GetValue(name)!));
			Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
			var pending = Journal + ".pending";
			File.WriteAllText(pending, JsonSerializer.Serialize(receipt));
			File.Move(pending, Journal);

			var info = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
			foreach (var argument in new[] { Assembly.GetExecutingAssembly().Location, WatchCommand,
				receipt.Pid.ToString(CultureInfo.InvariantCulture), receipt.Started.ToString(CultureInfo.InvariantCulture) })
			{
				info.ArgumentList.Add(argument);
			}

			return Process.Start(info) ?? throw new InvalidOperationException("The desktop display watcher did not start.");
		}
		finally
		{
			guard.ReleaseMutex();
		}
	}

	internal static int Watch(string[] args)
	{
		if (args.Length != 2 || !int.TryParse(args[0], CultureInfo.InvariantCulture, out var pid)
			|| !long.TryParse(args[1], CultureInfo.InvariantCulture, out var started))
		{
			return 64;
		}

		using var game = FindProcess(pid, started);
		game?.WaitForExit();
		using var guard = TakeGuard();
		try
		{
			if (ReadReceipt() is { } receipt && receipt.Pid == pid && receipt.Started == started)
			{
				Restore(receipt);
			}
		}
		finally
		{
			guard.ReleaseMutex();
		}

		return 0;
	}

	private static Receipt? ReadReceipt() => File.Exists(Journal)
		? JsonSerializer.Deserialize<Receipt>(File.ReadAllText(Journal)) ?? throw new InvalidDataException("The desktop display journal is empty.")
		: null;

	private static IEnumerable<string> DisplayValues(RegistryKey? key) => key is null ? [] : key.GetValueNames().Where(name =>
		(name.StartsWith("Screenmanager ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("UnitySelectMonitor_", StringComparison.OrdinalIgnoreCase))
		&& key.GetValueKind(name) == RegistryValueKind.DWord);

	private static void Restore(Receipt receipt)
	{
		using var key = Registry.CurrentUser.OpenSubKey(receipt.RegistryPath, writable: true);
		if (key is not null)
		{
			foreach (var name in DisplayValues(key).Where(name => !receipt.Preferences.ContainsKey(name)))
			{
				key.DeleteValue(name, throwOnMissingValue: false);
			}
		}

		if (receipt.Preferences.Count != 0)
		{
			using var writable = key is null ? Registry.CurrentUser.CreateSubKey(receipt.RegistryPath) : null;
			foreach (var (name, value) in receipt.Preferences)
			{
				(key ?? writable!).SetValue(name, value, RegistryValueKind.DWord);
			}
		}

		File.Delete(Journal);
	}

	private static Process? FindProcess(int pid, long started)
	{
		Process? process = null;
		try
		{
			process = Process.GetProcessById(pid);
			_ = process.SafeHandle;
			if (!process.HasExited && process.StartTime.ToFileTimeUtc() == started)
			{
				return process;
			}
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			// Either the game exited before the watcher opened it or Windows has reclaimed the PID.
		}

		process?.Dispose();
		return null;
	}

	private static Mutex TakeGuard()
	{
		var mutex = new Mutex(false, @"Local\CasualtiesUnknownOnline.AcceptanceDesktopDisplay");
		try
		{
			mutex.WaitOne();
		}
		catch (AbandonedMutexException)
		{
			// The receipt is committed before the game can run, so a new owner can finish the previous restore.
		}

		return mutex;
	}
}
