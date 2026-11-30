namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IFanBladePatchPort
{
	void OnFanStarted(FanTrap fan);
	bool HandleFanBladeBreak(FanTrap fan, int bladeIndex);
}
