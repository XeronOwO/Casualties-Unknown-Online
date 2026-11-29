using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceHost;

internal static class PairRunCommand
{
	private const string MachineMutex = @"Local\CasualtiesUnknownOnline.AcceptancePairs";

	private const string Usage =
		"run-pairs --game-dir <install> --out <new-dir> --suite-a <names> --suite-b <names> " +
		"[--facts <md>] [--ip-port-a <port>] [--ip-port-b <port>] [--serial] [--no-build]";

	public static int Run(string[] args)
	{
		var options = new Arguments(args, Usage);
		var repo = RepoPaths.RepositoryRoot();
		var game = Path.GetFullPath(options.Required("game-dir"));
		var output = Path.GetFullPath(options.Required("out"));
		var factsPath = Path.GetFullPath(options.Optional("facts") ?? Path.Combine(repo, "docs", "acceptance", "AGENTS.local.md"));
		var facts = AcceptanceFacts.Load(factsPath);
		var stopFile = Path.Combine(output, "stop");
		var first = LaunchCommand.Resolve(["--facts", factsPath, "--game-dir", game]);
		var secondBox = facts.Require("", "sandbox-extra-box", "--facts");
		var secondRoot = facts.Require("", "sandbox-extra-root", "--facts");
		var secondUrl = facts.Require("", "hotrepl-extra-url", "--facts");
		var firstPort = options.OptionalNumber("ip-port-a", 7777);
		var configuredPort = facts.Optional("", "ip-direct-second-port");
		var secondPort = options.OptionalNumber("ip-port-b", configuredPort is null
			? 7778 : int.Parse(configuredPort, System.Globalization.CultureInfo.InvariantCulture));
		var suiteA = Names(options.Required("suite-a"));
		var suiteB = Names(options.Required("suite-b"));
		if (suiteA.Concat(suiteB).Distinct(StringComparer.Ordinal).Count() != suiteA.Length + suiteB.Length)
		{
			throw new CommandFailure(64, "Each case must appear in exactly one managed group.");
		}

		using var exclusiveRun = new Mutex(false, MachineMutex);
		if (!TryAcquire(exclusiveRun))
		{
			throw new CommandFailure(2, "A managed acceptance run already holds the machine.");
		}

		try
		{
			return RunGroups();
		}
		finally
		{
			exclusiveRun.ReleaseMutex();
		}

		int RunGroups()
		{
			if (Directory.Exists(output) || File.Exists(output))
			{
				throw new CommandFailure(64, "The managed run needs a new output directory.");
			}

			var clients = new[] { first.HostUrl, first.GuestUrl, first.AltUrl, secondUrl };
			var boxes = new[] { first.GuestBox, first.AltBox, secondBox };
			var roots = new[] { first.GuestRoot, first.AltRoot, secondRoot }.Select(Path.GetFullPath).ToArray();
			if (first.HostBox is { Length: > 0 } || first.HostRoot is { Length: > 0 }
				|| boxes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != boxes.Length
				|| roots.Append(game).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4
				|| !File.Exists(Path.Combine(game, "CasualtiesUnknown.exe")) || roots.Any(root => !Directory.Exists(root)))
			{
				throw new CommandFailure(64, "The managed run requires one desktop install and three distinct sandbox installs.");
			}

			CheckAvailable(clients, firstPort, secondPort);
			var project = Path.Combine(repo, "tests", "CasualtiesUnknownOnline.AcceptanceSuite");
			if (options.Optional("no-build") is null
				&& RunCommand.RunProcess("dotnet", ["build", project, "--nologo", "-nodeReuse:false", "-p:UseSharedCompilation=false"], repo) != 0)
			{
				return 1;
			}

			var suiteDll = Path.Combine(project, "bin", "Debug", "net8.0", "CasualtiesUnknownOnline.AcceptanceSuite.dll");
			CheckCases(repo, suiteDll, suiteA.Concat(suiteB));
			Directory.CreateDirectory(output);
			Console.CancelKeyPress += (_, eventArgs) =>
			{
				eventArgs.Cancel = true;
				using var signal = File.Open(stopFile, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
			};
			var timer = Stopwatch.StartNew();
			var aPath = Path.Combine(output, "a");
			var bPath = Path.Combine(output, "b");
			var serial = options.Optional("serial") is not null;
			int? exitB = null;
			using var quiet = WindowQuiet.Install(output);
			using var a = StartGroup(aPath, suiteA, firstPort, "0", []);
			try
			{
				if (serial)
				{
					a.WaitForExit();
				}

				if (!File.Exists(stopFile) && (!serial || a.ExitCode == 0 || File.Exists(Path.Combine(aPath, "pids.json"))))
				{
					using var b = StartGroup(bPath, suiteB, secondPort, "2",
					[
						"--host-box", first.AltBox, "--host-root", first.AltRoot, "--host-url", first.AltUrl,
						"--guest-box", secondBox, "--guest-root", secondRoot, "--guest-url", secondUrl,
					]);
					b.WaitForExit();
					exitB = b.ExitCode;
				}
			}
			catch
			{
				using var signal = File.Open(stopFile, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
				throw;
			}
			finally
			{
				a.WaitForExit();
			}

			var passA = ReadVerdict(aPath, a.ExitCode, suiteA);
			var passB = ReadVerdict(bPath, exitB, suiteB);
			var summary = new
			{
				mode = serial ? "serial" : "parallel",
				cancelled = File.Exists(stopFile),
				wallMs = timer.Elapsed.TotalMilliseconds,
				a = new { exitCode = a.ExitCode, passed = passA, cases = suiteA, report = Path.Combine("a", "report", "report.json") },
				b = new { exitCode = exitB, passed = passB, cases = suiteB, report = Path.Combine("b", "report", "report.json") },
			};
			var json = JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(Path.Combine(output, "run-pairs.json"), json);
			Console.WriteLine(json);
			return summary.cancelled ? 130 : passA && passB ? 0 : 1;
		}

		Process StartGroup(string path, string[] names, int port, string tileStart, string[] overrides)
		{
			return StartDotnet(repo, [Assembly.GetExecutingAssembly().Location, "run", "--owned", "--fresh", "--no-build",
				"--game-dir", game, "--facts", factsPath, "--out", path, "--tile-start", tileStart, "--stop-file", stopFile, "--ip-port",
				port.ToString(System.Globalization.CultureInfo.InvariantCulture), "--suite", string.Join(',', names), .. overrides]);
		}
	}

	internal static void RefuseWhileManaged()
	{
		using var mutex = new Mutex(false, MachineMutex);
		if (!TryAcquire(mutex))
		{
			throw new CommandFailure(2, "The managed acceptance run owns the game clients.");
		}

		mutex.ReleaseMutex();
	}

	private static bool TryAcquire(Mutex mutex)
	{
		try
		{
			return mutex.WaitOne(0);
		}
		catch (AbandonedMutexException)
		{
			// The previous coordinator is gone. The normal port and process checks still apply.
			return true;
		}
	}

	private static string[] Names(string value)
	{
		var names = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return names.Length > 0 ? names : throw new CommandFailure(64, "Each managed group needs an explicit case list.");
	}

	private static void CheckCases(string repo, string suite, IEnumerable<string> names)
	{
		using var list = StartDotnet(repo, [suite, "--list"], capture: true);
		var output = list.StandardOutput.ReadToEnd();
		list.WaitForExit();
		if (list.ExitCode != 0)
		{
			throw new CommandFailure(64, "The suite could not list its cases.");
		}

		var supported = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(line => line.Split('\t'))
			.Where(fields => fields.Length == 3 && fields[0] != "two-member-continue" && fields[2] != "ClientRestart")
			.Select(fields => fields[0]).ToHashSet(StringComparer.Ordinal);
		var unsupported = names.Where(name => !supported.Contains(name)).ToArray();
		if (unsupported.Length > 0)
		{
			throw new CommandFailure(64, $"The managed two-client run cannot run these cases: {string.Join(", ", unsupported)}.");
		}
	}

	private static void CheckAvailable(IEnumerable<string> endpoints, int firstPort, int secondPort)
	{
		var ports = new HashSet<int>();
		foreach (var endpoint in endpoints)
		{
			if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "ws"
				|| uri.Host != IPAddress.Loopback.ToString() || !ports.Add(uri.Port))
			{
				throw new CommandFailure(64, "Each managed driver needs a distinct ws://127.0.0.1 port.");
			}
		}

		if (firstPort is < 1 or > 65535 || secondPort is < 1 or > 65535 || !ports.Add(firstPort) || !ports.Add(secondPort))
		{
			throw new CommandFailure(64, "Both groups need distinct IP-direct ports outside the four driver ports.");
		}

		var network = IPGlobalProperties.GetIPGlobalProperties();
		var busy = network.GetActiveTcpListeners().Concat(network.GetActiveUdpListeners()).FirstOrDefault(address => ports.Contains(address.Port));
		if (busy is not null || Process.GetProcessesByName("CasualtiesUnknown").Length > 0)
		{
			throw new CommandFailure(2, "A game or a configured port is already active. No managed client was started.");
		}
	}

	private static Process StartDotnet(string repo, string[] args, bool capture = false)
	{
		var info = new ProcessStartInfo("dotnet") { WorkingDirectory = repo, UseShellExecute = false, RedirectStandardOutput = capture };
		foreach (var argument in args)
		{
			info.ArgumentList.Add(argument);
		}

		return Process.Start(info) ?? throw new InvalidOperationException("The managed suite process did not start.");
	}

	private static bool ReadVerdict(string group, int? exitCode, string[] expected)
	{
		var report = Path.Combine(group, "report", "report.json");
		if (exitCode != 0 || !File.Exists(report))
		{
			return false;
		}

		using var document = JsonDocument.Parse(File.ReadAllText(report));
		var cases = document.RootElement.GetProperty("cases").EnumerateArray().ToArray();
		return cases.Length == expected.Length && cases.All(item => item.GetProperty("verdict").GetString() == "PASS")
			&& cases.Select(item => item.GetProperty("name").GetString()).ToHashSet(StringComparer.Ordinal).SetEquals(expected);
	}
}
