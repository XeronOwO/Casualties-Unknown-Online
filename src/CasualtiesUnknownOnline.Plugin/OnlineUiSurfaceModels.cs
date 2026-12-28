using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline;

/// <summary>All panels in one frame share the action table built for that frame.</summary>
internal readonly record struct OnlineUiSurfaceModels(
	OnlineUiWindowModel? Window,
	OnlineUiPanelModel? ContextMenu,
	OnlineUiPanelModel? SleepHud,
	OnlineUiPanelModel? RidingHud,
	OnlineUiPanelModel? SpectatorHud);
