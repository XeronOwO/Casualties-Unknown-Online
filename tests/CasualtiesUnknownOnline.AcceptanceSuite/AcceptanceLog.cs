using System.Text;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>Reads complete UTF-8 log lines written after a case's action boundary.</summary>
internal static class AcceptanceLog
{
	public static long Mark(string path)
	{
		try
		{
			return new FileInfo(path).Length;
		}
		catch (IOException)
		{
			return 0;
		}
	}

	public static string? Find(string path, long mark, params string[] needles)
	{
		try
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			if (mark >= stream.Length)
			{
				return null;
			}

			var startsInsideLine = false;
			if (mark > 0)
			{
				stream.Seek(mark - 1, SeekOrigin.Begin);
				startsInsideLine = stream.ReadByte() != '\n';
			}

			using var reader = new StreamReader(stream, Encoding.UTF8);
			var text = reader.ReadToEnd();
			var start = startsInsideLine ? text.IndexOf('\n') + 1 : 0;
			var complete = text.AsSpan(start, text.LastIndexOf('\n') + 1 - start);
			string? found = null;
			foreach (var line in complete.EnumerateLines())
			{
				foreach (var needle in needles)
				{
					if (line.Contains(needle.AsSpan(), StringComparison.Ordinal))
					{
						found = line.ToString();
						break;
					}
				}
			}

			return found;
		}
		catch (IOException)
		{
			return null; // A file being created or rotated can be read on its next notification.
		}
	}

	public static async Task<string?> WaitAsync(string path, long mark, string needle, TimeSpan budget, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		var directory = Path.GetDirectoryName(path);
		if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
		{
			return null;
		}

		var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		var readGate = new object();
		void Inspect()
		{
			lock (readGate)
			{
				if (completion.Task.IsCompleted)
				{
					return;
				}

				try
				{
					if (Find(path, mark, needle) is { } line)
					{
						completion.TrySetResult(line);
					}
				}
				catch (UnauthorizedAccessException error)
				{
					completion.TrySetException(error);
				}
			}
		}

		using var watcher = new FileSystemWatcher(directory, Path.GetFileName(path))
		{
			NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
		};
		watcher.Changed += (_, _) => Inspect();
		watcher.Created += (_, _) => Inspect();
		watcher.Renamed += (_, _) => Inspect();
		watcher.Error += (_, _) => Inspect();
		watcher.EnableRaisingEvents = true;
		Inspect(); // Include writes between the caller's mark and attaching the watcher.

		try
		{
			return await completion.Task.WaitAsync(budget, cancellationToken).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			// One last read covers a final write whose notification did not reach the watcher.
			return Find(path, mark, needle);
		}
	}
}
