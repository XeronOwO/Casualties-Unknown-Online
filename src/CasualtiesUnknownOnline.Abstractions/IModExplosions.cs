namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>One live blast, routed by a synchronized mod. Never replay archived events.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModExplosions
{
	/// <summary>Apply the full blast once on the host, including the shared world's damage.</summary>
	bool TryDetonate(ModExplosion blast);

	/// <summary>On a guest, play the effects and apply local body damage without editing the shared world.</summary>
	bool TryReplay(ModExplosion blast);
}
