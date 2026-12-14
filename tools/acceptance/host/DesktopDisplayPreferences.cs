using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.Win32;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Restores display, language and game progress after the desktop acceptance process exits.</summary>
internal static class DesktopDisplayPreferences
{
	private const string WatchCommand = "watch-desktop-display";
	private static readonly string Journal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
		"CasualtiesUnknownOnline", "Acceptance", "desktop-display.json");

	private sealed record Receipt(int Pid, long Started, string RegistryPath, Dictionary<string, int> Preferences,
		Dictionary<string, byte[]> Languages);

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
				IntegerValues(key).ToDictionary(name => name, name => (int)key!.GetValue(name)!),
				Languages(key).ToDictionary(name => name, name => (byte[])key!.GetValue(name)!));
			Directory.CreateDirectory(Path.GetDirectoryName(Journal)!);
			var pending = Journal + ".pending";
			File.WriteAllText(pending, JsonSerializer.Serialize(receipt));
			File.Move(pending, Journal);

			var command = FormattableString.Invariant(
				$"dotnet.exe \"{Assembly.GetExecutingAssembly().Location}\" {WatchCommand} {receipt.Pid} {receipt.Started}");
			return ClientLauncher.StartDetachedDisplayWatcher(command);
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

	// Unity appends _h<hash> to PlayerPrefs names. Other mods share this registry key.
	private static IEnumerable<string> IntegerValues(RegistryKey? key) => key is null ? [] : key.GetValueNames().Where(name =>
		key.GetValueKind(name) == RegistryValueKind.DWord && (name.StartsWith("Screenmanager ", StringComparison.OrdinalIgnoreCase)
			|| name.StartsWith("UnitySelectMonitor_", StringComparison.OrdinalIgnoreCase) || IsProgress(name)));

	private static bool IsProgress(string name)
	{
		var hash = name.LastIndexOf("_h", StringComparison.Ordinal);
		if (hash < 1 || !uint.TryParse(name.AsSpan(hash + 2), NumberStyles.None, CultureInfo.InvariantCulture, out _))
		{
			return false;
		}
		var id = name[..hash];
		return id is "lastchar" or "deathcount" or "deepestlayer" or "didbasiccourse" or "tutorial" or "didbiopod"
			or "didescape" or "didmerc" or "pdaIndex" or "pdaSeed" || Indexed("wonchar") || Indexed("tutcomplete");

		bool Indexed(string prefix) => id.StartsWith(prefix, StringComparison.Ordinal)
			&& uint.TryParse(id.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out _);
	}

	private static IEnumerable<string> Languages(RegistryKey? key) => key is null ? [] : key.GetValueNames().Where(name =>
		name.StartsWith("locale_h", StringComparison.Ordinal) && uint.TryParse(name.AsSpan("locale_h".Length), NumberStyles.None,
			CultureInfo.InvariantCulture, out _) && key.GetValueKind(name) == RegistryValueKind.Binary);

	private static void Restore(Receipt receipt)
	{
		using var key = Registry.CurrentUser.OpenSubKey(receipt.RegistryPath, writable: true);
		if (key is not null)
		{
			foreach (var name in IntegerValues(key).Except(receipt.Preferences.Keys).Concat(Languages(key).Except(receipt.Languages.Keys)))
			{
				key.DeleteValue(name, throwOnMissingValue: false);
			}
		}

		if (receipt.Preferences.Count != 0 || receipt.Languages.Count != 0)
		{
			using var writable = key is null ? Registry.CurrentUser.CreateSubKey(receipt.RegistryPath) : null;
			foreach (var (name, value) in receipt.Preferences)
			{
				(key ?? writable!).SetValue(name, value, RegistryValueKind.DWord);
			}
			foreach (var (name, value) in receipt.Languages)
			{
				(key ?? writable!).SetValue(name, value, RegistryValueKind.Binary);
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
