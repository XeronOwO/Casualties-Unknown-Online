using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Mods;

/// <summary>A registered, local-only section of the native Mods page.</summary>
public sealed class ModUiSection
{
	private readonly Action<IModUiLayout> _draw;
	private readonly ILogger _log;
	private readonly string _prefix;
	private bool _registered = true;
	private bool _reportedFailure;

	internal ModUiSection(string modId, string id, string title, int generation, Action<IModUiLayout> draw, ILogger log)
	{
		ModId = modId;
		Id = id;
		Title = title;
		_draw = draw;
		_log = log;
		// Registration generations prevent a replacement with the same id inheriting the old field's focus.
		_prefix = $"mods.{modId.Length}:{modId}.{generation}.";
	}

	public string ModId { get; }
	public string Id { get; }
	public string Title { get; }

	public string ScrollPage { get; private set; } = "";
	public bool IsTab { get; internal init; }
	public string TabKey => _prefix + "tab";
	private bool _toggle;

	internal void RequestToggle() => _toggle = true;

	public bool TakeToggle()
	{
		var requested = _registered && _toggle;
		_toggle = false;
		return requested;
	}

	internal void Unregister() => _registered = false;

	/// <summary>Publish the rows and their actions together. Null signals a failed section, not a failed page.</summary>
	public IReadOnlyList<OnlineUiRowModel>? Build(IDictionary<string, Action<OnlineUiIntent>> actions)
	{
		if (!_registered)
		{
			return [];
		}

		var builder = new ModUiLayoutBuilder(_prefix, Invoke);
		try
		{
			builder.Draw(_draw);
			ScrollPage = builder.ScrollPageId;
			_reportedFailure = false;
		}
		catch (Exception error)
		{
			if (!_reportedFailure)
			{
				_log.LogError(error, "[Mods] {ModId}/{Id}: failed to build native UI section.", ModId, Id);
				_reportedFailure = true;
			}

			return null;
		}

		// A callback may unregister itself while the page is iterating a snapshot.
		if (!_registered)
		{
			return [];
		}

		foreach (var action in builder.Actions)
		{
			actions.Add(action.Key, action.Value);
		}

		return builder.Rows;
	}

	private void Invoke(Action<OnlineUiIntent> handle, OnlineUiIntent intent)
	{
		if (!_registered)
		{
			return;
		}

		try
		{
			handle(intent);
		}
		catch (Exception error)
		{
			_log.LogError(error, "[Mods] {ModId}/{Id}: failed to handle {Control}.", ModId, Id, intent.ControlId);
		}
	}
}
