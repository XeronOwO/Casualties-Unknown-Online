using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Configuration;

/// <summary>Local named sets of host rules. No access to general configuration or member data.</summary>
public sealed class ConfigurationProfileStore(string directory, ILogger<ConfigurationProfileStore> log)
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
			log.LogInformation("Saved a template with {Count} multiplayer rules.", HostRuleCensus.Rows.Count);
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
	public bool TryRead(string name, out IReadOnlyDictionary<HostRuleId, string> values, out Result error)
	{
		values = new Dictionary<HostRuleId, string>();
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
			if (!HasCompleteKeySet(stream))
			{
				return false;
			}
			var template = new ConfigFile(path, saveOnInit: false) { SaveOnConfigSet = false };
			if (template.Bind("Template", "Version", 0).Value != SchemaVersion)
			{
				return false;
			}

			var parsed = new Dictionary<HostRuleId, string>();
			foreach (var rule in HostRuleCensus.Rows)
			{
				var value = template.Bind("Rules", rule.Name, "").Value;
				if (!HostRuleValueText.TryParse(rule, value, out var canonical, out _) || canonical != value)
				{
					return false;
				}
				parsed.Add(rule.Id, canonical);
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
	private static bool HasCompleteKeySet(Stream stream)
	{
		var pending = new HashSet<string>(HostRuleCensus.Rows.Select(row => row.Name), StringComparer.Ordinal);
		var version = false;
		var section = "";
		using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
		while (reader.ReadLine() is { } raw)
		{
			var line = raw.Trim();
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}
			if (line is "[Template]" or "[Rules]")
			{
				section = line;
				continue;
			}
			var split = line.IndexOf('=');
			if (split < 1 || split == line.Length - 1)
			{
				return false;
			}
			var key = line.Substring(0, split).Trim();
			if (section == "[Template]" && key == "Version" && !version)
			{
				version = true;
			}
			else if (section != "[Rules]" || !pending.Remove(key))
			{
				return false;
			}
		}
		return version && pending.Count == 0;
	}

	/// <summary>Apply exactly the reviewed values in one host update. A changed file needs a fresh preview.</summary>
	public bool TryApply(string name, IReadOnlyDictionary<HostRuleId, string> preview, HostRuleSet current,
		IHostRulesEditor editor, Action save, out Result error)
	{
		if (!TryRead(name, out var values, out error))
		{
			return false;
		}

		var changes = new List<(HostRuleId Id, string Old, string New)>();
		foreach (var rule in HostRuleCensus.Rows)
		{
			if (!preview.TryGetValue(rule.Id, out var expected) || values[rule.Id] != expected)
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

		if (changes.Count == 0)
		{
			return true;
		}

		var applied = 0;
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

			save();
			log.LogInformation("Applied {Count} rules from a multiplayer template.", applied);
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
