namespace CasualtiesUnknownOnline.GameAdapter;

internal interface INativeConsolePatchPort
{
	void ShowCommandHint();
	void ShowAchievementWarning();
	bool ShouldRunNativeLocalCommand(string commandName, bool isConfiguredNativeAlias);
	void RouteConsoleCommand(ConsoleScript instance, string[] args, bool addToLog);
}
