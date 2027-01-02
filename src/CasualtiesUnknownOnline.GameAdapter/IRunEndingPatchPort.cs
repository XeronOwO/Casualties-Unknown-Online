using System.Collections;
using CasualtiesUnknownOnline.GameState.Domains.World;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IRunEndingPatchPort
{
	bool RedirectEnding(WorldGeneration scene, RunEnding candidate, ref IEnumerator result);
	void UpdateEnding(WorldGeneration scene);
	bool BeforeEscape(EndLabScript lab);
	bool BlockLabItemUsage(bool native);
	float LabDoorDistance(float distance);
	IEnumerator WaitForStory(int type, IEnumerator native);
	void ObserveStoryNote(WorldGeneration scene, ScrollableText note);
	bool RetainStoryNote(ScrollableText note, string text);
	bool HandleEndingDescent(WorldGeneration scene);
	bool HandleMercenaryScanner(Body body, Item item);
	bool BeforeLabGuardSpawn(GuardSpawner door);
	float LabGuardDoorRenderProgress(GuardSpawner door);
}
