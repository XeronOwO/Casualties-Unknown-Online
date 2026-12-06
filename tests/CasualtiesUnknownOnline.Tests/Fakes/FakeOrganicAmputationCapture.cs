using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.Tests.Fakes;

internal sealed class FakeOrganicAmputationCapture(CharacterDataMsg body) : ILocalCharacterCapture, ILocalOrganicAmputation
{
	internal List<(float Exposure, float? Terminal)> Grants { get; } = [];
	public bool HasLiveCapture => true;
	public CharacterDataMsg CaptureLocal() => body;

	public Func<float, float?, IReadOnlyList<CharacterLimbMsg>?>? CheckOrganicAmputation(int limbIndex) =>
		limbIndex == 3 ? Apply : null;

	private IReadOnlyList<CharacterLimbMsg> Apply(float exposure, float? terminal)
	{
		Grants.Add((exposure, terminal));
		if (terminal is { } done)
		{
			var tail = done - exposure;
			return
			[
				new CharacterLimbMsg { Index = 1, SkinHealth = 66f, MuscleHealth = 100f, BleedAmount = 30.0000019f, Pain = 100f, DisinfectionTime = 300f },
				new CharacterLimbMsg { Index = 3, Dismembered = true, SkinHealth = -tail, MuscleHealth = -tail, BleedAmount = tail * 0.3f, Pain = tail * 0.4f },
				new CharacterLimbMsg { Index = 4, Dismembered = true },
			];
		}

		return [new CharacterLimbMsg { Index = 3, SkinHealth = 50f - exposure, MuscleHealth = 50f - exposure, Pain = exposure * 0.4f }];
	}
}
