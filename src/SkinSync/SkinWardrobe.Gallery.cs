using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Abstractions;

namespace SkinSyncMod;

internal sealed partial class SkinWardrobe
{
	private readonly Dictionary<string, SkinPicture> _thumbnails = new(StringComparer.Ordinal);
	private readonly Queue<string> _requests = new();
	private Task<Selection>? _thumbnailRead;
	private int _scan;
	private int _readingScan;
	private string _thumbnailName = "";

	private void ResetGallery()
	{
		_page = Page.Gallery;
		_scan++;
		_requests.Clear();
		_thumbnails.Clear();
	}

	private void DrawGallery(IModUiLayout ui)
	{
		ui.Row(row =>
		{
			row.Label(Caption("active", _current?.Name ?? Caption("original")));
			row.Button("scan", Caption("rescan"), () => Scan(false));
			row.Button("restore", Caption("restore"), Original);
		});
		if (_notice.Length > 0 && _notice != "applied")
		{
			ui.Label(Caption(_notice));
		}
		if (_names.Length == 0)
		{
			ui.Label(Caption("empty"));
			return;
		}
		ui.Label(Caption("browse"));
		for (var first = 0; first < _names.Length; first += 4)
		{
			ui.Row(row =>
			{
				for (var i = first; i < Math.Min(first + 4, _names.Length); i++)
				{
					DrawThumbnail(row, i);
				}
			});
		}
		if (room.Pending > 0 || room.Rejected > 0)
		{
			ui.Label(Caption("progress", room.Pending, room.Rejected));
		}
	}

	private void DrawThumbnail(IModUiLayout row, int index)
	{
		var name = _names[index];
		var wearing = name == _current?.Name;
		_thumbnails.TryGetValue(name, out var image);
		var title = wearing ? Caption("worn", name) : image == SkinPicture.Empty ? Caption("unavailable", name) : name;
		row.PreviewButton($"skin.{_scan}.{index}", title, image?.Pixels, image?.Edge ?? 100, wearing, () =>
		{
			_requests.Clear();
			_page = Page.Preview;
			Select(name, false);
		}, () =>
		{
			if (_page == Page.Gallery && !_requests.Contains(name)
				&& (_thumbnailRead == null || _readingScan != _scan || _thumbnailName != name))
			{
				_requests.Enqueue(name);
			}
		});
	}

	private void ReturnToGallery()
	{
		var notice = _notice;
		_page = Page.Gallery;
		Select("", false);

		if (notice == "unsaved")
		{
			_notice = notice;
		}
	}

	private void PumpGallery()
	{
		if (_thumbnailRead == null)
		{
			if (_requests.Count == 0)
			{
				return;
			}
			var name = _requests.Dequeue();
			var dir = _paths[name];
			var parts = RenderNames.Create();
			_thumbnailRead = Task.Run(() => new Selection(name, SkinLibrary.Read(dir, parts)));
			_thumbnailName = name;
			_readingScan = _scan;
			return;
		}
		if (!_thumbnailRead.IsCompleted)
		{
			return;
		}

		var read = _thumbnailRead;
		_thumbnailRead = null;
		if (_readingScan != _scan)
		{
			_ = read.Exception;
			return;
		}
		var picture = SkinPicture.Empty;
		try
		{
			var item = read.GetAwaiter().GetResult();
			picture = SkinPicture.Render(item.Files, SavedOptions(item.Name));
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("thumbnail");
		}
		if (_thumbnails.Count >= 96)
		{
			_thumbnails.Remove(_thumbnails.Keys.First());
		}
		_thumbnails[_thumbnailName] = picture;
	}
}
