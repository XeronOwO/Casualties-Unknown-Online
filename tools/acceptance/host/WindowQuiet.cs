using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Installs the pre-Unity hook for explicitly marked acceptance launches.</summary>
internal sealed class WindowQuiet : IDisposable
{
	[UnmanagedFunctionPointer(CallingConvention.StdCall, SetLastError = true)]
	private delegate int QuietInstallDelegate();

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void QuietRemoveDelegate();

	private const string Accepted = "CUO.AcceptanceWindow";
	private const string ShownAtBottom = "CUO.AcceptanceWindow.ShownAtBottom";
	private const string Starting = "CUO.AcceptanceWindow.Starting";
	private const string LibraryName = "acceptance-window.dll";

	private readonly QuietRemoveDelegate _remove;
	private readonly nint _library;

	private WindowQuiet(nint library, QuietRemoveDelegate remove)
	{
		_library = library;
		_remove = remove;
	}

	internal static WindowQuiet Install()
	{
		try
		{
			var path = FindLibrary() ?? throw new DllNotFoundException("Build tools/build-native.ps1 first.");
			// Windows can keep global hook modules registered after a run. Reuse their paths
			// across reports, and keep the loaded file outside the build tree.
			var payload = File.ReadAllBytes(path);
			var hash = Convert.ToHexString(SHA256.HashData(payload));
			var cache = Environment.GetEnvironmentVariable("CUO_ACCEPTANCE_HOOK_CACHE")
				?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
					"CasualtiesUnknownOnline", "Acceptance", "window-hook");
			Directory.CreateDirectory(cache);
			var staged = Path.Combine(Path.GetFullPath(cache), $"acceptance-window-{hash[..16]}.dll");
			if (!File.Exists(staged))
			{
				var pending = staged + "." + Guid.NewGuid().ToString("N") + ".partial";
				try
				{
					File.WriteAllBytes(pending, payload);
					File.Move(pending, staged);
				}
				catch (IOException) when (File.Exists(staged))
				{
					// Another launcher staged the same build.
				}
				finally
				{
					File.Delete(pending);
				}
			}

			if (!string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(staged))), hash, StringComparison.Ordinal))
			{
				throw new InvalidOperationException("The cached startup hook differs from the built DLL: " + staged);
			}
			var library = NativeLibrary.Load(staged);
			try
			{
				var install = Marshal.GetDelegateForFunctionPointer<QuietInstallDelegate>(NativeLibrary.GetExport(library, "QuietInstall"));
				var remove = Marshal.GetDelegateForFunctionPointer<QuietRemoveDelegate>(NativeLibrary.GetExport(library, "QuietRemove"));
				if (install() == 0)
				{
					throw new InvalidOperationException($"The startup hooks could not be installed (Win32 {Marshal.GetLastWin32Error()}).");
				}

				return new WindowQuiet(library, remove);
			}
			catch
			{
				NativeLibrary.Free(library);
				throw;
			}
		}
		catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
		{
			throw new CommandFailure(2, $"[window-quiet] {error.Message}");
		}
	}

	internal static bool IsAcceptanceClient(Process process)
	{
		process.Refresh();
		return GetProp(process.MainWindowHandle, Accepted) != 0;
	}

	internal static void Release(Process process, WindowTile? tile, bool requireBottom = false)
	{
		process.Refresh();
		var window = process.MainWindowHandle;
		if ((requireBottom || tile is not null) && (window == 0 || GetProp(window, ShownAtBottom) == 0))
		{
			throw new InvalidOperationException($"Acceptance PID {process.Id} has no verified first bottom placement.");
		}

		if (tile is { } expected)
		{
			if (DwmGetWindowAttribute(window, 9, out var frame, Marshal.SizeOf<Rectangle>()) != 0
				|| new WindowTile(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top) != expected)
			{
				throw new InvalidOperationException($"Acceptance PID {process.Id} has window bounds {frame}; expected {expected}.");
			}
		}

		if (window != 0 && GetProp(window, Accepted) != 0)
		{
			RemoveProp(window, Starting);
			if (GetProp(window, Starting) != 0)
			{
				throw new InvalidOperationException($"Could not release the startup window of acceptance PID {process.Id}.");
			}
		}
	}

	private static string? FindLibrary()
	{
		var beside = Path.Combine(AppContext.BaseDirectory, LibraryName);
		if (File.Exists(beside))
		{
			return beside;
		}

		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			var candidate = Path.Combine(directory.FullName, "artifacts", "native", LibraryName);
			if (File.Exists(candidate))
			{
				return candidate;
			}
		}

		return null;
	}

	public void Dispose()
	{
		_remove();
		NativeLibrary.Free(_library);
	}

	[DllImport("user32.dll", EntryPoint = "GetPropW", CharSet = CharSet.Unicode)]
	private static extern nint GetProp(nint window, string name);

	[DllImport("user32.dll", EntryPoint = "RemovePropW", CharSet = CharSet.Unicode)]
	private static extern nint RemoveProp(nint window, string name);

	[StructLayout(LayoutKind.Sequential)]
	private readonly record struct Rectangle(int Left, int Top, int Right, int Bottom);

	[DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rectangle bounds, int size);
}
