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

	public bool Execute(string[] args)
	{
		if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
		{
			return false;
		}

		return _commands?.TryExecute("/" + string.Join(" ", args).TrimStart('/')) == true;
	}

	private void MirrorLine(ConsoleLine line) => _nativeOutput?.Invoke(line.Text);
}
