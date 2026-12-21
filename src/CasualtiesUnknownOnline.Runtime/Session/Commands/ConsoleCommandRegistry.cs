using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The local console command registry. Built-in commands are discovered once
/// from <see cref="ConsoleCommandAttribute"/>-marked methods; mod commands are
/// added at mod discovery through the Abstractions adapter. Reads are exposed
/// as read-only collections, while the private side keeps a dictionary for
/// O(1) command lookup and duplicate rejection.
/// </summary>
public sealed class ConsoleCommandRegistry
{
	private readonly List<CommandDefinition> _commands = [];
	private readonly Dictionary<string, CommandDefinition> _commandsByName = [with(StringComparer.OrdinalIgnoreCase)];

	/// <summary>All registered commands, in registration order.</summary>
	internal IReadOnlyList<CommandDefinition> All => _commands;

	internal CommandDefinition? Find(string name) =>
		_commandsByName.TryGetValue(name, out var command) ? command : null;

	/// <summary>
	/// Scans <paramref name="owner"/>'s type for <see cref="ConsoleCommandAttribute"/>
	/// methods and registers them as immutable built-in entries. Validation is
	/// fail-fast: a malformed built-in attribute is an internal programming error.
	/// </summary>
	internal void AddBuiltIns(object owner)
	{
		var methods = owner.GetType()
			.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
			.OrderBy(m => m.MetadataToken);

		foreach (var method in methods)
		{
			var attribute = method.GetCustomAttribute<ConsoleCommandAttribute>(inherit: false);
			if (attribute is null)
			{
				continue;
			}

			if (method.ReturnType != typeof(ConsoleAnswer))
			{
				throw new InvalidOperationException(
					$"Console command handler {method.Name} must return ConsoleAnswer; got {method.ReturnType}.");
			}

			var parameters = method.GetParameters();
			if (parameters.Length != 1 || parameters[0].ParameterType != typeof(IReadOnlyList<string>))
			{
				throw new InvalidOperationException(
					$"Console command handler {method.Name} must accept a single IReadOnlyList<string> argument.");
			}

			var handler = (Func<IReadOnlyList<string>, ConsoleAnswer>)method.CreateDelegate(
				typeof(Func<IReadOnlyList<string>, ConsoleAnswer>), owner);
			var definition = new CommandDefinition(
				attribute.Name,
				attribute.Description,
				attribute.Permission,
				attribute.Gate,
				attribute.Usage,
				attribute.ArgumentKinds,
				handler,
				attribute.Aliases,
				RelayAnswer: owner is IHostConsoleGroup group
					? (requester, args) => group.AnswerOnHost(attribute.Name, requester, args) : null);

			IReadOnlyList<CommandSyntax>? syntax = null;
			if (attribute.Syntax is { } propertyName)
			{
				var property = method.DeclaringType!.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				syntax = property?.GetValue(null) as IReadOnlyList<CommandSyntax>;
				if (syntax is not { Count: > 0 })
				{
					throw new InvalidOperationException($"Console command {method.Name} must declare a nonempty syntax in {propertyName}.");
				}
			}

			if (!TryAdd(definition, out var error, syntax))
			{
				throw new InvalidOperationException($"Built-in console command registration failed: {error}");
			}
		}
	}

	internal bool TryAdd(CommandDefinition definition, out string? error, IReadOnlyList<CommandSyntax>? syntax = null)
	{
		if (string.IsNullOrWhiteSpace(definition.Name))
		{
			error = "command name must not be empty";
			return false;
		}

		if (syntax is not null)
		{
			if (definition.ArgumentKinds.Count != 0)
			{
				error = "syntax alternatives already declare their completion kinds";
				return false;
			}

			if (!ConsoleCommandTree.TryCompile(syntax, out var paths, out error))
			{
				return false;
			}

			// The flat overview shows the first signature. Completion consults every viable path.
			definition = definition with
			{
				Syntax = paths,
				ArgumentKinds = [.. paths[0].Nodes.Select(node => node.Kind)],
			};
		}

		// Every word that reaches the command claims a slot: the name and each alias, so a second command cannot shadow one and a removal takes them all.
		var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { definition.Name };
		foreach (var alias in definition.Aliases)
		{
			if (string.IsNullOrWhiteSpace(alias))
			{
				error = $"command '/{definition.Name}' declares an empty alias";
				return false;
			}

			if (!words.Add(alias))
			{
				error = $"command '/{definition.Name}' repeats the name or alias '{alias}'";
				return false;
			}
		}

		foreach (var word in words)
		{
			if (_commandsByName.ContainsKey(word))
			{
				error = $"command '/{word}' is already registered";
				return false;
			}
		}

		_commands.Add(definition);
		foreach (var word in words)
		{
			_commandsByName.Add(word, definition);
		}

		error = null;
		return true;
	}

	internal bool TryRemove(string name)
	{
		if (!_commandsByName.TryGetValue(name, out var definition))
		{
			return false;
		}

		RemoveWhere(command => ReferenceEquals(command, definition));
		return true;
	}

	internal void RemoveMod(string modId) => RemoveWhere(command => command.OwnerModId == modId);

	private void RemoveWhere(Predicate<CommandDefinition> matches)
	{
		// Use the words actually claimed at registration, even if a mod has since changed its alias list.
		foreach (var word in _commandsByName.Where(pair => matches(pair.Value)).Select(pair => pair.Key).ToList())
		{
			_commandsByName.Remove(word);
		}

		_commands.RemoveAll(matches);
	}
}
