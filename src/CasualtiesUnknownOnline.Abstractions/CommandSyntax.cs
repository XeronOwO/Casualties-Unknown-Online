using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>One accepted argument sequence after the command word. An empty sequence accepts no arguments.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public sealed class CommandSyntax(params CommandArgument[] arguments)
{
	/// <summary>The required positions followed by any optional positions, in order.</summary>
	public IReadOnlyList<CommandArgument> Arguments { get; } = arguments is null ? [] : [.. arguments];
}
