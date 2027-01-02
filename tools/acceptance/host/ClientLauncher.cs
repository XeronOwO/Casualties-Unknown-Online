using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>
/// Starts, reuses and stops the acceptance clients. Every machine value is passed in or read from the
/// facts file; a value found in neither place is a named error, never a guess.
///
/// One client that already answers is REUSED, never started again — the game refuses a second
/// instance, but the run must not depend on that. A box keeps its own copy of the plug-in, so the
/// desktop build is synced into the box before its process starts; a box running an older build makes
/// every reading false.
/// </summary>
internal sealed class ClientLauncher(ClientLauncher.LauncherOptions options) : IDisposable
{
	private const string GameProcessName = "CasualtiesUnknown";

	private readonly LauncherOptions _options = options;
	private readonly List<(string Name, string Url, bool Boxed, string Root, string? Box)> _clients = [];
	private readonly Dictionary<string, DateTime> _ownedStarts = [];
	private readonly Dictionary<string, Process> _ownedProcesses = [];
	private readonly StreamWriter? _logFile = OpenLog(options.OutDir);
	private readonly Dictionary<string, WindowTile> _tiles = [];
	private Process? _displayWatcher;
	private readonly Dictionary<string, ClientConfigBackup> _configBackups = [];
	private readonly HashSet<string> _watched = [];

	public IReadOnlyList<(string Name, string Url, bool Boxed, string Root, string? Box)> Clients => _clients;

	internal Process? OwnedProcess(string name) => _ownedProcesses.GetValueOrDefault(name);

	/// <summary>Everything the launcher needs, already resolved from parameters or the facts file.</summary>
	internal sealed record LauncherOptions(
		string GameDir,
		string SteamExe,
		string SandboxieExe,
		string GuestBox,
		string GuestRoot,
		string? HostBox,
		string? HostRoot,
		string AltBox,
		string AltRoot,
		string HostUrl,
		string GuestUrl,
		string AltUrl,
		string OutDir,
		bool All,
		bool Restart,
		bool Owned,
		string? Only,
		int TileStart,
		string? SaveRoot,
		string? PidsPath,
		int SteamGraceSeconds,
		int ReadyTimeoutSeconds,
		ulong? SteamLobbyId);

	public bool Launch(Func<bool>? stopping = null)
	{
		if (_options.Owned && (_options.Restart || _options.Only is not null))
		{
			throw new InvalidOperationException("A managed group launches all its clients fresh.");
		}

		RejectElevationCompatibilityLayer();
		BuildClientList();
		if (PreflightCommand.LaunchProfileIssue(_options.GameDir) is { } profileIssue)
		{
			throw new CommandFailure(2, profileIssue);
		}

		foreach (var client in _clients)
		{
			if (PreflightCommand.GameAssemblyIssue(RepoPaths.RepositoryRoot(), _options.GameDir, client.Boxed ? client.Root : null) is { } issue)
			{
				throw new CommandFailure(2, $"{client.Name} game check failed. {issue}");
			}
		}

		if (_options.SteamLobbyId is not null && (ServiceState("SbieSvc") != "RUNNING"
			|| BoxProcesses(_options.GuestBox, "steam").Count == 0 || BoxGameProcesses(_options.GuestBox).Count != 0
			|| Endpoints.IsOpen(_options.GuestUrl)))
		{
			throw new CommandFailure(2, "Steam cold launch needs a running sandbox and boxed Steam client, and an idle boxed game and driver endpoint.");
		}
		if (_options.TileStart != -1 && (_options.TileStart is not (0 or 2) || !_options.Owned || _clients.Count != 2))
		{
			throw new InvalidOperationException("A coordinator row needs a managed pair and a starting tile of 0 or 2.");
		}

		if (_clients.Any(candidate => candidate.Boxed) && ServiceState("SbieSvc") != "RUNNING")
		{
			throw new CommandFailure(2, "Sandboxie service SbieSvc is not running or its status could not be read. Start or verify it separately; acceptance never requests elevation.");
		}

		// Only run-pairs workers share their coordinator's hook, regardless of window size.
		using var quiet = _options.TileStart == -1 ? WindowQuiet.Install() : null;

		if (_options.Restart)
		{
			RestartNamed();
		}

		ApplySaveRoot();

		foreach (var client in _clients)
		{
			if (stopping?.Invoke() == true)
			{
				return false;
			}

			var alreadyRunning = Endpoints.IsOpen(client.Url) || (_options.Owned && Candidates(client).Count > 0);
			if (_options.Owned && alreadyRunning)
			{
				throw new InvalidOperationException($"The managed {client.Name} already has a client or listener.");
			}

			if (client.Boxed && !alreadyRunning && (_options.Owned || BoxGameProcesses(client.Box!).Count == 0))
			{
				SyncPlugins(client);
				EnsureBoxSteam(client.Box!);
			}
		}

		foreach (var client in _clients)
		{
			if (stopping?.Invoke() == true)
			{
				return false;
			}

			StartClient(client);
		}

		var ready = Endpoints.WaitAll([.. _clients.Select(c => (c.Name, c.Url))], _options.ReadyTimeoutSeconds, Log, stopping);
		if (ready && _options.Owned)
		{
			foreach (var client in _clients)
			{
				var owner = Endpoints.ListeningProcessId(client.Url);
				var process = _ownedProcesses.GetValueOrDefault(client.Name) ?? OwnedCandidate(client);
				if (process is null || process.Id != owner)
				{
					throw new InvalidOperationException($"The managed {client.Name} endpoint does not belong to its new game process.");
				}

				_ownedProcesses[client.Name] = process;
			}
		}

		Log($"endpoints ready={ready}");
		if (stopping?.Invoke() == true)
		{
			return false;
		}

		if (!ready && !_options.Owned && _options.SteamLobbyId is null && ServiceState("SbieSvc") == "RUNNING")
		{
			var restarted = 0;
			foreach (var client in _clients.Where(c => c.Boxed && !Endpoints.IsOpen(c.Url)))
			{
				if (BoxGameProcesses(client.Box!).Count > 0)
				{
					continue;
				}

				RestartBoxGame(client);
				restarted++;
			}

			if (restarted == 0)
			{
				Log("no boxed game died; not waiting a second round");
			}
			else
			{
				ready = Endpoints.WaitAll([.. _clients.Select(c => (c.Name, c.Url))], _options.ReadyTimeoutSeconds, Log);
				Log($"endpoints after the box restart: ready={ready}");
			}
		}

		var missing = _clients.Where(c => !Endpoints.IsOpen(c.Url)).ToList();
		if (!ready || missing.Count > 0)
		{
			foreach (var client in missing)
			{
				Log($"FAIL: {client.Name} endpoint never came up");
			}

			return false;
		}

		foreach (var client in _clients)
		{
			var listener = Endpoints.ListeningProcessId(client.Url);
			var process = _ownedProcesses.GetValueOrDefault(client.Name) ?? Candidates(client).FirstOrDefault(candidate => candidate.Id == listener);
			if (process is null || process.Id != listener)
			{
				throw new CommandFailure(7, $"The {client.Name} game does not own its driver endpoint.");
			}

			TrackConfiguration(client.Name, process);
			var tile = TileFor(client.Name);
			WindowQuiet.Release(process, tile);
			Log($"{client.Name} PID {process.Id} first bottom placement verified");
			if (tile is { } observed)
			{
				Log($"{client.Name} window verified {observed.Left},{observed.Top} {observed.Width}x{observed.Height}");
			}
		}

		Log(string.Join(", ", _clients.Select(c => c.Name)) + " up (endpoints answered)");
		return true;
	}

	private void BuildClientList()
	{
		// The host's root is the game install even when it runs inside a box: Sandboxie is given the real path and
		// redirects the writes into the box. Passing the box *name* here built `Steam2\CasualtiesUnknown.exe` and
		// started the wrong instance (measured 2026-11-26 23:00).
		var host = ("host", _options.HostUrl, !string.IsNullOrWhiteSpace(_options.HostBox), _options.HostRoot ?? _options.GameDir, _options.HostBox);
		var guest = ("guest", _options.GuestUrl, true, _options.GuestRoot, _options.GuestBox);
		var alt = ("alt", _options.AltUrl, true, _options.AltRoot, _options.AltBox);

		if (!string.IsNullOrWhiteSpace(_options.Only))
		{
			_clients.Add(_options.Only switch
			{
				"host" => host,
				"guest" => guest,
				_ => alt
			});
			return;
		}

		if (_options.All)
		{
			_clients.AddRange([host, guest, alt]);
			return;
		}

		_clients.AddRange([host, guest]);
	}

	private void StartClient((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		if (Endpoints.IsOpen(client.Url))
		{
			if (_options.Owned || _options.Restart || _options.SteamLobbyId is not null)
			{
				throw new CommandFailure(2, $"A listener appeared at the {client.Name} endpoint before launch.");
			}

			var listener = Endpoints.ListeningProcessId(client.Url);
			if (!Candidates(client).Any(process => process.Id == listener && WindowQuiet.IsAcceptanceClient(process)))
			{
				throw new CommandFailure(2, $"The {client.Name} endpoint belongs to a client outside this acceptance launcher.");
			}

			Log($"{client.Name} already running (reused)");
			return;
		}

		if (client.Boxed)
		{
			StartBoxGame(client);
			return;
		}

		var hostExe = Path.Combine(_options.GameDir, "CasualtiesUnknown.exe");
		var existingHost = HostCandidates(hostExe).FirstOrDefault();
		if (existingHost is not null)
		{
			if (_options.Owned || _options.Restart || !WindowQuiet.IsAcceptanceClient(existingHost))
			{
				throw new CommandFailure(2, "The desktop game is already running. Close it before launching acceptance.");
			}

			Log("host process exists; letting it come up");
			return;
		}

		StartDetached(new ProcessStartInfo(hostExe) { WorkingDirectory = _options.GameDir, Arguments = UnityArguments(client) }, "host", desktop: true);
		Log("host started");
	}

	private void StartBoxGame((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		var existing = BoxGameProcesses(client.Box!);
		if (existing.Count > 0)
		{
			if (_options.Owned || _options.Restart || _options.SteamLobbyId is not null || existing.Any(process => !WindowQuiet.IsAcceptanceClient(process)))
			{
				throw new CommandFailure(2, $"A game is already running in box '{client.Box}'.");
			}

			Log($"{client.Name} process exists; letting it come up");
			return;
		}

		RecordManagedStart(client.Name);
		StartDetached(
			new ProcessStartInfo(_options.SandboxieExe)
			{
				Arguments = $"/box:{client.Box} \"{Path.Combine(client.Root, "CasualtiesUnknown.exe")}\" {UnityArguments(client)}"
			},
			client.Name);
		Log($"{client.Name} started");
	}

	private string UnityArguments((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		if (PreflightCommand.LaunchProfileIssue(client.Boxed ? client.Root : _options.GameDir) is { } issue)
		{
			throw new CommandFailure(2, $"{client.Name} launch blocked. {issue}");
		}

		var arguments = "-cuo-acceptance -screen-fullscreen 0";
		if (_options.SteamLobbyId is ulong lobby)
		{
			arguments += " +connect_lobby " + lobby.ToString(CultureInfo.InvariantCulture);
		}
		// A cold Steam guest and a restarted host launch separately. Keep their role's slot
		// even when the launcher was given just one client. Never retile a reused window.
		var slot = client.Name switch { "host" => 0, "guest" => 1, _ => 2 };
		var tile = WindowTile.ReadPrimary()[Math.Max(0, _options.TileStart) + slot];
		_tiles[client.Name] = tile;
		Log($"{client.Name} tile {tile.Left},{tile.Top} {tile.Width}x{tile.Height}");
		return $"{arguments} {tile.UnityArguments}";
	}

	private WindowTile? TileFor(string name) => _tiles.TryGetValue(name, out var tile) ? tile : null;

	private void RecordManagedStart(string name)
	{
		if (_options.Owned)
		{
			_ownedStarts.Add(name, DateTime.UtcNow);
		}
	}

	/// <summary>
	/// Starts a client detached from the caller's console: the child gets private pipes this launcher
	/// drains, so a game that outlives the launcher cannot hold the caller's stdout open.
	///
	/// Measured 2026-11-20 (A3): the suite starts this launcher with <c>dotnet run … launch</c> and reads
	/// its stdout to the end (<c>SessionDriver.cs:775</c>). The launcher exited, the relaunched host
	/// answered on its port, and the suite still sat in that read: the game, started here with no
	/// redirect, had inherited the launcher's stdout pipe and kept the write end open after the
	/// launcher was gone. Handing the child its own drained pipes removes the inherited handle, so the
	/// read ends when the launcher's own process ends.
	/// </summary>
	private void StartDetached(ProcessStartInfo start, string name, bool desktop = false)
	{
		DetachStandardHandles();
		if (!_configBackups.ContainsKey(name))
		{
			var root = _clients.Single(client => client.Name == name).Root;
			_configBackups.Add(name, ClientConfigBackup.Begin(Path.Combine(root, "BepInEx", "config")));
			Log($"{name} BepInEx configuration backed up");
		}
		var commandLine = "\"" + start.FileName + "\"" + (string.IsNullOrWhiteSpace(start.Arguments) ? string.Empty : " " + start.Arguments);
		// An empty current directory is not "leave it alone": `CreateProcess` refuses the whole call with
		// ERROR_INVALID_NAME (123). The boxed client passes no working directory, which is how its start failed.
		var workingDirectory = string.IsNullOrWhiteSpace(start.WorkingDirectory) ? null : start.WorkingDirectory;
		var info = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>(), dwFlags = StartfUseShowWindow, wShowWindow = SwShowNoActivate };
		if (!CreateProcess(start.FileName, commandLine, nint.Zero, nint.Zero, false, desktop ? CreateSuspended : 0,
			nint.Zero, workingDirectory, ref info, out var created))
		{
			throw new InvalidOperationException($"could not start the {name}: CreateProcess failed with {Marshal.GetLastWin32Error()}");
		}

		Process? desktopProcess = null;
		try
		{
			if (desktop)
			{
				desktopProcess = Process.GetProcessById(created.dwProcessId);
				_ = desktopProcess.SafeHandle;
				TrackConfiguration(name, desktopProcess);
				_displayWatcher = DesktopDisplayPreferences.StartWatcher(_options.GameDir, desktopProcess);
				if (ResumeThread(created.hThread) == uint.MaxValue)
				{
					throw new InvalidOperationException($"Could not resume the desktop game: {Marshal.GetLastWin32Error()}");
				}
			}

			if (_options.Owned && desktopProcess is not null)
			{
				_ownedProcesses.Add(name, desktopProcess);
				desktopProcess = null;
			}
		}
		catch
		{
			TerminateProcess(created.hProcess, 1);
			throw;
		}
		finally
		{
			desktopProcess?.Dispose();
			CloseHandle(created.hThread);
			CloseHandle(created.hProcess);
		}

		Log($"{name} launch dispatched (PID {created.dwProcessId})");
	}

	private void TrackConfiguration(string name, Process game)
	{
		if (!_configBackups.TryGetValue(name, out var backup))
		{
			return;
		}

		backup.Attach(game, detached: !_options.Owned);
		if (!_watched.Contains(name))
		{
			var assembly = typeof(ClientLauncher).Assembly.Location;
			var directory = Path.GetDirectoryName(backup.Journal);
			using var watcher = StartDetachedWatcher($"dotnet.exe \"{assembly}\" watch-client-config \"{directory}\" {backup.Id:N}");
			_watched.Add(name);
		}
	}

	internal static Process StartDetachedWatcher(string commandLine)
	{
		// A relaunch runs beneath the suite's redirected output. The watcher outlives that launcher, so inheriting
		// even a nonstandard copy of a pipe handle would keep the completed suite from reaching EOF until the game exits.
		var info = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>() };
		if (!CreateProcess(null, commandLine, nint.Zero, nint.Zero, false, CreateNoWindow,
			nint.Zero, null, ref info, out var created))
		{
			throw new InvalidOperationException($"The acceptance watcher did not start: {Marshal.GetLastWin32Error()}");
		}

		try
		{
			// The watcher may exit between client shutdown and the launcher's check of its exit code.
			var watcher = Process.GetProcessById(created.dwProcessId);
			_ = watcher.SafeHandle;
			return watcher;
		}
		finally
		{
			CloseHandle(created.hThread);
			CloseHandle(created.hProcess);
		}
	}

	private const int CreateSuspended = 0x4;
	private const int CreateNoWindow = 0x08000000;
	private const int StartfUseShowWindow = 0x1;
	private const short SwShowNoActivate = 4;

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern uint ResumeThread(nint thread);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool TerminateProcess(nint process, uint exitCode);

	[StructLayout(LayoutKind.Sequential)]
	private struct StartupInfo
	{
		public int cb;
		public string reserved;
		public string desktop;
		public string title;
		public int x;
		public int y;
		public int xSize;
		public int ySize;
		public int xCountChars;
		public int yCountChars;
		public int fillAttribute;
		public int dwFlags;
		public short wShowWindow;
		public short cbReserved2;
		public nint lpReserved2;
		public nint stdInput;
		public nint stdOutput;
		public nint stdError;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct ProcessInformation
	{
		public nint hProcess;
		public nint hThread;
		public int dwProcessId;
		public int dwThreadId;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CreateProcess(string? applicationName, string commandLine, nint processAttributes, nint threadAttributes, bool inheritHandles, int creationFlags, nint environment, string? currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint handle);

	/// <summary>
	/// Removes this process's own standard handles from what a child inherits. A redirected child still
	/// gets the private pipes created for it; clearing the flag keeps the pipe this launcher's stdout is
	/// connected to out of the child. Without it the game holds the caller's read end open after the
	/// launcher is gone and the caller never reads its end of the stream (measured 2026-11-20, A3: the
	/// suite wrote its report at 23:04:50 and the caller's job only finished at 23:06:26, when the
	/// restarted host died). Clearing is per handle and idempotent, so every start repeats it.
	/// </summary>
	private static void DetachStandardHandles()
	{
		foreach (var which in new[] { StdInput, StdOutput, StdError })
		{
			var handle = GetStdHandle(which);
			if (handle != nint.Zero && handle != InvalidHandle)
			{
				SetHandleInformation(handle, HandleFlagInherit, 0);
			}
		}
	}

	private const int StdInput = -10;
	private const int StdOutput = -11;
	private const int StdError = -12;
	private const uint HandleFlagInherit = 0x1;
	private static readonly nint InvalidHandle = -1;

	/// <summary>
	/// Pins every game window that appears to the bottom of the desktop, from the moment it is created,
	/// without ever activating it. The game builds its own window a second or two after the process starts
	/// and asks to be shown; pushing it down afterwards is a visible pop, which the user rejected
	/// (2026-11-22: "放到桌面最下层" — it must never rise in the first place). Each handle is pinned for a
	/// few seconds after it first shows, which covers the window's own "show" call and its first frames,
	/// and then left alone so a person who raises it on purpose is not fought.
	private const int GwlExStyle = -20;
	private const long WsExNoActivate = 0x08000000;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern long GetWindowLong(nint handle, int index);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern long SetWindowLong(nint handle, int index, long value);

	[DllImport("kernel32.dll")]
	private static extern nint GetStdHandle(int which);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetHandleInformation(nint handle, uint mask, uint flags);

	/// <summary>
	/// Drains one pipe of a client the launcher started, keeping the text in <c>%TEMP%</c> instead of
	/// throwing it away. A game that ends on its own writes why on these pipes — Unity's fatal-error
	/// text and Mono's unhandled-exception banner go to stderr, never to <c>Player.log</c> — and a
	/// client that dies with only a last log line is a failure this harness has to be able to explain
	/// (measured 2026-11-20, A3: the sandboxed guest ended 0.4 s after its own session teardown with
	/// no crash report, no WER entry, and nothing else on disk).
	/// </summary>
	private static void Drain(StreamReader reader, string name, string channel) => _ = Task.Run(async () =>
	{
		try
		{
			using var sink = new FileStream(
				// The launcher's own id keeps two groups apart: both name their clients host/guest, so the file name
				// alone mixed their stderr into one log and read as one client failing twice (2026-11-26 23:05).
				Path.Combine(Path.GetTempPath(), $"cuo-client-{name}.{channel}.{Environment.ProcessId}.log"),
				FileMode.Append,
				FileAccess.Write,
				FileShare.ReadWrite);
			await reader.BaseStream.CopyToAsync(sink).ConfigureAwait(false);
		}
		catch (Exception)
		{
			// The client closed its side, or this launcher is shutting down; nothing left to drain.
		}
	});

	/// <summary>Copy the active deployment into the box before BepInEx can discover a shadow assembly.</summary>
	private void SyncPlugins((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		var desktop = Path.GetFullPath(Path.Combine(_options.GameDir, "BepInEx", "plugins"));
		var boxed = Path.GetFullPath(Path.Combine(client.Root, "BepInEx", "plugins"));
		if (string.Equals(desktop, boxed, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		var count = SyncPluginFiles(desktop, boxed);
		Log($"{client.Name} verified {count} plugin files against the desktop build");
	}

	internal static int SyncPluginFiles(string desktop, string boxed)
	{
		const string core = "CasualtiesUnknownOnline";
		using var stream = typeof(ClientLauncher).Assembly.GetManifestResourceStream("bundled-mods.json")!;
		using var manifest = JsonDocument.Parse(stream);
		var paths = new List<string>();
		foreach (var mod in manifest.RootElement.EnumerateArray())
		{
			var folder = mod.GetProperty("Folder").GetString()!;
			var files = mod.GetProperty("Assemblies").EnumerateArray().SelectMany(value =>
				new[] { value.GetString()!, Path.ChangeExtension(value.GetString()!, ".pdb") }).ToList();
			if (mod.TryGetProperty("Dependencies", out var dependencies))
			{
				files.AddRange(dependencies.EnumerateArray().Select(value => value.GetString()!));
			}

			var enabled = File.Exists(Path.Combine(desktop, folder, files[0]));
			foreach (var name in files)
			{
				var path = Path.Combine(folder, name);
				if (File.Exists(Path.Combine(desktop, core, name)) || File.Exists(Path.Combine(boxed, core, name))
					|| (!enabled && (File.Exists(Path.Combine(boxed, path)) || File.Exists(Path.Combine(desktop, path)))))
				{
					throw new IOException($"Stale plugin {name}. Deploy and verify both installations with the same edition.");
				}
				if (enabled)
				{
					paths.Add(path);
				}
			}
		}

		paths.AddRange(Directory.GetFiles(Path.Combine(desktop, core)).Select(file => Path.Combine(core, Path.GetFileName(file))));
		foreach (var relative in paths)
		{
			var source = Path.Combine(desktop, relative);
			var destination = Path.Combine(boxed, relative);
			var directory = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
			if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint)
				|| (File.Exists(destination) && File.GetAttributes(destination).HasFlag(FileAttributes.ReparsePoint)))
			{
				throw new IOException($"Cannot sync a redirected plugin path {relative}.");
			}
			File.Copy(source, destination, overwrite: true);
			using var original = File.OpenRead(source);
			using var copy = File.OpenRead(destination);
			if (!SHA256.HashData(original).AsSpan().SequenceEqual(SHA256.HashData(copy)))
			{
				throw new IOException($"Plugin hash mismatch for {relative}.");
			}
		}

		return paths.Count;
	}

	private void EnsureBoxSteam(string box)
	{
		if (BoxProcesses(box, "steam").Count > 0)
		{
			Log($"{box} has a Steam process (left alone; IP direct does not need it)");
		}
	}

	private void RestartNamed()
	{
		var previous = _clients.Select(client => (Client: client, Processes: Candidates(client))).ToArray();
		if (previous.SelectMany(slot => slot.Processes).Any(process => !WindowQuiet.IsAcceptanceClient(process)))
		{
			throw new CommandFailure(2, "A game outside this acceptance launcher is running. Close it before restarting acceptance.");
		}

		foreach (var (client, processes) in previous)
		{
			foreach (var process in processes)
			{
				if (!process.HasExited)
				{
					process.Kill();
				}
			}

			if (!WaitUntil(() => processes.All(process => process.HasExited) && !Endpoints.IsOpen(client.Url), TimeSpan.FromSeconds(10)))
			{
				throw new InvalidOperationException($"The {client.Name} process or endpoint is still active after stopping the named client.");
			}
		}

		Log("restarted: " + string.Join(", ", _clients.Select(c => c.Name)));
	}

	/// <summary>Stop only the original process behind the owned endpoint.</summary>
	private Process RequireLiveHost(int expectedPid)
	{
		var host = OwnedProcess("host");
		if (!_options.Owned || host is null || host.HasExited || host.Id != expectedPid
			|| Endpoints.ListeningProcessId(_options.HostUrl) != host.Id)
		{
			throw new InvalidOperationException("The requested host is not the live client this launcher started.");
		}

		return host;
	}

	internal void CloseForStartupCase(int expectedPid)
	{
		var host = RequireLiveHost(expectedPid);
		if (!host.CloseMainWindow() || !host.WaitForExit(15_000))
		{
			throw new TimeoutException("The managed host did not close normally for the startup check.");
		}
		Log($"startup check closed managed host {host.Id}");
	}

	internal void StopForCrashCase(int expectedPid)
	{
		var host = RequireLiveHost(expectedPid);
		host.Kill();
		if (!host.WaitForExit(10_000))
		{
			throw new TimeoutException("The managed host did not exit during the crash case.");
		}
		Log($"crash case stopped managed host {host.Id}");
	}

	internal void RestartAfterCrashCase(Func<bool>? stopping)
	{
		var previous = OwnedProcess("host");
		if (!_options.Owned || previous is null || !previous.HasExited || stopping?.Invoke() == true)
		{
			throw new InvalidOperationException("The managed host must have exited before crash recovery.");
		}

		FinishDisplayRestore();

		var client = _clients.Single(item => item.Name == "host");
		_ownedProcesses.Remove(client.Name);
		_ownedStarts.Remove(client.Name);
		previous.Dispose();
		// Launch's temporary hook ended with the first group. A replacement needs the same
		// background placement guarantee. A run-pairs coordinator still owns its shared hook.
		using var quiet = _options.TileStart == -1 ? WindowQuiet.Install() : null;
		StartClient(client);
		if (!Endpoints.WaitAll([(client.Name, client.Url)], _options.ReadyTimeoutSeconds, Log, stopping))
		{
			throw new TimeoutException("The new host did not open the expected endpoint.");
		}
		var replacement = OwnedProcess(client.Name) ?? OwnedCandidate(client);
		if (replacement is null || replacement.Id != Endpoints.ListeningProcessId(client.Url))
		{
			throw new InvalidOperationException("The replacement host does not own its endpoint.");
		}
		_ownedProcesses[client.Name] = replacement;
		TrackConfiguration(client.Name, replacement);
		WindowQuiet.Release(replacement, TileFor(client.Name));
		WritePids();
	}

	/// <summary>Keep both disposable profiles under this launcher until the restored run ends.</summary>
	internal void RestartPair(Func<bool> stopping)
	{
		if (!_options.Owned || _clients.Count != 2 || stopping()
			|| _clients.Any(client => OwnedProcess(client.Name) is not { HasExited: false } game
				|| Endpoints.ListeningProcessId(client.Url) != game.Id))
		{
			throw new InvalidOperationException("A cold Continue needs both live clients from this launcher.");
		}

		CloseOwnedClients(allowTermination: false);
		FinishDisplayRestore();
		foreach (var process in _ownedProcesses.Values)
		{
			process.Dispose();
		}
		_ownedProcesses.Clear();
		_ownedStarts.Clear();
		_clients.Clear();
		if (!Launch(stopping))
		{
			throw new InvalidOperationException("The replacement pair did not start for Continue.");
		}
		WritePids();
	}

	private void FinishDisplayRestore()
	{
		if (_displayWatcher is null)
		{
			return;
		}
		if (!_displayWatcher.WaitForExit(5000) || _displayWatcher.ExitCode != 0)
		{
			throw new InvalidOperationException("The prior desktop display preferences were not confirmed restored.");
		}
		_displayWatcher.Dispose();
		_displayWatcher = null;
	}

	public void WritePids()
	{
		if (string.IsNullOrWhiteSpace(_options.PidsPath))
		{
			return;
		}

		var hostRoot = _options.HostRoot ?? _options.GameDir;
		var hostExe = Path.GetFullPath(Path.Combine(_options.GameDir, "CasualtiesUnknown.exe"));
		var hostPid = (_options.Owned
				? [_ownedProcesses["host"]]
				: _options.HostBox is { Length: > 0 } box ? BoxGameProcesses(box) : HostCandidates(hostExe))
			.Select(process => (int?)process.Id)
			.FirstOrDefault();
		var payload = new
		{
			toolConfiguration = AcceptanceSuite.AcceptanceBuild.Configuration,
			host = new { pid = hostPid, url = _options.HostUrl, gameDir = hostRoot, root = hostRoot, box = _options.HostBox },
			guest = new
			{
				pids = BoxPids("guest", _options.GuestBox),
				url = _options.GuestUrl,
				root = _options.GuestRoot,
				box = _options.GuestBox,
			},
			alt = new
			{
				pids = BoxPids("alt", _options.AltBox),
				url = _options.AltUrl,
				root = _options.AltRoot,
				box = _options.AltBox,
			},
		};
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.PidsPath))!);
		File.WriteAllText(_options.PidsPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
		Log($"pids written (host pid {hostPid?.ToString() ?? "missing"})");

		int[] BoxPids(string name, string box)
		{
			if (_options.Owned)
			{
				return _ownedProcesses.TryGetValue(name, out var process) ? [process.Id] : [];
			}

			// A desktop-only launch can succeed without Sandboxie. Its PID receipt must not
			// invoke a stopped service's launcher for the two unused boxes.
			return string.IsNullOrWhiteSpace(box) || ServiceState("SbieSvc") != "RUNNING"
				? [] : [.. BoxGameProcesses(box).Select(process => process.Id)];
		}
	}

	private List<Process> Candidates((string Name, string Url, bool Boxed, string Root, string? Box) client) =>
		client.Boxed ? BoxGameProcesses(client.Box!) : HostCandidates(Path.GetFullPath(Path.Combine(_options.GameDir, "CasualtiesUnknown.exe")));

	private Process? OwnedCandidate((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		var process = Candidates(client).SingleOrDefault(candidate => candidate.StartTime.ToUniversalTime() >= _ownedStarts[client.Name]);
		if (process is not null)
		{
			// Hold the process object behind this PID through final cleanup.
			_ = process.SafeHandle;
		}

		return process;
	}

	public void Dispose()
	{
		try
		{
			if (_options.Owned)
			{
				CloseOwnedClients();
				FinishDisplayRestore();
			}
		}
		finally
		{
			try
			{
				RestoreConfigurations();
			}
			finally
			{
				_displayWatcher?.Dispose();
				_logFile?.Dispose();
			}
		}
	}

	private void RestoreConfigurations()
	{
		var failures = new List<Exception>();
		foreach (var client in _clients.Where(slot => _configBackups.ContainsKey(slot.Name)))
		{
			try
			{
				// A stand-alone launch outlives this command. Leave the verified game to its watcher.
				if (!_options.Owned && _watched.Contains(client.Name))
				{
					continue;
				}
				var active = Candidates(client);
				if (active.Count != 0)
				{
					if (!_options.Owned && active.Count == 1 && WindowQuiet.IsAcceptanceClient(active[0]))
					{
						TrackConfiguration(client.Name, active[0]);
						continue;
					}
					throw new InvalidOperationException("A game is still running.");
				}
				_configBackups[client.Name].Restore();
				Log($"{client.Name} BepInEx configuration restored and verified");
			}
			catch (Exception error)
			{
				failures.Add(error);
				Log($"{client.Name} configuration backup retained: {error.Message}");
			}
		}
		if (failures.Count > 0)
		{
			throw new AggregateException("Could not confirm restoration of all client configurations.", failures);
		}
	}

	private void CloseOwnedClients(bool allowTermination = true)
	{
		var failures = new List<Exception>();
		var closing = new List<(string Name, Process Process)>();
		foreach (var client in _clients.Where(client => _ownedStarts.ContainsKey(client.Name) || _ownedProcesses.ContainsKey(client.Name)))
		{
			Process? process = null;
			try
			{
				process = _ownedProcesses.GetValueOrDefault(client.Name) ?? OwnedCandidate(client);
				if (process is not null && !process.HasExited)
				{
					closing.Add((client.Name, process));
					process.CloseMainWindow();
				}
			}
			catch (InvalidOperationException) when (process is { HasExited: true })
			{
				// The client exited between the ownership check and the close request.
			}
			catch (Exception exception)
			{
				failures.Add(exception);
				Log($"managed {client.Name} cleanup failed: {exception.Message}");
			}
		}

		// Give every client a chance to leave the shared world before waiting on any one of them.
		foreach (var (name, process) in closing)
		{
			try
			{
				if (!process.WaitForExit(10_000))
				{
					if (!allowTermination)
					{
						throw new TimeoutException($"The {name} did not exit normally before Continue.");
					}
					Log($"managed {name} PID {process.Id} did not close gracefully, terminating");
					process.Kill();
					if (!process.WaitForExit(15_000))
					{
						throw new InvalidOperationException($"The managed {name} PID {process.Id} did not exit.");
					}
				}
				Log($"closed managed {name} PID {process.Id}");
			}
			catch (Exception exception)
			{
				failures.Add(exception);
				Log($"managed {name} cleanup failed: {exception.Message}");
			}
		}

		if (failures.Count > 0)
		{
			throw new AggregateException("Managed clients did not all close.", failures);
		}
	}

	private void ApplySaveRoot()
	{
		if (string.IsNullOrWhiteSpace(_options.SaveRoot))
		{
			return;
		}

		var root = Path.GetFullPath(_options.SaveRoot);
		Environment.SetEnvironmentVariable("CUO_SAVE_ROOT", root);
		Environment.SetEnvironmentVariable("CUO_SAVE_TIMING", "1");
		Directory.CreateDirectory(root);
		Log("acceptance save root: " + root);
	}

	// An elevated launcher and a compatibility request are different: the environment can make
	// an asInvoker game request elevation again when Sandboxie starts it under a different token.
	internal static void RejectElevationCompatibilityLayer()
	{
		var layers = Environment.GetEnvironmentVariable("__COMPAT_LAYER");
		if (layers is not null && Regex.IsMatch(layers, @"\b(?:RunAsAdmin|RunAsHighest)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			throw new CommandFailure(2, "The launch environment requests elevation through __COMPAT_LAYER. Run acceptance without RunAsAdmin or RunAsHighest; no client was started.");
		}
	}

	internal static string ServiceState(string name)
	{
		try
		{
			using var process = Process.Start(new ProcessStartInfo("sc.exe", $"query {name}")
			{
				RedirectStandardOutput = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (process is null)
			{
				return string.Empty;
			}

			var output = process.StandardOutput.ReadToEndAsync();
			if (!process.WaitForExit(5000))
			{
				process.Kill();
				return string.Empty;
			}
			var match = Regex.Match(output.GetAwaiter().GetResult(), "STATE\\s*:\\s*\\d+\\s+([A-Z]+)", RegexOptions.IgnoreCase);
			return match.Success ? match.Groups[1].Value.ToUpperInvariant() : string.Empty;
		}
		catch (Exception)
		{
			return string.Empty;
		}
	}

	private void RestartBoxGame((string Name, string Url, bool Boxed, string Root, string? Box) client)
	{
		StartBoxGame(client);
		Log($"{client.Name} restarted once (its earlier process exited before answering)");
	}

	private List<Process> BoxGameProcesses(string box) => BoxProcesses(box, GameProcessName);

	private List<Process> BoxProcesses(string box, string name)
	{
		// Sandboxie's list can still contain a PID that Windows no longer reports.
		// Intersect with a named system snapshot instead of querying each PID's name.
		var ids = BoxProcessIds(box).ToHashSet();
		var result = new List<Process>();
		foreach (var process in Process.GetProcessesByName(name))
		{
			if (ids.Contains(process.Id))
			{
				result.Add(process);
			}
			else
			{
				process.Dispose();
			}
		}

		return result;
	}

	private List<int> BoxProcessIds(string box)
	{
		var ids = new List<int>();
		try
		{
			using var process = Process.Start(new ProcessStartInfo(_options.SandboxieExe, $"/box:{box} /listpids")
			{
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true
			});
			if (process is null)
			{
				return ids;
			}

			var (output, _) = ToolProcessOutput.Read(process, seconds: 10);
			foreach (var line in output.Split('\n'))
			{
				var trimmed = line.Trim();
				if (int.TryParse(trimmed, out var id) && id != 0)
				{
					ids.Add(id);
				}
			}
		}
		catch (Exception exception)
		{
			Log($"could not list pids in {box}: {exception.Message}");
		}

		return ids;
	}

	private static IEnumerable<Process> GameProcesses()
	{
		try
		{
			return Process.GetProcessesByName(GameProcessName);
		}
		catch (Exception)
		{
			return [];
		}
	}

	/// <summary>
	/// The pid of every game process the configured boxes hold. A boxed game reports the host install's
	/// image path — measured 2026-11-21: the member's <c>Path</c> was the host's own
	/// <c>CasualtiesUnknown.exe</c>, so an image-path match cannot tell the member from the host.
	/// </summary>
	private HashSet<int> BoxedGameProcessIds()
	{
		var pids = new HashSet<int>();
		// A desktop-only launch still enumerates boxes to disambiguate image paths.
		if (ServiceState("SbieSvc") != "RUNNING")
		{
			return pids;
		}
		// Every box on this machine, not only this group's: a boxed host reports the same real image path as the desktop
		// one, so a second group's host looked like this group's own and got adopted, then the run died with
		// -532462766 (measured 2026-11-26 23:00, two groups started side by side).
		foreach (var box in _clients.Where(candidate => candidate.Boxed).Select(candidate => candidate.Box!).Concat([_options.GuestBox, _options.AltBox]).Concat(EveryBoxOnThisMachine()))
		{
			if (string.IsNullOrWhiteSpace(box))
			{
				continue;
			}

			foreach (var process in BoxGameProcesses(box))
			{
				pids.Add(process.Id);
			}
		}

		return pids;
	}

	/// <summary>
	/// Every sandbox box this machine has, read from the directory the configured roots live under: the roots a group
	/// is told about are only its own, and the other group's box is exactly the one a host-candidate match must not see.
	/// </summary>
	private IEnumerable<string> EveryBoxOnThisMachine()
	{
		var names = new List<string>();
		foreach (var root in new[] { _options.GuestRoot, _options.AltRoot, _options.GuestBox, _options.AltBox, _options.HostBox })
		{
			if (string.IsNullOrWhiteSpace(root))
			{
				continue;
			}

			var parts = root.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
			var at = Array.FindIndex(parts, part => string.Equals(part, "Sandbox", StringComparison.OrdinalIgnoreCase));
			if (at < 0 || at + 1 >= parts.Length)
			{
				continue;
			}

			var parent = string.Join(Path.DirectorySeparatorChar, parts.Take(at + 1));
			if (!Directory.Exists(parent))
			{
				continue;
			}

			foreach (var directory in Directory.GetDirectories(parent))
			{
				names.Add(Path.GetFileName(directory));
			}
		}

		return names.Distinct(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>The game processes that can be the host: the host's image path, never a boxed member.</summary>
	private List<Process> HostCandidates(string hostExe)
	{
		// A parallel worker can launch a boxed game during the box scan. Only classify
		// processes that already existed when the scan began; both use the same image path.
		var candidates = GameProcesses().ToArray();
		if (candidates.Length == 0)
		{
			return [];
		}

		var boxed = BoxedGameProcessIds();
		return [.. candidates.Where(process => !boxed.Contains(process.Id) && SamePath(process, hostExe))];
	}

	private static bool SamePath(Process process, string path)
	{
		try
		{
			return string.Equals(Path.GetFullPath(process.MainModule?.FileName ?? string.Empty), path, StringComparison.OrdinalIgnoreCase);
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static bool WaitUntil(Func<bool> condition, TimeSpan budget)
	{
		var deadline = DateTime.UtcNow + budget;
		while (DateTime.UtcNow < deadline)
		{
			if (condition())
			{
				return true;
			}

			Thread.Sleep(250);
		}

		return condition();
	}

	private void Log(string line)
	{
		var text = $"{DateTimeOffset.Now:HH:mm:ss} {line}";
		Console.WriteLine(text);
		_logFile?.WriteLine(text);
		_logFile?.Flush();
	}

	private static StreamWriter? OpenLog(string outDir)
	{
		try
		{
			Directory.CreateDirectory(outDir);
			return new StreamWriter(Path.Combine(outDir, "launch.log"), append: false);
		}
		catch (Exception)
		{
			return null;
		}
	}
}
