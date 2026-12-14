using System.IO;
using BepInEx.Configuration;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>A separate client profile starts with the install's preferences and keeps its own writes across restarts.</summary>
public static class ClientConfiguration
{
	public static ConfigFile Open(ConfigFile installed, string? root)
	{
		if (string.IsNullOrWhiteSpace(root))
		{
			return installed;
		}

		var directory = Directory.CreateDirectory(Path.GetFullPath(root));
		var source = installed.ConfigFilePath;
		var target = Path.Combine(directory.FullName, Path.GetFileName(source));
		if (!File.Exists(target) && File.Exists(source))
		{
			File.Copy(source, target);
		}
		return new ConfigFile(target, saveOnInit: false);
	}
}
