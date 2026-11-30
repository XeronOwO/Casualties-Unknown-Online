using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Arms first-window placement around an opt-in boxed Steam invite.</summary>
internal static class SteamGuestLaunchCommand
{
	internal const string Usage = "launch-steam-guest --lobby <id> --inviter <steam-id> [--facts <md>] [--guest-box <box>] [--guest-root <install>] [--guest-url <ws>] [--sandboxie <start.exe>] [--steam-exe <exe>]";
	private const string MarkerName = "cuo-acceptance-steam-lobby.txt";

	internal static int Run(string[] args)
	{
		PairRunCommand.RefuseWhileManaged();
		var arguments = new Arguments(args, Usage);
		var lobby = ReadSteamId(arguments, "lobby");
		var inviter = ReadSteamId(arguments, "inviter");
		var facts = AcceptanceFacts.Load(arguments.Optional("facts") ?? Path.Combine(RepoPaths.RepositoryRoot(), "docs", "acceptance", "AGENTS.local.md"));
		var root = facts.Require(arguments.Optional("guest-root") ?? string.Empty, "sandbox-guest-root", "--guest-root");
		var box = facts.Require(arguments.Optional("guest-box") ?? string.Empty, "sandbox-guest-box", "--guest-box");
		var url = facts.Require(arguments.Optional("guest-url") ?? string.Empty, "hotrepl-guest-url", "--guest-url");
		var sandboxie = facts.Require(arguments.Optional("sandboxie") ?? string.Empty, "sandboxie-exe", "--sandboxie");
		var steam = facts.Require(arguments.Optional("steam-exe") ?? string.Empty, "steam-exe", "--steam-exe");
		if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "ws" || !endpoint.IsLoopback
			|| !Directory.Exists(Path.Combine(root, "BepInEx")))
		{
			throw new CommandFailure(64, "A boxed game install and a loopback guest driver endpoint are required.");
		}

		var boxed = ClientLauncher.ReadBoxProcessIds(sandboxie, box);
		if (Endpoints.IsOpen(url) || Process.GetProcessesByName("CasualtiesUnknown").Any(process => boxed.Contains(process.Id))
			|| !Process.GetProcessesByName("steam").Any(process => boxed.Contains(process.Id)))
		{
			throw new CommandFailure(2, "The guest box needs a running Steam client and an idle game and driver endpoint.");
		}

		using var quiet = WindowQuiet.Install();
		using var marker = new FileStream(Path.Combine(root, MarkerName), FileMode.CreateNew, FileAccess.Write,
			FileShare.Read | FileShare.Delete, bufferSize: 4096, FileOptions.DeleteOnClose);
		marker.Write(Encoding.ASCII.GetBytes(lobby));
		marker.Flush();
		var started = DateTime.Now;
		using var launcher = Process.Start(new ProcessStartInfo(sandboxie)
		{
			ArgumentList = { $"/box:{box}", steam, $"steam://joinlobby/4576490/{lobby}/{inviter}" },
			UseShellExecute = false,
			CreateNoWindow = true,
		}) ?? throw new InvalidOperationException("Sandboxie did not start the Steam shortcut.");

		if (!Endpoints.WaitAll([("guest", url)], 55, _ => { }) || Endpoints.ListeningProcessId(url) is not { } pid
			|| !ClientLauncher.ReadBoxProcessIds(sandboxie, box).Contains(pid))
		{
			throw new CommandFailure(7, "The Steam-started game did not open the boxed guest endpoint.");
		}

		using var guest = Process.GetProcessById(pid);
		if (guest.ProcessName != "CasualtiesUnknown" || guest.StartTime < started)
		{
			throw new CommandFailure(7, "The endpoint does not belong to the game started by this invite.");
		}
		WindowQuiet.Release(guest, tile: null, requireBottom: true);
		Console.WriteLine(JsonSerializer.Serialize(new { pid, shownAtBottom = true }));
		return 0;
	}

	private static string ReadSteamId(Arguments arguments, string name)
	{
		if (!ulong.TryParse(arguments.Required(name), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id == 0)
		{
			throw new CommandFailure(64, $"--{name} must be a nonzero Steam ID.");
		}
		return id.ToString(CultureInfo.InvariantCulture);
	}
}
