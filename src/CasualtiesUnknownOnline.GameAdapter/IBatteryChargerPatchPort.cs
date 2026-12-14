namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IBatteryChargerPatchPort
{
	void OnBatteryChargerStarted(BatteryRecharger charger);

	bool HandleBatteryInsert(BatteryRecharger charger);

	void ReconcileBatterySlots(BatteryRecharger charger);

	void RecordBatteryCharge(BatteryRecharger charger);

	void RecordDeviceBattery(Item device);
}
