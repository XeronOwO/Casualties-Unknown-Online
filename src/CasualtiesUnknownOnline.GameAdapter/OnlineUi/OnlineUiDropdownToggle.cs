using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>Restores the expected click-to-toggle behavior missing from this game's TMP_Dropdown build.</summary>
internal sealed class OnlineUiDropdownToggle : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
	private TMP_Dropdown? _dropdown;
	private bool _wasExpandedOnPointerDown;
	private bool _closeAfterClick;

	internal void Bind(TMP_Dropdown dropdown) => _dropdown = dropdown;

	public void OnPointerDown(PointerEventData eventData)
	{
		if (eventData.button == PointerEventData.InputButton.Left)
		{
			_wasExpandedOnPointerDown = _dropdown != null && _dropdown.IsExpanded;
		}
	}

	public void OnPointerClick(PointerEventData eventData)
	{
		if (eventData.button == PointerEventData.InputButton.Left)
		{
			_closeAfterClick = _wasExpandedOnPointerDown;
		}
	}

	private void LateUpdate()
	{
		if (!_closeAfterClick)
		{
			return;
		}

		_closeAfterClick = false;
		if (_dropdown != null && _dropdown.IsExpanded)
		{
			_dropdown.Hide();
		}
	}
}
