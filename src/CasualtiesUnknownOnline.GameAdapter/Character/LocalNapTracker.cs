using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Tracks a voluntary nap or trader rest on the local body. The publisher
/// uses the nap variant to select the matching animation on other screens.
/// </summary>
internal sealed class LocalNapTracker : MonoBehaviour
{
	/// <summary>The last nap variant (0 = standard, 1 = alt/sick — see <see cref="NapPresentation"/>).</summary>
	public byte NapVariant;

	/// <summary>True only until the native wake transition ends this voluntary nap.</summary>
	public bool VoluntaryNap;
}
