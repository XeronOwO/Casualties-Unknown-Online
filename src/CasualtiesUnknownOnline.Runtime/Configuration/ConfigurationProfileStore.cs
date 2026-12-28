using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>Local named sets of host rules. No access to general configuration or member data.</summary>
public sealed class ConfigurationProfileStore(string directory, ILogger<ConfigurationProfileStore> log,
	ModConfigurationStore? configuration = null)
{
	public enum Result
	{
		None,
		InvalidName,
		ReadFailed,
		WriteFailed,
		Incompatible,
		Exists,
		ApplyFailed,
		RestoreFailed,
		Changed,
		Applied,
		Saved,
		Deleted,
	}

	public const int NameLimit = 32;
	public const string ProfileFileExtension = ".cfg";
	private const int SchemaVersion = 1;

	public bool TrySave(string name, HostRuleSet current, bool replace, out Result error)
	{
		if (!IsValid(name))
		{
			error = Result.InvalidName;
			return false;
		}

		var path = PathFor(name);
		var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			Directory.CreateDirectory(directory);
			var template = new ConfigFile(temporary, saveOnInit: false) { SaveOnConfigSet = false };
			template.Bind("Template", "Version", SchemaVersion);
			foreach (var rule in HostRuleCensus.Rows)
			{
				template.Bind("Rules", rule.Name, HostRuleValueText.Describe(current, rule));
			}
			var count = HostRuleCensus.Rows.Count;
			foreach (var rule in configuration?.Rules ?? [])
			{
				template.Bind("Mod." + rule.ModId, rule.Key, rule.Serialized);
				count++;
			}
			template.Save();

			if (replace)
			{
				File.Replace(temporary, path, destinationBackupFileName: null);
			}
			else
			{
				File.Move(temporary, path);
			}

			error = Result.None;
			log.LogInformation("Saved a template with {Count} multiplayer rules.", count);
			return true;
		}
		catch (Exception ex) when (IsFileFailure(ex))
		{
			error = !replace && File.Exists(path) ? Result.Exists : Result.WriteFailed;
			log.LogWarning("Could not save a rule template ({Reason}).", ex.GetType().Name);
			return false;
		}
		finally
		{
			try
			{
				File.Delete(temporary);
			}
			catch (Exception ex) when (IsFileFailure(ex))
			{
				log.LogWarning("Could not clean up a temporary rule template ({Reason}).", ex.GetType().Name);
			}
		}
	}

	/// <summary>Validate the whole set before making a preview or offering a write.</summary>
	public bool TryRead(string name, out ConfigurationProfilePreview values, out Result error)
	{
		values = new ConfigurationProfilePreview();
		if (!IsValid(name))
		{
			error = Result.InvalidName;
			return false;
		}

		error = Result.Incompatible;
		try
		{
			var path = PathFor(name);
			using var stream = File.OpenRead(path);
			var modRules = configuration?.Rules.ToArray() ?? [];
			if (!HasCompleteKeySet(stream, modRules))
			{
				return false;
			}
			var template = new ConfigFile(path, saveOnInit: false) { SaveOnConfigSet = false };
			if (template.Bind("Template", "Version", 0).Value != SchemaVersion)
			{
				return false;
			}

			var parsed = new ConfigurationProfilePreview();
			foreach (var rule in HostRuleCensus.Rows)
			{
				var value = template.Bind("Rules", rule.Name, "").Value;
				if (!HostRuleValueText.TryParse(rule, value, out var canonical, out _) || canonical != value)
				{
					return false;
				}
				parsed.BuiltIn.Add(rule.Id, canonical);
			}

			foreach (var rule in modRules)
			{
				var candidate = template.Bind("Mod." + rule.ModId, rule.Key, "").Value;
				if (rule.Stage(candidate) == null)
				{
					return false;
				}
				parsed.Mods.Add(rule, (rule.Serialized, candidate));
			}

			values = parsed;
			error = Result.None;
			return true;
		}
		catch (Exception ex)
		{
			log.LogWarning("Could not read a rule template ({Reason}).", ex.GetType().Name);
			if (IsFileFailure(ex) && ex is not EndOfStreamException)
			{
				error = Result.ReadFailed;
			}

			return false;
		}
	}

	// ConfigFile normally accepts unknown keys, merges duplicates and supplies missing
	// defaults. A template must account for every rule exactly once before preview.
	private static bool HasCompleteKeySet(Stream stream, IReadOnlyList<IModSettingBinding> modRules)
	{
		var pending = new HashSet<(string Section, string Key)> { ("[Template]", "Version") };
		foreach (var rule in HostRuleCensus.Rows)
		{
			pending.Add(("[Rules]", rule.Name));
		}
		foreach (var rule in modRules)
		{
			pending.Add(("[Mod." + rule.ModId + "]", rule.Key));
		}
		var sections = new HashSet<string>(pending.Select(pair => pair.Section), StringComparer.Ordinal);
		var section = "";
		using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
		while (reader.ReadLine() is { } raw)
		{
			var line = raw.Trim();
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}
			if (sections.Remove(line))
			{
				section = line;
				continue;
			}
			var split = line.IndexOf('=');
			if (split < 1)
			{
				return false;
			}
			var key = line.Substring(0, split).Trim();
			if (!pending.Remove((section, key)))
			{
				return false;
			}
		}
		return pending.Count == 0;
	}

	/// <summary>Apply exactly the reviewed values in one host update. A changed file needs a fresh preview.</summary>
	public bool TryApply(string name, ConfigurationProfilePreview preview, HostRuleSet current,
		IHostRulesEditor editor, Action save, out Result error)
	{
		if (!TryRead(name, out var values, out error))
		{
			return false;
		}

		if (!values.MatchesMods(preview))
		{
			error = Result.Changed;
			return false;
		}
		var modChanges = values.ModChanges.ToArray();
		var changes = new List<(HostRuleId Id, string Old, string New)>();
		foreach (var rule in HostRuleCensus.Rows)
		{
			if (!preview.BuiltIn.TryGetValue(rule.Id, out var expected) || values[rule.Id] != expected)
			{
				error = Result.Changed;
				return false;
			}

			var before = HostRuleValueText.Describe(current, rule);
			if (before != expected)
			{
				changes.Add((rule.Id, before, expected));
			}
		}

		if (changes.Count == 0 && modChanges.Length == 0)
		{
			return true;
		}

		var applied = 0;
		var appliedMods = 0;
		try
		{
			foreach (var change in changes)
			{
				if (!editor.TrySet(change.Id, change.New, out _))
				{
					error = Result.ApplyFailed;
					return false;
				}

				applied++;
			}

			foreach (var change in modChanges)
			{
				if (!change.Entry.TrySetSerialized(change.New))
				{
					error = Result.ApplyFailed;
					return false;
				}
				appliedMods++;
			}

			save();
			log.LogInformation("Applied {Count} rules from a multiplayer template.", applied + appliedMods);
			return true;
		}
		catch (Exception ex)
		{
			log.LogWarning("Could not apply a rule template ({Reason}).", ex.GetType().Name);
			error = Result.ApplyFailed;
			return false;
		}
		finally
		{
			if (error != Result.None)
			{
				for (var index = appliedMods - 1; index >= 0; index--)
				{
					var change = modChanges[index];
					if (!change.Entry.TrySetSerialized(change.Old))
					{
						log.LogError("Could not restore mod rule {Mod}/{Rule}.", change.Entry.ModId, change.Entry.Key);
						error = Result.RestoreFailed;
					}
				}
				for (var index = applied - 1; index >= 0; index--)
				{
					var change = changes[index];
					if (!editor.TrySet(change.Id, change.Old, out _))
					{
						log.LogError("Could not restore rule {Rule} after an unsuccessful template write.", change.Id);
						error = Result.RestoreFailed;
					}
				}
			}
		}
	}

	public bool TryDelete(string name, out Result error)
	{
		if (!IsValid(name))
		{
			error = Result.InvalidName;
			return false;
		}

		try
		{
			var path = PathFor(name);
			if (!File.Exists(path))
			{
				error = Result.ReadFailed;
				return false;
			}

			File.Delete(path);
			error = Result.None;
			return true;
		}
		catch (Exception ex) when (IsFileFailure(ex))
		{
			log.LogWarning("Could not delete a rule template ({Reason}).", ex.GetType().Name);
			error = Result.WriteFailed;
			return false;
		}
	}

	public bool TryList(out string[] names)
	{
		try
		{
			names = Directory.Exists(directory)
				? [.. Directory.GetFiles(directory, "*" + ProfileFileExtension)
					.Select(Path.GetFileNameWithoutExtension)
					.Where(IsValid)
					.OrderBy(name => name, StringComparer.OrdinalIgnoreCase)]
				: [];
			return true;
		}
		catch (Exception ex) when (IsFileFailure(ex))
		{
			log.LogWarning("Could not list rule templates ({Reason}).", ex.GetType().Name);
			names = [];
			return false;
		}
	}

	private string PathFor(string name) => Path.Combine(directory, name + ProfileFileExtension);

	private static bool IsValid(string name) =>
		!string.IsNullOrWhiteSpace(name) && name.Length <= NameLimit && name == name.Trim()
		&& !name.EndsWith(".", StringComparison.Ordinal) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
		&& name.IndexOfAny(['/', '\\', '<', '>']) < 0 && !name.Any(char.IsControl);

	private static bool IsFileFailure(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;
}
