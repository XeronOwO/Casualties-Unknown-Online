namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>One-shot care on the local player, including timed operations outside item callbacks.</summary>
[ApiStability(ApiStabilityLevel.Experimental)]
public interface IModTreatments
{
	/// <summary>
	/// Remove a fraction in (0, 1] of a wound's current bleeding on the game thread.
	/// Pass the live Limb component's instance ID. Never send that ID over the network.
	/// Returns false for invalid input, a foreign, missing or severed limb, or no active bleeding.
	/// </summary>
	bool TryReduceBleeding(int limbInstanceId, float fraction);
}
