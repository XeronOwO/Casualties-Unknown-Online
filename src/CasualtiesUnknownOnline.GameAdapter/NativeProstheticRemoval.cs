using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using MapsterMapper;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>The native half of a remote immediate prosthesis removal. A checked limb is held
/// locally, never serialized or reconstructed from the operator's wound-view body.
/// </summary>
internal sealed class NativeProstheticRemoval
{
	private readonly Body _body;
	private readonly Limb _limb;
	private readonly Limb.ProstheticInfo _prosthesis;
	private readonly int _index;
	private bool _used;

	private NativeProstheticRemoval(Body body, Limb limb, int index)
	{
		_body = body;
		_limb = limb;
		_prosthesis = limb.prostheticInfo;
		_index = index;
	}

	// The Dismember postfix runs before DoAmputate applies the final neighbour bleed adjustment.
	// Only this exact invocation reports through the later operation result instead.
	internal static Limb? ApplyingLimb { get; private set; }

	internal static NativeProstheticRemoval? Check(int index)
	{
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
		if (body == null || !body.alive || index <= 2 || index >= body.limbs.Length)
		{
			return null;
		}

		var limb = body.limbs[index];
		return IsAttachedProsthesis(limb) ? new NativeProstheticRemoval(body, limb, index) : null;
	}

	internal IReadOnlyList<CharacterLimbMsg>? Apply(IMapper mapper)
	{
		if (_used || ApplyingLimb != null || _body == null || !_body.alive || !HarmonyTraverse.HasLiveWorld
			|| PlayerCamera.main.body != _body || _index >= _body.limbs.Length || _body.limbs[_index] != _limb
			|| !IsAttachedProsthesis(_limb) || !_prosthesis.Equals(_limb.prostheticInfo)
			|| !WorldGeneration.world.worldExists || HarmonyTraverse.IsRegenerating() || WoundView.view == null)
		{
			return null;
		}

		_used = true;
		var affected = new HashSet<Limb>(TourniquetScript.GetLowerLimbs(_limb));
		affected.UnionWith(_limb.connectedLimbs.Where(neighbour => !neighbour.dismembered));
		var woundView = WoundView.view;
		var selection = woundView.limbLookingAt;
		ApplyingLimb = _limb;
		try
		{
			using var scope = CallContext.Enter(CallContext.Origin.CharacterMedicalUse);
			// The checked prosthetic branch does not read the tool. Its real item stays with the operator.
			Item.DoAmputate(null, _limb);
		}
		finally
		{
			ApplyingLimb = null;
			woundView.limbLookingAt = selection;
		}

		return _limb.dismembered && !_limb.prostheticInfo.hasProsthetic
			? CharacterDataCapture.CaptureLimbs(mapper, _body).Where(row => affected.Contains(_body.limbs[row.Index])).ToArray()
			: null;
	}

	private static bool IsAttachedProsthesis(Limb? limb) => limb != null && !limb.dismembered
		&& !limb.isHead && !limb.isVital && !limb.isAbdomen && limb.prostheticInfo.hasProsthetic;
}
