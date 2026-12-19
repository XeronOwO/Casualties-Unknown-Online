<#
.SYNOPSIS
Capture one top-level window without activating it or capturing the desktop.

.DESCRIPTION
Select a process by ID or name, optionally disambiguate by its exact main-window title,
and write a PNG to an explicit output path. The script enables per-monitor-v2 DPI awareness
for the current thread before reading the HWND bounds, then uses Win32 PrintWindow with
PW_RENDERFULLCONTENT. It does not change focus. A successful API return does not prove that
the application rendered every pixel; inspect the resulting image before using it as evidence.

.EXAMPLE
.\tools\capture-window.ps1 -ProcessName CasualtiesUnknown -OutputPath .\artifacts\game.png

.EXAMPLE
.\tools\capture-window.ps1 -ProcessId 1234 -WindowTitle 'Example Game' -OutputPath $env:TEMP\game.png
#>
[CmdletBinding(DefaultParameterSetName = 'ByName')]
param(
	[Parameter(Mandatory, ParameterSetName = 'ById')]
	[ValidateRange(1, [int]::MaxValue)]
	[int]$ProcessId,

	[Parameter(Mandatory, ParameterSetName = 'ByName')]
	[ValidateNotNullOrEmpty()]
	[string]$ProcessName,

	[ValidateNotNullOrEmpty()]
	[string]$WindowTitle,

	[Parameter(Mandatory)]
	[ValidateNotNullOrEmpty()]
	[string]$OutputPath
)

if (-not ('Cuo.Tools.WindowCaptureNative' -as [type])) {
	Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

namespace Cuo.Tools
{
	public static class WindowCaptureNative
	{
		[StructLayout(LayoutKind.Sequential)]
		public struct Rect
		{
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		[DllImport("user32.dll", SetLastError = true)]
		public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint flags);

		[DllImport("user32.dll")]
		public static extern uint GetDpiForWindow(IntPtr hWnd);

		[DllImport("dwmapi.dll", SetLastError = true)]
		public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out Rect value, int size);
	}
}
"@
}

Add-Type -AssemblyName System.Drawing

if ($PSCmdlet.ParameterSetName -eq 'ById') {
	$processes = @(Get-Process -Id $ProcessId -ErrorAction Stop)
}
else {
	$processes = @(Get-Process -Name $ProcessName -ErrorAction Stop)
}

$candidates = @($processes | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero })
if ($PSBoundParameters.ContainsKey('WindowTitle')) {
	$candidates = @($candidates | Where-Object { $_.MainWindowTitle -eq $WindowTitle })
}

if ($candidates.Count -ne 1) {
	$choices = @($candidates | ForEach-Object { "PID $($_.Id): '$($_.MainWindowTitle)'" }) -join '; '
	if (-not $choices) { $choices = 'no process with a main window matched' }
	throw "Expected exactly one matching window; found $($candidates.Count): $choices. Use -ProcessId or an exact -WindowTitle to disambiguate."
}

$gameProcess = $candidates[0]
$windowHandle = [IntPtr]$gameProcess.MainWindowHandle
$fullOutputPath = [System.IO.Path]::GetFullPath($OutputPath)
$outputDirectory = [System.IO.Path]::GetDirectoryName($fullOutputPath)
if ([System.IO.Path]::GetExtension($fullOutputPath) -ine '.png') {
	throw 'OutputPath must have a .png extension.'
}
if (-not [System.IO.Directory]::Exists($outputDirectory)) {
	throw "Output directory does not exist: $outputDirectory"
}
if ([System.IO.File]::Exists($fullOutputPath)) {
	throw "Output file already exists; choose a new path: $fullOutputPath"
}

$previousDpiContext = [Cuo.Tools.WindowCaptureNative]::SetThreadDpiAwarenessContext([IntPtr](-4))
if ($previousDpiContext -eq [IntPtr]::Zero) {
	throw "Could not enable per-monitor-v2 DPI awareness for this thread: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
}

$bitmap = $null
$graphics = $null
try {
	$windowRect = New-Object Cuo.Tools.WindowCaptureNative+Rect
	if (-not [Cuo.Tools.WindowCaptureNative]::GetWindowRect($windowHandle, [ref]$windowRect)) {
		throw "GetWindowRect failed: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
	}

	$width = $windowRect.Right - $windowRect.Left
	$height = $windowRect.Bottom - $windowRect.Top
	if ($width -le 0 -or $height -le 0) {
		throw "The selected window has invalid bounds: ${width}x${height}"
	}

	$bitmap = New-Object System.Drawing.Bitmap($width, $height)
	$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
	$hdc = $graphics.GetHdc()
	try {
		$captured = [Cuo.Tools.WindowCaptureNative]::PrintWindow($windowHandle, $hdc, 2)
	}
	finally {
		$graphics.ReleaseHdc($hdc)
	}
	if (-not $captured) {
		throw "PrintWindow failed: $([Runtime.InteropServices.Marshal]::GetLastWin32Error())"
	}

	$bitmap.Save($fullOutputPath, [System.Drawing.Imaging.ImageFormat]::Png)

	$frameRect = New-Object Cuo.Tools.WindowCaptureNative+Rect
	$frameStatus = [Cuo.Tools.WindowCaptureNative]::DwmGetWindowAttribute(
		$windowHandle,
		9,
		[ref]$frameRect,
		[Runtime.InteropServices.Marshal]::SizeOf([type][Cuo.Tools.WindowCaptureNative+Rect]))
	$dwmBounds = if ($frameStatus -eq 0) {
		"$($frameRect.Right - $frameRect.Left)x$($frameRect.Bottom - $frameRect.Top)"
	}
	else {
		$null
	}

	[pscustomobject]@{
		ProcessId = $gameProcess.Id
		ProcessName = $gameProcess.ProcessName
		WindowTitle = $gameProcess.MainWindowTitle
		WindowHandle = ('0x{0:X}' -f $windowHandle.ToInt64())
		Dpi = [Cuo.Tools.WindowCaptureNative]::GetDpiForWindow($windowHandle)
		Width = $width
		Height = $height
		DwmBounds = $dwmBounds
		OutputPath = $fullOutputPath
	}
}
finally {
	if ($graphics) { $graphics.Dispose() }
	if ($bitmap) { $bitmap.Dispose() }
	[Cuo.Tools.WindowCaptureNative]::SetThreadDpiAwarenessContext($previousDpiContext) | Out-Null
}
