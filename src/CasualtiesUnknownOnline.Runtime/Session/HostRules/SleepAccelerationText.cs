using System;

namespace CasualtiesUnknownOnline.Runtime.Session.HostRules;

public static class SleepAccelerationText
{
	public static string Format(SleepAccelerationMode mode) => mode switch
	{
		SleepAccelerationMode.Unconscious => "unconscious",
		SleepAccelerationMode.Sleeping => "sleeping",
		SleepAccelerationMode.Never => "never",
		_ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "unknown sleep acceleration mode"),
	};

	public static bool TryParse(string? text, out SleepAccelerationMode mode)
	{
		mode = text switch
		{
			"unconscious" => SleepAccelerationMode.Unconscious,
			"sleeping" => SleepAccelerationMode.Sleeping,
			_ => SleepAccelerationMode.Never,
		};
		return text is "unconscious" or "sleeping" or "never";
	}
}
