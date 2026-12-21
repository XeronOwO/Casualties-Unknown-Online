using System;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

/// <summary>The canonical config and gamerule text for manual world-speed access.</summary>
public static class ManualWorldSpeedAccessText
{
	public static string Format(ManualWorldSpeedAccess access) => access switch
	{
		ManualWorldSpeedAccess.Disabled => "disabled",
		ManualWorldSpeedAccess.HostOnly => "host_only",
		ManualWorldSpeedAccess.Anyone => "anyone",
		_ => throw new ArgumentOutOfRangeException(nameof(access), access, "unknown manual world-speed access"),
	};

	public static bool TryParse(string? text, out ManualWorldSpeedAccess access)
	{
		access = text switch
		{
			"disabled" => ManualWorldSpeedAccess.Disabled,
			"host_only" => ManualWorldSpeedAccess.HostOnly,
			"anyone" => ManualWorldSpeedAccess.Anyone,
			_ => ManualWorldSpeedAccess.Disabled,
		};
		return text is "disabled" or "host_only" or "anyone";
	}
}
