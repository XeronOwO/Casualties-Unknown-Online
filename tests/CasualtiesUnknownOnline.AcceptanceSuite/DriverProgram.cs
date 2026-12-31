using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CasualtiesUnknownOnline.AcceptanceSuite;

/// <summary>Reuse compiled code in each game process. The delegate queries the scene on every call.</summary>
internal sealed class DriverProgram(string template)
{
	private const string Missing = """{"cuoDriverNotInstalled":true}""";
	private static readonly string MissingLiteral = JsonSerializer.Serialize(Missing);
	internal static DriverProgram Current { get; } = new(File.ReadAllText(
		Path.Combine(RepositoryPaths.Root, "tools", "acceptance", "driver", "InProcessDriver.cs")));

	// A new suite may attach to a game that is still running an older driver.
	internal string Slot { get; } = "CUO.acceptance.driver." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(template)));

	internal string Invocation(string action, string argument, string text, bool install)
	{
		var arguments = string.Join(",", JsonSerializer.Serialize(action), JsonSerializer.Serialize(argument), JsonSerializer.Serialize(text));
		var lookup = install
			? $"var run = {template}; System.AppDomain.CurrentDomain.SetData(\"{Slot}\", run);"
			: $"var run = System.AppDomain.CurrentDomain.GetData(\"{Slot}\") as System.Func<string,string,string,string>;"
				+ $" if (run == null) return {MissingLiteral};";
		return $"(new System.Func<string>(() => {{ {lookup} return run({arguments}); }}))()";
	}

	internal async Task<JsonElement?> InvokeAsync(string action, string argument, string text, Func<string, Task<JsonElement?>> evaluate)
	{
		var answer = await evaluate(Invocation(action, argument, text, install: false)).ConfigureAwait(false);
		// Only the explicit lookup miss proves that no action ran. An error, empty response
		// or ordinary driver rejection must never trigger a second call here.
		if (answer is { ValueKind: JsonValueKind.Object } value
			&& value.TryGetProperty("cuoDriverNotInstalled", out _) && value.GetRawText() == Missing)
		{
			return await evaluate(Invocation(action, argument, text, install: true)).ConfigureAwait(false);
		}

		return answer;
	}
}
