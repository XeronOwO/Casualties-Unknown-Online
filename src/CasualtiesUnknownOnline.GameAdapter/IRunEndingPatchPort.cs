using System.Collections;
using CasualtiesUnknownOnline.GameState.Domains.World;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IRunEndingPatchPort
{
	bool RedirectEnding(WorldGeneration scene, RunEnding candidate, ref IEnumerator result);
	void UpdateGuestEnding(WorldGeneration scene);
	bool HandleEndingDescent(WorldGeneration scene);
	bool HandleMercenaryScanner(Body body, Item item);
	bool BeforeLabGuardSpawn(GuardSpawner door);
	float LabGuardDoorRenderProgress(GuardSpawner door);
}
