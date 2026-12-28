using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// Binds <see cref="IModMoodleDefinition"/> definitions from shared-content mods
/// into a small, validated static moodle/presentation descriptor registry.
/// This provider intentionally does not feed the vanilla moodle manager: custom
/// moodle display is a GameAdapter/local-UI concern and needs a real UI seam.
/// The typed content registry is the stable migration base for that later work.
/// </summary>
public sealed class GameAdapterMoodleContentProvider(
	ILogger<GameAdapterMoodleContentProvider> log) : IContentBindingProvider, ICuoService
{
	private readonly ContentSprites _sprites = new(log);
	private readonly ILogger<GameAdapterMoodleContentProvider> _log = log;
	private readonly Dictionary<string, IModMoodleDefinition> _definitions = [];

	/// <inheritdoc />
	public string Kind => ModContentKind.Moodle;

	/// <inheritdoc />
	public bool TryBind(ModContentRegistration registration)
	{
		if (registration.Definition is not IModMoodleDefinition definition)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} claims kind {Kind} but is a {Type}, not an {Expected} — refused.",
				registration.ModId, registration.Definition.Id, registration.Definition.Kind,
				registration.Definition.GetType().Name, nameof(IModMoodleDefinition));
			return false;
		}

		var id = registration.Definition.Id;
		if (string.IsNullOrWhiteSpace(id))
		{
			_log.LogWarning("[MoodleContent] {ModId} registered a moodle with an empty id — refused.", registration.ModId);
			return false;
		}

		if (string.IsNullOrWhiteSpace(definition.IconId))
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has no IconId — refused (a stable icon key is required for a moodle definition).",
				registration.ModId, id);
			return false;
		}

		if (definition.IconId.Length > 256)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} IconId is longer than the 256-character seam limit — refused.",
				registration.ModId, id);
			return false;
		}

		if (definition.Intensity < 0)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has a negative intensity {Intensity} — refused.",
				registration.ModId, id, definition.Intensity);
			return false;
		}

		if (definition.HoldSeconds < 0f)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has a negative HoldSeconds — refused.",
				registration.ModId, id);
			return false;
		}

		if (!ValidateAnimation(registration.ModId, id, definition.IconAnimation)
			|| !ValidateLimbTextFormats(registration.ModId, id, definition))
		{
			return false;
		}

		if (_definitions.ContainsKey(id))
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} is already registered by another moodle-content provider/definition — refused.",
				registration.ModId, id);
			return false;
		}

		_definitions.Add(id, definition);
		_sprites.Bind(registration);
		_log.LogInformation(
			"[MoodleContent] accepted {ModId}/{Id} (intensity {Intensity}, icon {Icon}; schema {SchemaVersion}).",
			registration.ModId, id, definition.Intensity, definition.IconId, registration.Definition.SchemaVersion);
		return true;
	}

	private bool ValidateAnimation(string modId, string id, IModMoodleAnimation? animation)
	{
		if (animation is null)
		{
			return true;
		}

		var framePaths = ModDeclarationCollections.OrEmpty(animation.FramePaths);
		if (framePaths.Count == 0
			|| float.IsNaN(animation.FramesPerSecond)
			|| float.IsInfinity(animation.FramesPerSecond)
			|| animation.FramesPerSecond <= 0f)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has an invalid icon animation — refused.",
				modId, id);
			return false;
		}

		var hasFrame = false;
		foreach (var path in framePaths)
		{
			if (!string.IsNullOrWhiteSpace(path))
			{
				hasFrame = true;
				break;
			}
		}

		if (!hasFrame)
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has an empty icon animation — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	private bool ValidateLimbTextFormats(string modId, string id, IModMoodleDefinition definition)
	{
		if (definition.LimbDisplayNameFormat is { Length: > 256 }
			|| definition.LimbDescriptionFormat is { Length: > 256 })
		{
			_log.LogWarning(
				"[MoodleContent] {ModId}/{Id} has a per-limb display format longer than the 256-character seam limit — refused.",
				modId, id);
			return false;
		}

		return true;
	}

	internal Sprite? LoadSprite(string id, string path) => _sprites.Load(id, path);

	public void Initialize()
	{
	}

	public void Start()
	{
	}

	public void Update()
	{
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
		ModStatus.MoodleAnimationRegistry.Clear();
		_sprites.Dispose();
		_definitions.Clear();
	}

	/// <summary>Resolve a bound static moodle descriptor.</summary>
	internal bool TryGetDefinition(string id, out IModMoodleDefinition definition) =>
		_definitions.TryGetValue(id, out definition!);
}
