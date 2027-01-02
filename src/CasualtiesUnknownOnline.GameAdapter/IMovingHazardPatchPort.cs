namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IMovingHazardPatchPort
{
	bool BeforeTechballUpdate(TechballScript capsule);
	void AfterTechballUpdate(TechballScript capsule, float bounceVolume);
	void OnFanStarted(FanTrap fan);
	void OnFanUpdate(FanTrap fan);
	bool HandleFanBladeBreak(FanTrap fan, int bladeIndex);
}
