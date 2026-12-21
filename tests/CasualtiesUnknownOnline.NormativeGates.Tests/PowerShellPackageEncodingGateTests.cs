using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

public sealed class PowerShellPackageEncodingGateTests
{
	[Fact]
	public void WindowsPowerShellPackageBuilderKeepsLocalizedTextInExplicitUtf8Data()
	{
		var script = File.ReadAllText(RepositoryPaths.File("tools/player-package.ps1"));
		var labels = RepositoryPaths.File("tools/player-package.zh-CN.json");

		Assert.All(script, character => Assert.True(character <= 0x7f, "Windows PowerShell 5.1 reads BOM-free scripts through the active code page; localized text belongs in an explicitly decoded data file."));
		Assert.Contains("player-package.zh-CN.json", script, StringComparison.Ordinal);
		Assert.Contains("-Raw -Encoding UTF8", script, StringComparison.Ordinal);
		Assert.True(File.Exists(labels), "The package builder's localized data file must exist.");
	}
}
