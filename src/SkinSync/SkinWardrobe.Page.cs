using System;
using System.IO;
using System.Linq;
using System.Text;
using CasualtiesUnknownOnline.Abstractions;
using Newtonsoft.Json;
using UnityEngine;

namespace SkinSyncMod;

internal sealed partial class SkinWardrobe
{
	private IModKeybind _open = null!, _next = null!, _previous = null!, _rescan = null!;
	private IModSetting<bool> _vanillaSelf = null!, _vanillaPeers = null!, _hideGear = null!, _requireGear = null!, _blood = null!;
	private float _pageSeen = -1f;
	private enum Page { Gallery, Preview, Accessories, Tail }
	private Page _page;

	private string Caption(string key, params object?[] args) => context.Localisation.Format("skin_sync." + key, args);

	internal bool MatchGear => _requireGear.Value;
	internal bool HideGear => _hideGear.Value;
	internal bool OriginalSelf => _vanillaSelf.Value;
	internal bool OriginalPeers => _vanillaPeers.Value;
	internal bool UseBlood => _blood.Value;

	internal void BindPage()
	{
		foreach (var language in new[] { "en", "zh" })
		{
			using var text = new StreamReader(typeof(SkinMod).Assembly.GetManifestResourceStream(language + ".json")!, Encoding.UTF8);
			if (!context.Localisation.RegisterCatalog(language, text.ReadToEnd()))
			{
				throw new InvalidOperationException("Cannot register the Skin Sync language catalogue.");
			}
		}
		var cfg = context.Configuration;
		_open = cfg.Keybind("Open", "F10", () => Caption("open"));
		_rescan = cfg.Keybind("Rescan", "F8", () => Caption("rescan"));
		_next = cfg.Keybind("Next", "None", () => Caption("next"));
		_previous = cfg.Keybind("Previous", "None", () => Caption("previous"));
		_vanillaSelf = cfg.Toggle("OriginalSelf", false, () => Caption("self"), () => Caption("localOnly"));
		_vanillaPeers = cfg.Toggle("OriginalPeers", false, () => Caption("others"), () => Caption("localOnly"));
		_hideGear = cfg.Toggle("HideOwnWearables", false, () => Caption("gear"), () => Caption("gearHint"));
		_requireGear = cfg.Toggle("MatchEquipment", true, () => Caption("match"), () => Caption("matchHint"));
		_blood = cfg.Toggle("CustomBlood", false, () => Caption("blood"));
		_local = cfg.Custom("Wardrobe", "{}", value => value.Length <= 262144,
			(ui, _) => ui.Label(Caption("editInTab")), () => Caption("active", _current?.Name ?? Caption("original")));
		try
		{
			_stored = JsonConvert.DeserializeObject<Stored>(_local.Value) ?? new Stored();
			_stored.Active ??= "";
			_stored.Edits ??= [];
		}
		catch (JsonException)
		{
			SkinDiagnostics.Warn("local preferences");
		}
		if (!context.Ui.RegisterOnlineTab(Tab, "skin_sync.title", Draw))
		{
			throw new InvalidOperationException("Cannot register the Skin Sync page.");
		}
	}

	private void Draw(IModUiLayout ui)
	{
		_pageSeen = Time.realtimeSinceStartup;
		ui.ScrollPage(_page.ToString());
		switch (_page)
		{
			case Page.Gallery:
				DrawGallery(ui);
				break;
			case Page.Preview:
				DrawPreview(ui);
				break;
			case Page.Accessories:
				DrawEditorHeader(ui, "accessories");
				DrawAccessories(ui);
				break;
			case Page.Tail:
				DrawEditorHeader(ui, "tail");
				DrawTail(ui);
				break;
		}
	}

	private void DrawPreview(IModUiLayout ui)
	{
		ui.Row(row =>
		{
			row.Button("back", Caption("gallery"), ReturnToGallery);
			row.Label(Caption("preview", _pick));
		});
		if (_candidate == null)
		{
			ui.Label(Caption(_loading != null ? "loading" : "invalid"));
			return;
		}
		ui.Row(row =>
		{
			row.Preview(_preview.Pixels, _preview.Edge);
			row.Label(Caption(_notice.Length != 0 ? _notice : "sharing"));
		});
		ui.Row(row =>
		{
			row.Button("apply", Caption("apply"), Apply);
			row.Button("accessories", Caption("accessories"), () => _page = Page.Accessories);
			row.Button("tail", Caption("tail"), () => _page = Page.Tail);
		});
		ui.Label(Caption("privacy"));
	}

	private void DrawEditorHeader(IModUiLayout ui, string title)
	{
		ui.Row(row =>
		{
			row.Button("preview", Caption("back"), () => _page = Page.Preview);
			row.Label(Caption(title) + "   " + _pick);
		});
		if (_page == Page.Accessories)
		{
			ui.Row(row =>
			{
				row.Preview(_preview.Pixels, _preview.Edge);
				row.Label(Caption("editHint"));
			});
		}
		else
		{
			ui.Label(Caption("tailHint"));
		}
	}

	private void Changed()
	{
		_notice = "";
		_previewDirty = true;
	}

	private void DrawAccessories(IModUiLayout ui)
	{
		if (_accessories.Count == 0)
		{
			ui.Label(Caption("noAccessories"));
			return;
		}
		ui.Dropdown("accessory", Caption("piece"), _accessories.Select(a => a.Id).ToArray(), _accessory, i => _accessory = i);
		var entry = _accessories[_accessory];
		var id = entry.Id;
		var options = _draft.GetAccessoryOverride(_pick, id) ?? new SkinSyncSettings.AccessoryOverride
		{
			Enabled = entry.Enabled,
			OffX = Math.Clamp(entry.OffX, -1024, 1024),
			OffY = Math.Clamp(entry.OffY, -1024, 1024),
			Rotation = Math.Clamp(entry.Rotation, -360, 360),
			ZOrder = Math.Clamp(entry.ZOrder, -128, 128),
		};
		ui.Row(row =>
		{
			row.Toggle("show", Caption("show"), options.Enabled!.Value, v => { options.Enabled = v; Edit(); });
			row.Button("reset", Caption("reset"), () => { _draft.Accessories.Remove(id); Changed(); });
		});
		ui.Slider("x", Caption("x"), options.OffX!.Value, -1024, 1024, v => { options.OffX = (int)Math.Round(v); Edit(); });
		ui.Slider("y", Caption("y"), options.OffY!.Value, -1024, 1024, v => { options.OffY = (int)Math.Round(v); Edit(); });
		ui.Slider("rotation", Caption("rotation"), options.Rotation!.Value, -360, 360, v => { options.Rotation = v; Edit(); });
		ui.Slider("order", Caption("order"), options.ZOrder!.Value, -128, 128, v => { options.ZOrder = (int)Math.Round(v); Edit(); });

		void Edit()
		{
			_draft.Accessories[id] = options;
			Changed();
		}
	}

	private void DrawTail(IModUiLayout ui)
	{
		var tail = _draft.Tail;
		ui.Row(row =>
		{
			row.Toggle("enabled", Caption("motion"), tail.Enabled, v => { _draft.Tail.Enabled = v; Changed(); });
			row.Toggle("guard", Caption("guard"), tail.FrontGuard, v => { _draft.Tail.FrontGuard = v; Changed(); });
			row.Button("defaults", Caption("reset"), () => { _draft.Tail = TailDeformConfig.Defaults; Changed(); });
		});
		Slider("segments", tail.Segments, 2, 32, v => _draft.Tail.Segments = (int)Math.Round(v));
		Slider("iterations", tail.ConstraintIters, 1, 16, v => _draft.Tail.ConstraintIters = (int)Math.Round(v));
		Slider("damping", tail.Damping, 0, 1, v => _draft.Tail.Damping = v);
		Slider("speedDamping", tail.SpeedDamping, 0, 1, v => _draft.Tail.SpeedDamping = v);
		Slider("stiffness", tail.Stiffness, 0, 2, v => _draft.Tail.Stiffness = v);
		Slider("gravityX", tail.GravityX, -10, 10, v => _draft.Tail.GravityX = v);
		Slider("gravityY", tail.GravityY, -10, 10, v => _draft.Tail.GravityY = v);
		Slider("wind", tail.WindFreq, 0, 10, v => _draft.Tail.WindFreq = v);
		Slider("windAmp", tail.WindAmp, 0, 1, v => _draft.Tail.WindAmp = v);
		Slider("disturb", tail.SpeedDisturb, 0, 1, v => _draft.Tail.SpeedDisturb = v);
		Slider("bend", tail.MaxBendDeg, 0, 180, v => _draft.Tail.MaxBendDeg = v);
		Slider("follow", tail.AnchorFollow, 0, 1, v => _draft.Tail.AnchorFollow = v);
		Slider("smooth", tail.Smoothness, 0, 1, v => _draft.Tail.Smoothness = v);
		Slider("margin", tail.FrontGuardMargin, 0, 1, v => _draft.Tail.FrontGuardMargin = v);
		Slider("step", tail.MaxStep, 0.001f, 1, v => _draft.Tail.MaxStep = v);
		Slider("dt", tail.MaxFixedDt, 0.005f, 0.05f, v => _draft.Tail.MaxFixedDt = v);

		void Slider(string key, float value, float min, float max, Action<float> set) =>
			ui.Slider(key, Caption(key), value, min, max, v => { set(v); _notice = ""; });
	}
}
