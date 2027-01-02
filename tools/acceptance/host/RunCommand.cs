using System.Diagnostics;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>
/// The batch command the run script carried: build the suite before any client starts, launch the pair,
/// then start the prebuilt suite and print the three timings separately, so a regression cannot hide
/// behind one number. A build must not leave MSBuild nodes behind — the suite runs repeatedly.
/// </summary>
internal static class RunCommand
{
	internal const string Usage =
		"run --game-dir <install> [--out <dir>] [--suite <names|core|all>] [--fresh] [--parallel-setup] [--owned|--no-launch|--reuse] " +
		"[--cold-continue (owned dense-movement only)] [--delay-between-cases <s>] [--all] [--pids <file>] " +
		"[--steam-exe <exe>] [--sandboxie <start.exe>] [--guest-box <box>] [--guest-root <install>] " +
		"[--alt-box <box>] [--alt-root <install>] [--host-url <ws>] [--guest-url <ws>] [--alt-url <ws>] " +
		"[--host-box <box>] [--host-root <install>] [--ip-port <port>] [--frames <dir>] [--frames-interval-ms <n>]";

	public static int Run(string[] args)
	{
		var arguments = new Arguments(args, Usage);
		var repoRoot = RepoPaths.RepositoryRoot();
		var outDir = arguments.Optional("out") ?? Path.Combine(repoRoot, ".acceptance", "suite");
		var saveRoot = Path.Combine(outDir, "saves");
		var pidsPath = arguments.Optional("pids") ?? Path.Combine(outDir, "pids.json");
		var gameDir = arguments.Required("game-dir");
		var owned = arguments.Optional("owned") is not null;
		var coldContinue = arguments.Optional("cold-continue") is not null;
		if (coldContinue && (!owned || arguments.Optional("suite") != "dense-movement"
			|| arguments.Optional("all") is not null || arguments.Optional("reuse") is not null
			|| arguments.Optional("out") is null || Path.Exists(outDir)))
		{
			throw new CommandFailure(64, "--cold-continue requires --owned --suite dense-movement and a new --out directory.");
		}
		var tileStart = arguments.Optional("tile-start");
		PairRunCommand.CheckCoordinator(owned && tileStart is not null);

		var stopFile = owned ? arguments.Optional("stop-file") : null;
		var ipPort = arguments.OptionalNumber("ip-port", 7777);
		if (ipPort is < 1 or > 65535 || (owned && arguments.Optional("no-launch") is not null))
		{
			throw new CommandFailure(64, "An IP-direct port must be in 1..65535 and a managed run must launch its clients.");
		}

		Directory.CreateDirectory(outDir);
		if (stopFile is not null)
		{
			// The coordinator forwards Ctrl+C through the stop file. This process
			// must remain alive long enough to dispose of its own clients.
			Console.CancelKeyPress += (_, eventArgs) => eventArgs.Cancel = true;
		}

		Environment.SetEnvironmentVariable("MSBUILDDISABLENODEREUSE", "1");
		Environment.SetEnvironmentVariable("DOTNET_CLI_USE_MSBUILD_SERVER", "0");

		var buildWatch = Stopwatch.StartNew();
		if (arguments.Optional("no-build") is null)
		{
			var buildExit = RunProcess("dotnet", AcceptanceSuite.AcceptanceBuild.SuiteBuildArguments(repoRoot), repoRoot);
			if (buildExit != 0)
			{
				Console.Error.WriteLine("the acceptance suite did not build");
				return buildExit;
			}
		}

		buildWatch.Stop();
		var suiteDll = AcceptanceSuite.AcceptanceBuild.Suite(repoRoot);
		if (!File.Exists(suiteDll))
		{
			Console.Error.WriteLine($"Build the matching acceptance suite before launching clients. Missing file: {suiteDll}");
			return 1;
		}

		var launchWatch = Stopwatch.StartNew();
		var routing = new List<string>();
		foreach (var name in new[] { "facts", "host-box", "host-root", "steam-exe", "sandboxie", "guest-box", "guest-root", "alt-box", "alt-root", "host-url", "guest-url", "alt-url" })
		{
			if (arguments.Optional(name) is { } value)
			{
				routing.AddRange(["--" + name, value]);
			}
		}

		ClientLauncher.LauncherOptions? launchOptions = null;
		if (arguments.Optional("no-launch") is null)
		{
			var launchArgs = new List<string>
			{
				"--game-dir", gameDir,
				"--out-dir", outDir,
				"--save-root", saveRoot,
				"--pids", pidsPath,
			};
			// The third client is a row's own requirement, not an extra: `two-member-continue` reads both members'
			// views, and a slice that never started the alt endpoint failed the row as "the driver at
			// ws://127.0.0.1:18592 did not answer: Unable to connect to the remote server" (measured 2026-11-27 00:28).
			var suiteNames = arguments.Optional("suite") ?? "all";
			if (arguments.Optional("all") is not null
				|| string.Equals(suiteNames, "all", StringComparison.Ordinal)
				|| suiteNames.Contains("two-member", StringComparison.Ordinal))
			{
				launchArgs.Add("--all");
			}

			launchArgs.AddRange(routing);

			if (owned)
			{
				launchArgs.AddRange(["--owned", "--ready-timeout", "60"]);
				if (tileStart is not null)
				{
					launchArgs.AddRange(["--tile-start", tileStart]);
				}
			}
			else if (arguments.Optional("reuse") is null)
			{
				launchArgs.Add("--restart");
			}

			launchOptions = LaunchCommand.Resolve([.. launchArgs]);
		}

		var hostRoot = launchOptions?.HostRoot ?? arguments.Optional("host-root");
		var hostBox = launchOptions?.HostBox ?? arguments.Optional("host-box");
		var hostSaveRoot = hostRoot is not null && (owned || !string.IsNullOrWhiteSpace(hostBox))
			? BoxedSaveRoot(gameDir, hostRoot, saveRoot, hostBox)
			: null;
		using var launcher = launchOptions is null ? null : new ClientLauncher(launchOptions);
		if (launcher is not null)
		{
			if (!launcher.Launch(Stopping))
			{
				if (Stopping())
				{
					return 130;
				}

				Console.Error.WriteLine("the acceptance clients did not start");
				return Endpoints.IsOpen(launchOptions!.HostUrl) ? 7 : 6;
			}

			launcher.WritePids();
		}

		launchWatch.Stop();

		var suiteArgs = new List<string>
		{
			"--suite", arguments.Optional("suite") ?? "all",
			"--game-dir", gameDir,
			"--save-root", saveRoot,
			"--pids", pidsPath,
			"--ip-port", ipPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
		};
		AddSuiteOption("--host", launchOptions?.HostUrl ?? arguments.Optional("host-url"));
		AddSuiteOption("--member-host", launchOptions?.GuestUrl ?? arguments.Optional("guest-url"));
		AddSuiteOption("--alt", launchOptions?.AltUrl ?? arguments.Optional("alt-url"));
		AddSuiteOption("--host-root", hostRoot);
		AddSuiteOption("--host-save-root", hostSaveRoot);
		if (owned)
		{
			suiteArgs.Add("--no-relaunch");
		}
		else if (routing.Count > 0)
		{
			var profile = Path.GetFullPath(Path.Combine(outDir, "launch-profile.json"));
			File.WriteAllText(profile, JsonSerializer.Serialize(routing));
			suiteArgs.AddRange(["--launch-profile", profile]);
		}
		if (arguments.Optional("fresh") is not null)
		{
			suiteArgs.Add("--fresh");
		}

		if (arguments.Optional("parallel-setup") is not null)
		{
			suiteArgs.Add("--parallel-setup");
		}

		var delay = arguments.Optional("delay-between-cases");
		if (delay is not null)
		{
			suiteArgs.Add("--delay-between-cases");
			suiteArgs.Add(delay);
		}

		var framesDir = arguments.Optional("frames");
		var framesInterval = arguments.OptionalNumber("frames-interval-ms", 700);
		var exit = RunLeg(outDir);
		if (exit != 0 || !coldContinue)
		{
			return exit;
		}

		var baseline = Path.Combine(hostSaveRoot ?? saveRoot, AcceptanceSuite.Cases.DenseMovementCase.BaselineName);
		if (!File.Exists(baseline))
		{
			throw new CommandFailure(1, "Missing saved item baseline. Refusing to measure a second fresh world.");
		}

		Console.WriteLine("Restarting both clients to continue the saved dense world.");
		// A failed restart must remain distinguishable from a completed single run during cleanup.
		var continued = Directory.CreateDirectory(Path.Combine(outDir, "continued"));
		buildWatch.Reset();
		launchWatch.Restart();
		launcher!.RestartPair(Stopping);
		launchWatch.Stop();
		return RunLeg(continued.FullName);

		int RunLeg(string directory)
		{
			var reportDir = Path.Combine(directory, "report");
			Directory.CreateDirectory(reportDir);
			using var frames = framesDir is null ? null : new FrameRecorder(Path.Combine(directory, framesDir), pidsPath, framesInterval);
			var suiteWatch = Stopwatch.StartNew();
			var suiteExit = RunProcess("dotnet", [suiteDll, .. suiteArgs, "--out", reportDir], repoRoot, Path.Combine(directory, "suite.log"),
				stopFile is null ? null : Stopping, owned ? launcher : null);
			suiteWatch.Stop();
			if (owned && suiteExit == 1 && launcher is not null)
			{
				SaveInterruptionEvidence(launcher, reportDir);
			}
			if (frames is not null)
			{
				Console.WriteLine($"frames: {frames.Captured} frame(s) under {Path.Combine(directory, framesDir!)}");
			}
			Console.WriteLine(
				$"suite build: {buildWatch.Elapsed.TotalSeconds:F1}s; launch to endpoints: {launchWatch.Elapsed.TotalSeconds:F1}s; " +
				$"suite wall: {suiteWatch.Elapsed.TotalSeconds:F1}s; exit: {suiteExit}");
			return suiteExit;
		}

		bool Stopping() => File.Exists(stopFile);

		void AddSuiteOption(string name, string? value)
		{
			if (value is not null)
			{
				suiteArgs.AddRange([name, value]);
			}
		}
	}

	private static void SaveInterruptionEvidence(ClientLauncher launcher, string reportDir)
	{
		var path = Path.Combine(reportDir, "report.json");
		if (!File.Exists(path))
		{
			return;
		}

		using var report = JsonDocument.Parse(File.ReadAllText(path));
		if (!report.RootElement.TryGetProperty("interruption", out var detail) || detail.ValueKind != JsonValueKind.String)
		{
			return;
		}

		var endpoints = report.RootElement.TryGetProperty("unresponsiveEndpoints", out var unavailable) && unavailable.ValueKind == JsonValueKind.Array
			? unavailable.EnumerateArray().Select(item => item.GetString()).ToHashSet(StringComparer.Ordinal)
			: [];
		Parallel.ForEach(launcher.Clients, client =>
		{
			SaveLocalLogTail(client.Root, Path.Combine(reportDir, $"{client.Name}-interrupted.log"));
			if (endpoints.Contains(client.Url) && launcher.OwnedProcess(client.Name) is { } game)
			{
				HangDump.Capture(game, Path.Combine(reportDir, $"{client.Name}-interrupted.dmp"));
			}
		});
	}

	private static void SaveLocalLogTail(string install, string destination)
	{
		const int tailBytes = 256 * 1024;
		try
		{
			var dated = new FileInfo(Path.Combine(install, "BepInEx", "logs", "latest.log"));
			var path = dated.Exists && dated.Length != 0 ? dated.FullName : Path.Combine(install, "BepInEx", "LogOutput.log");
			using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			var length = source.Length;
			source.Position = Math.Max(0, length - tailBytes);
			var bytes = new byte[length - source.Position];
			var read = source.ReadAtLeast(bytes, bytes.Length, false);
			using var target = File.Create(destination);
			target.Write(bytes.AsSpan(0, read));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Console.Error.WriteLine($"[interruption] Could not save {Path.GetFileName(destination)}: {exception.Message}");
		}
	}

	private static string BoxedSaveRoot(string gameDir, string hostRoot, string saveRoot, string? hostBox)
	{
		var desktop = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDir));
		var boxed = Path.TrimEndingDirectorySeparator(Path.GetFullPath(hostRoot));
		var save = Path.GetFullPath(saveRoot);
		var gameDrive = Path.GetPathRoot(desktop)!;
		var saveDrive = Path.GetPathRoot(save)!;
		if (gameDrive.Length != 3 || saveDrive.Length != 3)
		{
			throw new CommandFailure(64, "The boxed host requires local drives for the game and its scratch saves.");
		}

		// A staged pair takes its plugins from the boxed host itself. There is no
		// matching desktop installation. Keep the save lookup in that same box.
		if (string.Equals(desktop, boxed, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(hostBox))
		{
			var view = System.Text.RegularExpressions.Regex.Match(boxed,
				@"\\Sandbox\\(?<box>[\w-]+)\\drive\\(?<letter>[a-z])\\(?<install>.+)$",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
			if (!view.Success || !string.Equals(view.Groups["box"].Value, hostBox, StringComparison.OrdinalIgnoreCase))
			{
				throw new CommandFailure(64, "The staged install must be in the selected host box.");
			}

			gameDrive = view.Groups["letter"].Value + @":\";
			desktop = gameDrive + view.Groups["install"].Value;
		}

		var suffix = Path.DirectorySeparatorChar + Path.Combine("drive", gameDrive[..1], desktop[gameDrive.Length..]);
		if (!boxed.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
		{
			throw new CommandFailure(64, "The boxed host root does not identify a Sandboxie drive view of the selected install.");
		}

		return Path.Combine(boxed[..^suffix.Length], "drive", saveDrive[..1], save[saveDrive.Length..]);
	}

	/// <summary>Runs a child with inherited console, so the suite's own output stays live and colourable.</summary>
	internal static int RunProcess(string fileName, string[] arguments, string workingDirectory, string? logPath = null,
		Func<bool>? stopping = null, ClientLauncher? supervisor = null)
	{
		if (stopping?.Invoke() == true)
		{
			return 130;
		}

		var startInfo = new ProcessStartInfo(fileName)
		{
			WorkingDirectory = workingDirectory,
			UseShellExecute = false,
			RedirectStandardOutput = logPath is not null,
			RedirectStandardError = logPath is not null,
		};
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		using var lifetime = new CancellationTokenSource();
		var recovery = supervisor is null
			? Task.CompletedTask
			: AcceptanceSuite.ManagedHostCrash.ServeAsync(startInfo, supervisor.StopForCrashCase,
				() => supervisor.RestartAfterCrashCase(stopping), lifetime.Token, supervisor.CloseForStartupCase);
		try
		{
			return WaitForSuite(startInfo, logPath, stopping);
		}
		finally
		{
			lifetime.Cancel();
			recovery.GetAwaiter().GetResult();
		}
	}

	private static int WaitForSuite(ProcessStartInfo startInfo, string? logPath, Func<bool>? stopping)
	{
		using var process = Process.Start(startInfo);
		if (process is null)
		{
			return 1;
		}

		var output = logPath is null ? null : process.StandardOutput.ReadToEndAsync();
		var errors = logPath is null ? null : process.StandardError.ReadToEndAsync();
		while (!process.WaitForExit(250))
		{
			if (stopping?.Invoke() == true)
			{
				try
				{
					process.Kill();
				}
				catch (InvalidOperationException) when (process.HasExited)
				{
				}
				process.WaitForExit();
				break;
			}
		}
		if (logPath is not null)
		{
			var stdout = output!.GetAwaiter().GetResult();
			var stderr = errors!.GetAwaiter().GetResult();
			File.WriteAllText(logPath, stdout + stderr);
			Console.Write(stdout);
			Console.Error.Write(stderr);
		}

		return stopping?.Invoke() == true ? 130 : process.ExitCode;
	}
}
