using AppContext = System.AppContext;
using DirectoryInfo = System.IO.DirectoryInfo;
using File = System.IO.File;
using InvalidOperationException = System.InvalidOperationException;
using Path = System.IO.Path;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>The repository root: the nearest ancestor of the binary that names the solution.</summary>
internal static class RepositoryPaths
{
	public static string Root { get; } = Find();

	private static string Find()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null)
		{
			if (File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
			{
				return directory.FullName;
			}

			directory = directory.Parent;
		}

		throw new InvalidOperationException("the acceptance suite could not find the repository root above " + AppContext.BaseDirectory);
	}
}
