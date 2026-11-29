namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>
/// The co-op layer panel's late-frame pass reads the living group's state after the frame's updates.
/// </summary>
public interface ILayerPanelVisibilityPump
{
	/// <summary>Shows the host panel when the living share reaches the threshold and keeps the guest panel hidden.</summary>
	void PumpLayerPanelVisibility();
}
