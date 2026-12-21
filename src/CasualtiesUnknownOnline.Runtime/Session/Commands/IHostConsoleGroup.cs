using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Opt-in built-ins share the console relay and its host-side permission checks.</summary>
internal interface IHostConsoleGroup : IConsoleCommandGroup
{
	ConsoleAnswer AnswerOnHost(string command, ulong requester, IReadOnlyList<string> args);
}
