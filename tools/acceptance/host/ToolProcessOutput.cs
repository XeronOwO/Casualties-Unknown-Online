using System.Diagnostics;
#if !WINDOWS
using System;
using System.Threading.Tasks;
#endif

namespace CasualtiesUnknownOnline.AcceptanceHost;

internal static class ToolProcessOutput
{
	// A tool can fill stderr before closing stdout. Drain both immediately and
	// include EOF in the budget in case a child inherited one of the handles.
	internal static (string Output, string Error) Read(Process process, int seconds = 60)
	{
		var output = process.StandardOutput.ReadToEndAsync();
		var error = process.StandardError.ReadToEndAsync();
		try
		{
			Task.WhenAll(output, error, process.WaitForExitAsync())
				.WaitAsync(TimeSpan.FromSeconds(seconds)).GetAwaiter().GetResult();
		}
		catch (TimeoutException exception)
		{
			if (!process.HasExited)
			{
				process.Kill();
				process.WaitForExit(5000);
			}

			throw new TimeoutException($"{process.StartInfo.FileName} did not finish or close its output within {seconds} s", exception);
		}

		return (output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
	}
}
