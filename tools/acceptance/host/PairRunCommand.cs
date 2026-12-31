using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceHost;

internal static class PairRunCommand
{
	private const string MachineMutex = @"Local\CasualtiesUnknownOnline.AcceptancePairs";

	internal const string Usage =
		"run-pairs --game-dir <install> --out <new-dir> (--suite-a <names> --suite-b <names> | --balance-from <report.json>) " +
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
		var timingReport = options.Optional("balance-from");
		if (timingReport is not null && (options.Optional("suite-a") is not null || options.Optional("suite-b") is not null))
		{
			throw new CommandFailure(64, "Choose explicit suites or a timing report.");
		}
		var explicitA = timingReport is null ? Names(options.Required("suite-a")) : [];
		var explicitB = timingReport is null ? Names(options.Required("suite-b")) : [];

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
			ClientLauncher.RejectElevationCompatibilityLayer();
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
			if (options.Optional("no-build") is null
				&& RunCommand.RunProcess("dotnet", AcceptanceSuite.AcceptanceBuild.SuiteBuildArguments(repo), repo) != 0)
			{
				return 1;
			}

			var suiteDll = AcceptanceSuite.AcceptanceBuild.Suite(repo);
			if (!File.Exists(suiteDll))
			{
				throw new CommandFailure(1, $"Build the matching acceptance suite first. Missing file: {suiteDll}");
			}
			var (eligible, deferred) = ReadCases(repo, suiteDll);
			var plan = timingReport is null
				? new PairCasePlan(explicitA, explicitB, [], null, null)
				: PairCasePlan.Balance(timingReport, eligible, deferred);
			var (suiteA, suiteB, _, _, _) = plan;
			CheckCases(eligible, suiteA, suiteB);
			Directory.CreateDirectory(output);
			if (timingReport is not null)
			{
				File.WriteAllText(Path.Combine(output, "pair-plan.json"), JsonSerializer.Serialize(plan,
					new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
				Console.WriteLine($"Balanced {suiteA.Length} + {suiteB.Length} cases. Deferred: {string.Join(", ", plan.Deferred)}.");
			}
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
			using var quiet = WindowQuiet.Install();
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
				deferred = plan.Deferred,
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

	internal static void CheckCoordinator(bool tiledGroup)
	{
		using var mutex = new Mutex(false, MachineMutex);
		if (!TryAcquire(mutex))
		{
			if (tiledGroup)
			{
				return;
			}
			throw new CommandFailure(2, "The managed acceptance run owns the game clients.");
		}

		mutex.ReleaseMutex();
		if (tiledGroup)
		{
			throw new CommandFailure(64, "A tiled group requires the run-pairs coordinator and its startup hook.");
		}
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

	private static (string[] Eligible, string[] Deferred) ReadCases(string repo, string suite)
	{
		using var list = StartDotnet(repo, [suite, "--list"], capture: true);
		var (output, error) = ToolProcessOutput.Read(list, seconds: 30);
		if (list.ExitCode != 0)
		{
			throw new CommandFailure(64, "The suite could not list its cases. " + error.Trim());
		}

		var cases = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(line => line.Split('\t'))
			.Where(fields => fields.Length == 3).ToArray();
		return ([.. cases.Where(fields => !Deferred(fields)).Select(fields => fields[0])],
			[.. cases.Where(Deferred).Select(fields => fields[0])]);

		static bool Deferred(string[] fields) => fields[0].StartsWith("two-member-", StringComparison.Ordinal) || fields[2] == "ClientRestart";
	}

	private static void CheckCases(string[] eligible, string[] suiteA, string[] suiteB)
	{
		var names = suiteA.Concat(suiteB).ToArray();
		if (suiteA.Length == 0 || suiteB.Length == 0 || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
		{
			throw new CommandFailure(64, "Each case must appear in exactly one managed group, and both groups need cases.");
		}

		var unsupported = names.Except(eligible, StringComparer.Ordinal).ToArray();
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
		var info = new ProcessStartInfo("dotnet")
		{
			WorkingDirectory = repo,
			UseShellExecute = false,
			RedirectStandardOutput = capture,
			RedirectStandardError = capture
		};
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
