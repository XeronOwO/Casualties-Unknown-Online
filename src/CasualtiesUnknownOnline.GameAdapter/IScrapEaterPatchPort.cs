namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IScrapEaterPatchPort
{
	bool HandleScrapPayment(ScrapEaterScript eater);

	void OnScrapEaterStarted(ScrapEaterScript eater);
}
