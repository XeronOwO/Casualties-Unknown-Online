namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal interface IModSettingsSurface
{
	bool IsActive { get; }
	void Tick(IModSettingsPage page);
}
