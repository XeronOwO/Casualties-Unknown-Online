using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using MapsterMapper;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>A checked extremity on the patient's actual body. Native Dismember owns all
/// cascades, items, sounds and lifecycle callbacks; this applies the saw's additional effects.</summary>
internal sealed class NativeOrganicAmputation
{
	private readonly Body _body;
	private readonly Limb _limb;
	private readonly int _index;
	private readonly AmputationRules _rules = RunChallenges.Amputation;
	private bool _completed;
	private float _exposure;

	private NativeOrganicAmputation(Body body, int index)
	{
		_body = body;
		_index = index;
		_limb = body.limbs[index];
	}

	internal static Limb? ApplyingLimb { get; private set; }

	internal static NativeOrganicAmputation? Check(int index)
	{
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
		return body != null && body.alive && index > 2 && index < body.limbs.Length && CanCut(body.limbs[index])
			? new NativeOrganicAmputation(body, index) : null;
	}

	/// <summary>Apply ordered, cumulative render exposure. Progress in the operator's fixed-tick
	/// minigame is not a measurement of render exposure and does not change the wound by itself.</summary>
	internal bool ApplyExposure(float exposure)
	{
		if (!CanApply() || !IsNextExposure(exposure))
		{
			return false;
		}

		ApplyDose(exposure - _exposure);
		_exposure = exposure;
		return true;
	}

	internal IReadOnlyList<CharacterLimbMsg>? ApplyExposure(IMapper mapper, float exposure) => ApplyExposure(exposure)
		? [CharacterDataCapture.CaptureLimbs(mapper, _body)[_index]] : null;

	/// <summary>The final render step follows the irreversible native cut, not the other way around.</summary>
	internal IReadOnlyList<CharacterLimbMsg>? Complete(IMapper mapper, float beforeCut, float afterCut)
	{
		if (!CanApply() || !IsNextExposure(beforeCut) || !IsFinite(afterCut) || afterCut < beforeCut)
		{
			return null;
		}

		ApplyDose(beforeCut - _exposure);
		_completed = true;
		var affected = new HashSet<Limb>(TourniquetScript.GetLowerLimbs(_limb));
		affected.UnionWith(_limb.connectedLimbs.Where(neighbour => !neighbour.dismembered));
		var view = WoundView.view;
		var selection = view.limbLookingAt;
		ApplyingLimb = _limb;
		try
		{
			using var scope = CallContext.Enter(CallContext.Origin.CharacterMedicalUse);
			_limb.Dismember();
			// AmputationMinigame.Update, after Dismember and before it closes the UI.
			foreach (var neighbour in _limb.connectedLimbs.Where(neighbour => !neighbour.dismembered))
			{
				neighbour.infected = false;
				neighbour.infectionAmount = 0f;
				neighbour.SetDisinfect(300f);
				neighbour.bleedAmount *= _rules.Bleed;
				neighbour.muscleHealth = 100f;
				neighbour.skinHealth = 66f;
			}

			_body.traumaAmount -= _rules.TraumaRelief;
			ApplyDose(afterCut - beforeCut);
		}
		finally
		{
			ApplyingLimb = null;
			view.limbLookingAt = selection;
		}

		return _limb.dismembered
			? CharacterDataCapture.CaptureLimbs(mapper, _body).Where(row => affected.Contains(_body.limbs[row.Index])).ToArray()
			: null;
	}

	private bool CanApply() => !_completed && ApplyingLimb == null && _body != null && _body.alive
		&& PlayerCamera.main != null && PlayerCamera.main.body == _body && _index < _body.limbs.Length
		&& _body.limbs[_index] == _limb && CanCut(_limb) && HarmonyTraverse.HasLiveWorld && WorldGeneration.world.worldExists
		&& !HarmonyTraverse.IsRegenerating() && WoundView.view != null;

	private static bool CanCut(Limb? limb) => limb != null && !limb.dismembered
		&& !limb.isHead && !limb.isVital && !limb.isAbdomen && !limb.prostheticInfo.hasProsthetic;

	private bool IsNextExposure(float exposure) => IsFinite(exposure) && exposure >= _exposure;

	private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

	private void ApplyDose(float dose)
	{
		_limb.pain += dose * _rules.Pain;
		_limb.skinHealth -= dose;
		_limb.muscleHealth -= dose;
		_limb.bleedAmount += dose * _rules.Bleed;
	}
}
