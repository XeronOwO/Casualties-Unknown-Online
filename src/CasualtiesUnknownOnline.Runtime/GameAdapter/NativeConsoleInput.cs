using System;
using CasualtiesUnknownOnline.Runtime.Session.Commands;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>The native console key and command binds share the active UI's command service.</summary>
public sealed class NativeConsoleInput
{
	private ICommandControl? _commands;
	private CommandConsoleService? _service;
	private Action<string>? _nativeOutput;

	public void Bind(ICommandControl commands)
	{
		if (ReferenceEquals(_commands, commands))
		{
			return;
		}

		if (_service is not null)
		{
			_service.LineAdded -= MirrorLine;
		}

		_commands = commands;
		_service = commands as CommandConsoleService;
		if (_service is not null)
		{
			_service.LineAdded += MirrorLine;
		}
	}

	public void BindNativeOutput(Action<string> output) => _nativeOutput = output;

	/// <summary>
	/// Keeps the game's local command wrappers available while ensuring every
	/// command they expand is intercepted and dispatched by CUO. CUO-owned names
	/// and aliases always stay on the shared command path, even when hidden by
	/// the caller's permissions. A mod may use a fixed utility's spelling on
	/// the slash surface without replacing the native utility.
	/// </summary>
	public bool ShouldRunNativeLocalCommand(string commandName, bool isConfiguredNativeAlias)
	{
		if (_service is null || IsRetiredCommand(commandName)
			|| _service.OwnsCommandName(commandName, includeMods: isConfiguredNativeAlias))
		{
			return false;
		}

		return isConfiguredNativeAlias || commandName.ToLowerInvariant() is
			"addcustomcommand" or
			"alert" or
			"bind" or
			"copylog" or
			"echo" or
			"errorlogging" or
			"log" or
			"loglocale" or
			"music" or
			"openfolder" or
			"playsound" or
			"removecustomcommand" or
			"repeat" or
			"setconsolecolor" or
			"setconsoleheight" or
			"ui";
	}

	internal static bool IsRetiredCommand(string name) =>
		name.Equals("dunemode", StringComparison.OrdinalIgnoreCase)
		|| name.Equals("spawncharacter", StringComparison.OrdinalIgnoreCase);

	internal void ShowAchievementWarning() => _service?.ShowAchievementWarning();

	// A local utility writes only to the native buffer. It still uses the console's reply formatter.
	internal string FormatNativeReply(string text) => _service?.FormatNativeReply(text) ?? text;

	public bool Execute(string[] args)
	{
		if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
		{
			return false;
		}

		if (args[0].Equals("tp", StringComparison.OrdinalIgnoreCase))
		{
			if (args.Length == 1)
			{
				args = ["tp", "cursor"];
			}
			else if (args.Length == 2 && NativeGameplayPolicy.Point(args[1], out var point))
			{
				return _commands?.TryExecute(WorldCoordinates.TeleportCommand(point)) == true;
			}
		}

		return _commands?.TryExecute("/" + string.Join(" ", args).TrimStart('/')) == true;
	}

	private void MirrorLine(ConsoleLine line) => _nativeOutput?.Invoke(line.Text);
}
