using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using BepInEx;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.BulkTransfer.Core;
using Newtonsoft.Json;

namespace SkinSyncMod;

public sealed partial class SkinMod
{
	private sealed class Stored
	{
		public string Active = "";
		public Dictionary<string, string> Edits = new(StringComparer.Ordinal);
	}

	private sealed class Selection(string name, byte[] data)
	{
		internal string Name { get; } = name;
		internal byte[] Data { get; } = data;
		internal string Hash { get; } = BulkSender.Hash(data);
		internal Dictionary<string, byte[]> Files { get; } = SkinBundle.Decode(data);
	}

	private Dictionary<string, string> _paths = [];
	private string[] _names = [];
	private Stored _stored = new();
	private Selection? _current;
	private Selection? _candidate;
	private string _pick = "";
	private string _notice = "";
	private SkinSyncSettings _draft = new();
	private List<AccessoryConfigLoader.Entry> _accessories = [];
	private int _accessory;
	private Task<Selection>? _loading;
	private bool _commitWhenReady;
	private int _selection;
	private int _reading;
	private bool _previewDirty;
	private float _previewAt;
	private static readonly byte[] Empty = new byte[100 * 100 * 4];
	private byte[] _preview = Empty;
	private IModSetting<string> _local = null!;

	private void Scan(bool initial)
	{
		try
		{
			_paths = SkinLibrary.Scan(Path.Combine(Paths.PluginPath, "CustomSprites"));
			_names = _paths.Keys.ToArray();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			_notice = "unreadable";
			SkinDiagnostics.Warn("local library");
			return;
		}

		var prior = initial ? _stored.Active : _pick;
		var exists = _paths.ContainsKey(prior);
		Select(exists ? prior : _names.FirstOrDefault() ?? "",
			exists && prior == _stored.Active && !string.IsNullOrEmpty(prior));
		if (!exists && prior.Length > 0)
		{
			_notice = "missing";
		}
	}

	private void Select(string name, bool commit)
	{
		_selection++;
		_pick = name;
		_commitWhenReady = commit;
		_notice = "";
		_preview = Empty;
		SkinPreviewRenderer.ClearPreview();
		_previewDirty = false;
		_accessory = 0;
		_accessories = [];
		_candidate = null;
		if (_loading == null)
		{
			StartRead();
		}
	}

	private void StartRead()
	{
		if (_paths.TryGetValue(_pick, out var dir))
		{
			_reading = _selection;
			var target = _pick;
			var names = RenderNames.Create();
			_loading = Task.Run(() => new Selection(target, SkinLibrary.Read(dir, names)));
		}
	}

	private void Cycle(int direction)
	{
		if (_names.Length == 0)
		{
			Scan(false);
			return;
		}
		var index = Array.IndexOf(_names, _pick);
		Select(_names[(index + _names.Length + direction) % _names.Length], true);
	}

	private void PumpLibrary(float now)
	{
		if (_open.Pressed)
		{
			_context.Ui.ToggleOnlineTab(Tab);
		}
		if (_rescan.Pressed)
		{
			Scan(false);
		}
		if (_next.Pressed || _previous.Pressed)
		{
			Cycle(_next.Pressed ? 1 : -1);
		}

		if (_loading is { IsCompleted: true } task)
		{
			_loading = null;
			if (_selection != _reading)
			{
				_ = task.Exception;
				StartRead();
				return;
			}
			if (task.Status != TaskStatus.RanToCompletion)
			{
				_ = task.Exception;
				_notice = "invalid";
				SkinDiagnostics.Warn("local render data");
				return;
			}
			_candidate = task.Result;
			_draft = new SkinSyncSettings();
			if (_stored.Edits.TryGetValue(_pick, out var edits))
			{
				try
				{
					_draft = SkinOptionsCodec.Decode(Convert.FromBase64String(edits));
				}
				catch (Exception e) when (e is FormatException or ArgumentException or IOException or InvalidDataException)
				{
					SkinDiagnostics.Warn("local adjustments");
				}
			}
			_accessories = _candidate.Files.TryGetValue("accessories.json", out var json)
				? AccessoryConfigLoader.Parse(Encoding.UTF8.GetString(json)) : [];
			_draft.Accessories = _draft.Accessories.Where(pair => _accessories.Any(a => a.Id == pair.Key))
				.ToDictionary(pair => pair.Key, pair => pair.Value);
			_previewDirty = true;
			if (_commitWhenReady)
			{
				Apply();
			}
		}

		if (_previewDirty && _candidate != null && now >= _previewAt && _pageSeen >= now - 0.2f)
		{
			_previewAt = now + 0.1f;
			_previewDirty = false;
			try
			{
				_preview = SkinPreviewRenderer.Preview(_candidate.Files, _draft) ?? Empty;
			}
			catch (Exception)
			{
				_preview = Empty;
				_notice = "previewError";
				SkinDiagnostics.Warn("preview");
			}
		}
	}

	private void Apply()
	{
		_commitWhenReady = false;
		if (_candidate == null)
		{
			_commitWhenReady = _loading != null;
			return;
		}
		var options = SkinOptionsCodec.Encode(_draft);
		_stored.Active = _candidate.Name;
		_stored.Edits[_candidate.Name] = Convert.ToBase64String(options);
		_current = _candidate;
		Install(_current.Hash, _current.Files);
		_bodies.Display(0, _current.Hash, SkinOptionsCodec.Decode(options));
		_room.Publish(_current.Data, options);
		_notice = _local.TrySet(JsonConvert.SerializeObject(_stored)) ? "applied" : "unsaved";
	}

	private void Original()
	{
		_commitWhenReady = false;
		_current = null;
		_stored.Active = "";
		_bodies.Display(0, null, null);
		_room.Publish([], []);
		_notice = _local.TrySet(JsonConvert.SerializeObject(_stored)) ? "restored" : "unsaved";
	}
}
