namespace CasualtiesUnknownOnline.GameAdapter;

internal interface INativeConsolePatchPort
{
	void ShowCommandHint();
	void RouteConsoleCommand(ConsoleScript instance, string[] args, bool addToLog);
}
