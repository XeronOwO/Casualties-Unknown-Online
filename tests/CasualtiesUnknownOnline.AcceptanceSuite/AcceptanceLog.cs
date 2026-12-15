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

	public static string? Find(string path, long mark, params string[] needles) => Scan(path, mark, needles).Last;

	public static int Count(string path, long mark, string needle) => Scan(path, mark, [needle]).Count;

	private static (string? Last, int Count) Scan(string path, long mark, string[] needles)
	{
		try
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			if (mark >= stream.Length)
			{
				return default;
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
			var count = 0;
			foreach (var line in complete.EnumerateLines())
			{
				foreach (var needle in needles)
				{
					if (line.Contains(needle.AsSpan(), StringComparison.Ordinal))
					{
						found = line.ToString();
						count++;
						break;
					}
				}
			}

			return (found, count);
		}
		catch (IOException)
		{
			return default; // A file being created or rotated can be read on its next notification.
		}
	}

	public static Task<string?> WaitAsync(string path, long mark, string needle, TimeSpan budget, CancellationToken cancellationToken) =>
		WaitAsync(path, mark, [needle], budget, cancellationToken);

	public static async Task<string?> WaitAsync(string path, long mark, string[] needles, TimeSpan budget, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		var directory = Path.GetDirectoryName(path);
		if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
		{
			return null;
		}

		// The game keeps its writer open. On Windows, file change notifications can be
		// deferred even when a flushed line is already readable from a new file handle.
		using var timeout = new CancellationTokenSource(budget);
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
		using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(150));
		try
		{
			do
			{
				if (Find(path, mark, needles) is { } line)
				{
					return line;
				}
			}
			while (await timer.WaitForNextTickAsync(deadline.Token).ConfigureAwait(false));
		}
		catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
		{
		}

		return Find(path, mark, needles);
	}
}
