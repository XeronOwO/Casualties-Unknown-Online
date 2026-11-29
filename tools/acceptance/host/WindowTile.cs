using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace CasualtiesUnknownOnline.AcceptanceHost;

/// <summary>Splits the primary monitor's physical work area into four borderless Unity windows.</summary>
internal readonly record struct WindowTile(int Left, int Top, int Width, int Height)
{
	internal static WindowTile[] ReadPrimary()
	{
		// GetMonitorInfo on a per-monitor DPI-aware thread returns physical pixels, as expected by Unity.
		var previous = SetThreadDpiAwarenessContext(-4);
		if (previous == 0)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error());
		}

		try
		{
			var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
			if (!GetMonitorInfo(MonitorFromPoint(default, 1), ref info))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}

			var (left, top, right, bottom) = info.Work;
			var middleX = left + (right - left) / 2;
			var middleY = top + (bottom - top) / 2;
			return [
				new(left, top, middleX - left, middleY - top),
				new(middleX, top, right - middleX, middleY - top),
				new(left, middleY, middleX - left, bottom - middleY),
				new(middleX, middleY, right - middleX, bottom - middleY),
			];
		}
		finally
		{
			SetThreadDpiAwarenessContext(previous);
		}
	}

	internal string UnityArguments => string.Create(CultureInfo.InvariantCulture,
		$"-popupwindow -screen-width {Width} -screen-height {Height} -cuo-window-x {Left} -cuo-window-y {Top}");

	[StructLayout(LayoutKind.Sequential)]
	private readonly record struct Point(int X, int Y);

	[StructLayout(LayoutKind.Sequential)]
	private readonly record struct Rectangle(int Left, int Top, int Right, int Bottom);

	[StructLayout(LayoutKind.Sequential)]
	private struct MonitorInfo
	{
		public int Size;
		public Rectangle Monitor;
		public Rectangle Work;
		public int Flags;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetThreadDpiAwarenessContext(nint context);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromPoint(Point point, int flags);

	[DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}
