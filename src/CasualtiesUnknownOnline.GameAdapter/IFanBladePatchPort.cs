namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IFanBladePatchPort
{
	void OnFanStarted(FanTrap fan);
	void OnFanUpdate(FanTrap fan);
	bool HandleFanBladeBreak(FanTrap fan, int bladeIndex);
}
