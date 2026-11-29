using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Installs the pre-Unity hook for explicitly marked acceptance launches.</summary>
internal sealed class WindowQuiet : IDisposable
{
	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int QuietInstallDelegate();

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void QuietRemoveDelegate();

	private const string Accepted = "CUO.AcceptanceWindow";
	private const string ShownAtBottom = "CUO.AcceptanceWindow.ShownAtBottom";
	private const string LibraryName = "acceptance-window.dll";
	private static readonly uint ReleaseMessage = RegisterWindowMessage("CUO.AcceptanceWindow.Release");

	private readonly QuietRemoveDelegate _remove;
	private readonly nint _library;

	private WindowQuiet(nint library, QuietRemoveDelegate remove)
	{
		_library = library;
		_remove = remove;
	}

	internal static WindowQuiet Install(string output)
	{
		try
		{
			var path = FindLibrary() ?? throw new DllNotFoundException("Build tools/build-native.ps1 first.");
			// A global hook may stay loaded in another process until its message loop next wakes.
			// Stage it outside the build tree so that process cannot lock the next build's output.
			var payload = File.ReadAllBytes(path);
			var hash = Convert.ToHexString(SHA256.HashData(payload));
			Directory.CreateDirectory(output);
			var staged = Path.Combine(Path.GetFullPath(output), $"acceptance-window-{hash[..16]}.dll");
			if (!File.Exists(staged))
			{
				File.WriteAllBytes(staged, payload);
			}
			var library = NativeLibrary.Load(staged);
			try
			{
				var install = Marshal.GetDelegateForFunctionPointer<QuietInstallDelegate>(NativeLibrary.GetExport(library, "QuietInstall"));
				var remove = Marshal.GetDelegateForFunctionPointer<QuietRemoveDelegate>(NativeLibrary.GetExport(library, "QuietRemove"));
				if (install() == 0)
				{
					throw new InvalidOperationException("The startup hooks could not be installed.");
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

	internal static void Release(Process process, WindowTile? tile)
	{
		process.Refresh();
		var window = process.MainWindowHandle;
		if (tile is { } expected)
		{
			if (window == 0 || GetProp(window, ShownAtBottom) == 0)
			{
				throw new InvalidOperationException($"Acceptance PID {process.Id} has no verified first bottom placement.");
			}

			if (DwmGetWindowAttribute(window, 9, out var frame, Marshal.SizeOf<Rectangle>()) != 0
				|| new WindowTile(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top) != expected)
			{
				throw new InvalidOperationException($"Acceptance PID {process.Id} has window bounds {frame}; expected {expected}.");
			}
		}

		if (window != 0 && GetProp(window, Accepted) != 0)
		{
			PostMessage(window, ReleaseMessage, 0, 0);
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

	[DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
	private static extern uint RegisterWindowMessage(string name);

	[DllImport("user32.dll", EntryPoint = "GetPropW", CharSet = CharSet.Unicode)]
	private static extern nint GetProp(nint window, string name);

	[DllImport("user32.dll", EntryPoint = "PostMessageW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);

	[StructLayout(LayoutKind.Sequential)]
	private readonly record struct Rectangle(int Left, int Top, int Right, int Bottom);

	[DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rectangle bounds, int size);
}
