using System;
using System.Linq;

namespace CasualtiesUnknownOnline.ModTool;

internal static class Program
{
	private static int Main(string[] args)
	{
		try
		{
			switch (args)
			{
				case ["new", var directory, var id]:
					Starter.Create(directory, id);
					return 0;
				case ["api", var path]:
					Starter.WriteReference(path);
					return 0;
				case ["check", var dll, .. var dependencies]:
					return OfflineHost.Check([dll, .. dependencies]) ? 0 : 1;
				case ["custody", var dll, var mod, .. var dependencies]:
					return OfflineHost.Check([dll, .. dependencies], mod) ? 0 : 1;
				case ["pack", var dll, var output, .. var options]:
					var folder = options is [.., "--plugins", var plugins] ? plugins : null;
					var others = folder == null ? options : options[..^2];
					if (others.Any(o => o.StartsWith("--", StringComparison.Ordinal)))
					{
						throw new ArgumentException("Specify --plugins and the existing plugin directory last.");
					}
					var file = PluginFile.Read(dll);
					if (!OfflineHost.Check([dll, .. others]))
					{
						return 1;
					}
					file.Pack(output, folder);
					return 0;
				default:
					Console.Error.WriteLine("""
						ModTool new DIR org.example.custody
						ModTool api FILE.md
						ModTool check MOD.dll [DEPENDENCY.dll ...]
						ModTool custody MOD.dll MOD_ID [DEPENDENCY.dll ...]
						ModTool pack MOD.dll FILE.zip [DEPENDENCY.dll ...] [--plugins DIR]
						Check, custody and pack run the supplied mod code. Use trusted assemblies only.
						""");
					return 2;
			}
		}
		catch (Exception error)
		{
			Console.Error.WriteLine($"ModTool: {error.Message} {error.InnerException?.GetBaseException().Message}");
			return 1;
		}
	}
}
