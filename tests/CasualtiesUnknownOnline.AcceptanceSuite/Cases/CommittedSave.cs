namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>The live archive and backup named by one specific save in a shared scratch library.</summary>
internal sealed record CommittedSave(string World, string Live, string Backup)
{
	internal static CommittedSave Read(CaseContext context, string line)
	{
		var root = context.SaveRoot ?? throw new AssertionException("recovery requires isolated saves");
		var cut = Parse(root, line, context.ResolveHostSavePath);
		foreach (var path in new[] { Path.GetDirectoryName(cut.Live)!, cut.Live, Path.GetDirectoryName(cut.Backup)!, cut.Backup })
		{
			if (!Path.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
			{
				throw new AssertionException("missing or linked path in the committed save: " + path);
			}
		}
		return cut;
	}

	internal static CommittedSave Parse(string root, string line, Func<string, string> resolve)
	{
		const string worldTag = " committed for world ";
		const string backupTag = " file(s), backup ";
		var start = line.IndexOf(worldTag, StringComparison.Ordinal);
		var end = start < 0 ? -1 : line.IndexOf(':', start + worldTag.Length);
		var marker = end < 0 ? -1 : line.IndexOf(backupTag, end, StringComparison.Ordinal);
		var stop = line.LastIndexOf(".cuoz;", StringComparison.Ordinal);
		if (marker < 0 || stop <= marker + backupTag.Length)
		{
			throw new AssertionException("the committed cut does not identify a backup");
		}

		var world = line[(start + worldTag.Length)..end];
		var backup = Path.GetFullPath(resolve(line[(marker + backupTag.Length)..(stop + ".cuoz".Length)]));
		var relative = Path.GetRelativePath(root, backup).Split(Path.DirectorySeparatorChar);
		if (relative.Length != 3 || relative[0] != world || world is "." or ".." || relative[1] != "backups"
			|| !relative[2].EndsWith(".cuoz", StringComparison.Ordinal))
		{
			throw new AssertionException("the backup is outside the committed world's scratch folder");
		}

		return new CommittedSave(world, Path.Combine(Path.GetFullPath(root), world, "live.cuoz"), backup);
	}

	internal void RequireSameWorld(CommittedSave next)
	{
		if (next.Live != Live)
		{
			throw new AssertionException("the next cut belongs to a different world");
		}
	}
}
