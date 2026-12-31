using System;
using System.Runtime.InteropServices;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Diagnostics;

namespace CasualtiesUnknownOnline;

/// <summary>
/// A stalled Unity main thread cannot paint or handle clicks. Keep a temporary
/// notification-area icon on a separate message queue. No visible window,
/// focus change or cross-thread call into the game. A slow shell cannot stall the writer.
/// </summary>
internal static class ProfileStopNotification
{
	private const int Callback = 0x8001;
	private const int LeftButtonUp = 0x202;
	private const int BalloonClick = 0x405;
	private const uint MessageIconTip = 1 | 2 | 4;
	private const uint RealTimeInfo = 0x40 | 0x10;
	private const uint SilentInfo = 1 | 0x10 | 0x80;
	private const int Add = 0;
	private const int Delete = 2;

	internal static void Show(PlayProfiler recorder, ProfileSegment segment, string title, string body, string stop, Action failed)
	{
		try
		{
			new Thread(Run) { IsBackground = true, Name = "CUO recording notice" }.Start();
		}
		catch (Exception)
		{
			failed();
		}

		void Run()
		{
			try
			{
				if (!Display(recorder, segment, title, body, stop))
				{
					failed();
				}
			}
			catch (Exception)
			{
				failed();
			}
		}
	}

	private static bool Display(PlayProfiler recorder, ProfileSegment segment, string title, string body, string stop)
	{
		bool Active() => segment.Stalled && !segment.StopRequested && recorder.Active == segment;
		if (!Active())
		{
			return true;
		}

		// HWND_MESSAGE is a message-only endpoint. It has no desktop surface or z-order.
		var window = CreateWindowExW(0, "STATIC", "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
		if (window == IntPtr.Zero)
		{
			return false;
		}
		var data = new IconData { Size = Marshal.SizeOf<IconData>(), Window = window, Id = 1 };
		var added = false;
		try
		{
			GetWindowThreadProcessId(GetForegroundWindow(), out var foreground);
			data.Flags = MessageIconTip | (foreground == GetCurrentProcessId() ? RealTimeInfo : 0);
			data.Message = Callback;
			data.Icon = LoadIconW(IntPtr.Zero, new IntPtr(32516));
			data.Tip = "CUO · " + stop;
			data.Title = title;
			data.Body = body;
			data.Style = SilentInfo;
			if (!Active())
			{
				return true;
			}
			added = Shell_NotifyIconW(Add, ref data);
			if (!added)
			{
				return false;
			}
			while (Active())
			{
				// The default notification protocol posts the mouse action in lParam.
				while (PeekMessageW(out var message, window, 0, 0, 1))
				{
					if (message.Id == Callback && message.WParam == new IntPtr(data.Id)
						&& message.LParam.ToInt64() is LeftButtonUp or BalloonClick)
					{
						if (Active())
						{
							recorder.Stop(segment);
						}
						return true;
					}
					DispatchMessageW(ref message);
				}
				MsgWaitForMultipleObjectsEx(0, IntPtr.Zero, 100, 0x04FF, 4);
			}
			return true;
		}
		finally
		{
			if (added)
			{
				Shell_NotifyIconW(Delete, ref data);
			}
			DestroyWindow(window);
		}
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct IconData
	{
		internal int Size;
		internal IntPtr Window;
		internal int Id;
		internal uint Flags;
		internal int Message;
		internal IntPtr Icon;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Tip;
		internal uint State, Mask;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] internal string Body;
		internal uint Timeout;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] internal string Title;
		internal uint Style;
		internal Guid Guid;
		internal IntPtr BalloonIcon;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Message
	{
		internal IntPtr Window;
		internal int Id;
		internal IntPtr WParam, LParam;
		internal uint Time;
		internal int X, Y;
		internal uint Private;
	}

	[DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
	[DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
	[DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
	[DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern IntPtr CreateWindowExW(uint extended, string type, string title, uint style, int x, int y,
		int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

	[DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
	[DllImport("user32.dll")] private static extern IntPtr LoadIconW(IntPtr instance, IntPtr resource);
	[DllImport("user32.dll")] private static extern bool PeekMessageW(out Message message, IntPtr window, uint first, uint last, uint remove);
	[DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref Message message);
	[DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr handles, uint timeout, uint mask, uint flags);
	[DllImport("shell32.dll", ExactSpelling = true)] private static extern bool Shell_NotifyIconW(int operation, ref IconData data);
}
