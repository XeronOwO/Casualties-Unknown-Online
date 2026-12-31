using System.Reflection;
using InvalidOperationException = System.InvalidOperationException;
using Path = System.IO.Path;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>Keep the local tooling and its tests in the invoking build configuration.</summary>
internal static class AcceptanceBuild
{
	private const string SuiteName = "CasualtiesUnknownOnline.AcceptanceSuite";

	internal static string Configuration { get; } =
		typeof(AcceptanceBuild).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration
		?? throw new InvalidOperationException("The acceptance tool is missing its build configuration.");

	internal static string Suite(string root) =>
		Path.Combine(root, "tests", SuiteName, "bin", Configuration, "net10.0", SuiteName + ".dll");

	internal static string Host(string root) =>
		Path.Combine(root, "tools", "acceptance", "host", "bin", Configuration, "net10.0-windows", "CasualtiesUnknownOnline.AcceptanceHost.dll");

	internal static string[] SuiteBuildArguments(string root) =>
		["build", Path.Combine(root, "tests", SuiteName), "--configuration", Configuration, "--nologo", "-nodeReuse:false", "-p:UseSharedCompilation=false"];
}
