namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Connects the native layer panel and Continue action to the session's living-share rule.
/// </summary>
internal interface ILayerPanelPatchPort
{
	bool ControlsLayerPanelVisibility { get; }
	bool CanContinueFromLayerPanel(bool localBodyAtFloor);
}
