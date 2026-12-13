using System;
using System.Diagnostics;
using System.IO;

namespace CasualtiesUnknownOnline.Tests.ContractTool;

/// <summary>
/// Runs the built tool as a real process. The update-day runbook calls the
/// executable, so the tests that pin the CLI contract go through the same door:
/// arguments in, exit code and streams out — no library shortcut.
/// </summary>
internal static class ContractToolProcess
{
	private static readonly string ToolPath = Path.Combine(AppContext.BaseDirectory, "contracttool", "CasualtiesUnknownOnline.ContractTool.dll");

	/// <summary>A hung tool must fail the test suite loudly instead of hanging it.</summary>
	private const int TimeoutMs = 120_000;

	internal static (int ExitCode, string StandardOutput, string StandardError) Run(params string[] arguments)
	{
		var startInfo = new ProcessStartInfo("dotnet")
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
		};
		startInfo.ArgumentList.Add(ToolPath);
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"could not start {ToolPath}");
		// Both streams are drained concurrently: reading one to EOF first deadlocks when
		// the other fills its pipe buffer.
		var standardOutput = process.StandardOutput.ReadToEndAsync();
		var standardError = process.StandardError.ReadToEndAsync();
		if (!process.WaitForExit(TimeoutMs))
		{
			process.Kill();
			throw new InvalidOperationException($"{ToolPath} did not exit within {TimeoutMs} ms");
		}

		return (process.ExitCode, standardOutput.Result, standardError.Result);
	}
}
