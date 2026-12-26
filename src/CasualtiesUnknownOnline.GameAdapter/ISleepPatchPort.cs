namespace CasualtiesUnknownOnline.GameAdapter;

internal interface ISleepPatchPort
{
	bool AllowsRiderNap(Body body);

	float EnergyRecoveryRate(Body body);
}
