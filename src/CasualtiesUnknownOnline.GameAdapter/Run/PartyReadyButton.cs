using System;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The native button owns the action and count. Its hover surface owns the names.</summary>
internal sealed class PartyReadyButton
{
	private const int PageSize = 8;
	private readonly Button _button;
	private readonly TMP_Text _caption;
	private readonly string _original;
	private readonly UITooltip _tip;
	private readonly bool _added;
	private readonly (bool Skip, string Title, string Description) _previous;
	private int _revision = -1;
	private string? _language;
	private bool _waiting;
	private bool _ready;
	private string[] _missing = [];
	private int _page;
	private string _label = "";
	private readonly Vector3[] _corners = new Vector3[4];
	private Image? _backdrop;

	internal PartyReadyButton(Button button, TMP_Text caption)
	{
		_button = button;
		_caption = caption;
		_original = caption.text;
		_tip = button.GetComponent<UITooltip>();
		_added = _tip == null;
		if (_tip == null)
		{
			_tip = button.gameObject.AddComponent<UITooltip>();
		}
		_previous = (_tip.skipLocale, _tip.tipName, _tip.tipDesc);
		_tip.skipLocale = true;
		Canvas.preWillRenderCanvases += BeforeRender;
	}

	internal bool Visible => _button != null && _button.gameObject.activeInHierarchy;

	// Native labels may initialize when the page first becomes visible, after
	// the roster arrived. The bottom-edge tooltip also needs room above Start.
	private void BeforeRender()
	{
		if (Visible && _caption != null && _label.Length > 0 && _caption.text != _label)
		{
			_caption.text = _label;
		}

		var dark = GlobalDark.main;
		if (!Visible || _tip == null || dark == null || string.IsNullOrEmpty(_tip.tipName) || !dark.tooltipRect.gameObject.activeInHierarchy
			|| dark.tooltipNameObj.text != _tip.tipName || dark.tooltipDescObj.text != _tip.tipDesc)
		{
			if (_backdrop != null)
			{
				_backdrop.enabled = false;
			}
			return;
		}

		((RectTransform)_button.transform).GetWorldCorners(_corners);
		var above = _corners[1].y + Screen.height * .012f;
		dark.hoverDescriptionBackground.GetWorldCorners(_corners);
		var bottom = dark.tooltipRect.InverseTransformPoint(_corners[0]);
		var right = dark.tooltipRect.InverseTransformPoint(_corners[2]).x;
		var lift = above - _corners[0].y;
		dark.hoverNameBackground.GetWorldCorners(_corners);
		var top = dark.tooltipRect.InverseTransformPoint(_corners[2]);
		lift = Mathf.Min(lift, Screen.height - _corners[1].y);
		if (lift > 0f)
		{
			dark.tooltipRect.position += Vector3.up * lift;
		}

		// Native tooltip backgrounds hug the glyphs. On longer lists the
		// biography behind the rows otherwise reads as part of a nickname.
		if (_backdrop == null)
		{
			_backdrop = new GameObject("CUO Ready List", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			_backdrop.raycastTarget = false;
			_backdrop.color = Color.black;
			_backdrop.rectTransform.SetParent(dark.tooltipRect, false);
			_backdrop.rectTransform.SetAsFirstSibling();
			_backdrop.rectTransform.pivot = Vector2.zero;
		}

		_backdrop.enabled = true;
		_backdrop.rectTransform.localPosition = new Vector3(bottom.x - 10, bottom.y - 6);
		_backdrop.rectTransform.sizeDelta = new Vector2(Mathf.Max(right, top.x) - bottom.x + 20, top.y - bottom.y + 12);
	}

	internal void Restore()
	{
		Canvas.preWillRenderCanvases -= BeforeRender;
		if (_backdrop != null)
		{
			_backdrop.enabled = false;
			Object.Destroy(_backdrop.gameObject);
		}
		if (_caption != null)
		{
			_caption.text = _original;
		}
		if (_tip != null)
		{
			if (_added)
			{
				Object.Destroy(_tip);
			}
			else
			{
				(_tip.skipLocale, _tip.tipName, _tip.tipDesc) = _previous;
			}
		}
	}

	internal void Refresh(ISessionControl session, PartyReadiness party, ILocalizationService text, bool ready)
	{
		var host = session.Role == SessionRole.Host;
		var changed = _revision != party.Revision || _language != text.Language || _waiting != party.Waiting || _ready != ready;
		if (changed)
		{
			_revision = party.Revision;
			_language = text.Language;
			_waiting = party.Waiting;
			_ready = ready;
			var action = host ? party.Waiting ? text.T("character.cancel") : text.T("character.start")
				: ready ? text.T("character.wait") : text.T("character.confirm");
			_label = party.Total == 0 || (host && party.Total == 1)
				? (host ? _original : action)
				: $"{action} ({party.Confirmed}/{party.Total})";
			_caption.text = _label;
			if (party.Total < 2)
			{
				_tip.tipName = host ? _previous.Title : "";
				_tip.tipDesc = host ? _previous.Description : "";
				_missing = [];
				return;
			}

			_missing = MissingNames(party, session.LocalSteamId, host ? session.LocalSteamId : session.HostSteamId, text);
			_tip.tipName = text.T(_missing.Length == 0 ? "character.everyone" : "character.remaining");
			_page = 0;
		}

		var pages = (_missing.Length + PageSize - 1) / PageSize;
		if (pages > 1)
		{
			var hovered = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_button.transform, Input.mousePosition);
			var page = hovered ? Mathf.Clamp(_page - Math.Sign(Input.mouseScrollDelta.y), 0, pages - 1) : 0;
			changed |= page != _page;
			_page = page;
		}
		if (changed)
		{
			var names = string.Join("\n", _missing.Skip(_page * PageSize).Take(PageSize));
			_tip.tipDesc = names.Length == 0 ? "" : $"<color=#E2E2E2>{names}</color>";
			if (pages > 1)
			{
				_tip.tipDesc += "\n" + text.Format("character.more", _page + 1, pages);
			}
		}
	}

	internal static string[] MissingNames(PartyReadiness party, ulong local, ulong host, ILocalizationService text)
	{
		var rows = party.Members.Select((row, index) => (Row: row, Seat: index + 1,
			Name: DisplayName(row.Name, text.T("character.member")))).ToArray();
		return rows.Where(x => x.Row.Character == 0).Select(x =>
		{
			var name = rows.Count(r => r.Name == x.Name) > 1 ? $"{x.Name} #{x.Seat}" : x.Name;
			if (x.Row.Player == local)
			{
				return $"{name} ({text.T("character.you")})";
			}
			return x.Row.Player == host ? $"{name} ({text.T("character.host")})" : name;
		}).ToArray();
	}

	internal static string DisplayName(string name, string fallback)
	{
		var plain = new string(name.Where(c => !char.IsControl(c) && c is not '\u2028' and not '\u2029')
			.ToArray()).Trim().Replace('<', '＜').Replace('>', '＞');
		if (plain.Length == 0)
		{
			return fallback;
		}
		var letters = StringInfo.ParseCombiningCharacters(plain);
		return letters.Length <= 24 ? plain : plain.Substring(0, letters[16]) + "…" + plain.Substring(letters[letters.Length - 7]);
	}
}
