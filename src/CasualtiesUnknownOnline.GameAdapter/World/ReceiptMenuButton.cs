using System;
using CasualtiesUnknownOnline.Runtime.Localization;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Owns the temporary label and interactability of the native receipt action.
/// Its persistent listener stays intact. The menu patch consumes a click only
/// while the button offers Watch or the surface barrier holds the receipt.
/// </summary>
internal sealed class ReceiptMenuButton(ILocalizationService localization, ILogger log)
{
	internal bool OffersWatch => _receiptLabel != null;

	internal void Update(PlayerCamera camera, bool offer, bool hold)
	{
		if (camera.endScreen == null || !camera.endScreen.gameObject.activeInHierarchy || (!offer && !hold))
		{
			Restore();
			return;
		}

		if (_heldButton != null && hold)
		{
			return;
		}
		if (_receiptLabel != null && !hold && _receiptLabel.isActiveAndEnabled)
		{
			// Native localization can run after the paper opens. Restore the most recent native caption on exit.
			var caption = localization.T("spectator.receipt_enter");
			if (_receiptLabel.text != _watchCaption)
			{
				_originalLabel = _receiptLabel.text;
			}
			if (_receiptLabel.text != caption)
			{
				_receiptLabel.text = caption;
			}
			_watchCaption = caption;
			return;
		}
		Restore();

		// The pause menu shares a canvas with the receipt and also has a return action.
		foreach (var button in camera.deathStats.GetComponentsInChildren<Button>(includeInactive: false))
		{
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
			{
				var method = button.onClick.GetPersistentMethodName(i);
				if (!string.Equals(method, "ToMainMenu", StringComparison.Ordinal)
					&& !string.Equals(method, "SaveAndExit", StringComparison.Ordinal))
				{
					continue;
				}

				if (hold)
				{
					_heldButton = button;
					_originalInteractable = button.interactable;
					button.interactable = false;
					return;
				}

				var label = button.GetComponentInChildren<TextMeshProUGUI>(includeInactive: false);
				if (label != null) // Unity object — ==
				{
					_receiptLabel = label;
					_originalLabel = label.text;
					_watchCaption = localization.T("spectator.receipt_enter");
					label.text = _watchCaption;
				}

				log.LogInformation("[Spectator] the receipt's {Method} button is labelled for spectator mode.", method);
				return;
			}
		}
	}

	/// <summary>Whether the receipt's menu button was already relabelled for the current death screen.</summary>
	private Button? _heldButton;
	private bool _originalInteractable;
	private TextMeshProUGUI? _receiptLabel;
	private string _originalLabel = string.Empty;
	private string _watchCaption = string.Empty;

	internal void Restore()
	{
		if (_heldButton != null)
		{
			_heldButton.interactable = _originalInteractable;
		}
		_heldButton = null;

		if (_receiptLabel != null)
		{
			_receiptLabel.text = _originalLabel;
		}

		_receiptLabel = null;
	}
}
