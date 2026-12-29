using System;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class VoiceHud : IDisposable
{
	private RectTransform? _frame;
	private TextMeshProUGUI? _label;

	internal void Show(string message)
	{
		if (message.Length == 0)
		{
			if (_frame != null && _frame.gameObject.activeSelf)
			{
				_frame.gameObject.SetActive(false);
			}
			return;
		}
		if (_frame == null || _label == null)
		{
			var parent = OnlineUiNativeSurfaceHost.FindMainCanvasTransform();
			if (parent == null)
			{
				return;
			}
			OnlineUiControlFactory.ReadRowTemplate(parent, out var typography, out var sprite, out var type, out var pixels);
			_frame = OnlineUiSurfaceParts.CreateRect("CUO Voice", parent, typeof(Image), typeof(CanvasGroup));
			_frame.anchorMin = _frame.anchorMax = _frame.pivot = new Vector2(0.5f, 1);
			_frame.anchoredPosition = new Vector2(0, -8);
			_frame.GetComponent<CanvasGroup>().blocksRaycasts = false;
			_frame.GetComponent<Image>().raycastTarget = false;
			OnlineUiControlFactory.MakeFrame(_frame.gameObject, sprite, type, pixels,
				OnlineUiControlFactory.Gray(OnlineUiWindowLayout.SettingShade));
			_label = OnlineUiSurfaceParts.CreateLabel("Microphone", _frame, typography, OnlineUiTextStyle.Default);
			_label.alignment = TextAlignmentOptions.Center;
			_label.raycastTarget = false;
			_label.richText = false;
			OnlineUiSurfaceParts.Stretch(_label.rectTransform, 10, 10, 4, 4);
		}
		if (!_frame.gameObject.activeSelf)
		{
			_frame.gameObject.SetActive(true);
		}
		if (_label.text != message)
		{
			_label.text = message;
			var size = _label.GetPreferredValues(message, 370f, Mathf.Infinity);
			_frame.sizeDelta = new Vector2(Mathf.Ceil(size.x) + 24, Mathf.Ceil(size.y) + 10);
		}
	}

	public void Dispose()
	{
		if (_frame != null)
		{
			Object.Destroy(_frame.gameObject);
		}
	}
}
