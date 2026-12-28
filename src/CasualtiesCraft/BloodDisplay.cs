using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesCraft;

/// <summary>Follow the selected patient and each limb's own air and water emitters.</summary>
internal sealed class BloodDisplay(BloodSession blood)
{
	private readonly List<EmitterPair> _emitters = [];
	private readonly Dictionary<int, bool> _colors = [];
	private Image? _source;
	private Image? _overlay;
	private FilledImagePP? _gauge;

	[HarmonyPatch(typeof(WoundView), nameof(WoundView.UpdateView))]
	private static class HealthPanel
	{
		private static void Postfix(WoundView __instance) => GameBindings.Display?.Draw(__instance);
	}

	[HarmonyPatch(typeof(Limb), "Awake")]
	private static class LimbEmitters
	{
		private static void Postfix(Limb __instance, ParticleSystem ___bleedPart, ParticleSystem ___waterBleedPart)
		{
			GameBindings.Display?._emitters.Add(new EmitterPair(__instance, ___bleedPart, ___waterBleedPart));
		}
	}

	private void Draw(WoundView view)
	{
		var body = view.body;
		var fill = body == null ? 0f : BloodReserve.Gauge(
			blood.DisplayVolume(body.GetInstanceID()), body.bloodScale, body.bloodVolumePercentage);
		if (_source == null || _source != view.bloodFill || _gauge == null || _overlay == null)
		{
			RemoveGauge();
			if (fill <= 0 || view.bloodFill == null)
			{
				return;
			}
			_source = view.bloodFill;
			_overlay = Object.Instantiate(_source, _source.transform.parent, false);
			_overlay.transform.SetSiblingIndex(_source.transform.GetSiblingIndex() + 1);
			_overlay.raycastTarget = false;
			_overlay.color = new Color(0f, 0.4f, 1f, _source.color.a);
			_gauge = _overlay.GetComponent<FilledImagePP>();
		}
		// A newly cloned Image still has the native gauge's value until the
		// first FilledImagePP.Update. Set the same pixel step on this frame.
		if (_gauge.fillAmount != fill || !_overlay.enabled)
		{
			var texture = _overlay.sprite.texture;
			var steps = _overlay.fillMethod == Image.FillMethod.Vertical ? texture.height : texture.width;
			_overlay.fillAmount = Mathf.Round(fill * steps) / steps;
			_gauge.fillAmount = fill;
		}
		_overlay.enabled = fill > 0f && _source.enabled;
	}

	internal void Update()
	{
		_colors.Clear();
		var active = blood.HasBlueBlood();
		for (var index = _emitters.Count - 1; index >= 0; index--)
		{
			var pair = _emitters[index];
			if (pair.Limb == null)
			{
				_emitters.RemoveAt(index);
				continue;
			}
			var blue = false;
			if (active && pair.Limb.body != null)
			{
				var id = pair.Limb.body.GetInstanceID();
				if (!_colors.TryGetValue(id, out blue))
				{
					blue = BloodReserve.IsBlue(blood.DisplayVolume(id));
					_colors.Add(id, blue);
				}
			}
			pair.SetBlue(blue);
		}
	}

	internal void Clear()
	{
		foreach (var pair in _emitters)
		{
			pair.SetBlue(false);
		}
		_emitters.Clear();
		RemoveGauge();
	}

	private void RemoveGauge()
	{
		if (_overlay != null)
		{
			Object.Destroy(_overlay.gameObject);
		}
		_overlay = null;
		_gauge = null;
		_source = null;
	}

	private sealed class EmitterPair(Limb limb, ParticleSystem air, ParticleSystem water)
	{
		internal Limb Limb { get; } = limb;
		private ParticleSystem.MinMaxGradient _air;
		private ParticleSystem.MinMaxGradient _water;
		private bool _blue;

		internal void SetBlue(bool blue)
		{
			if (_blue == blue)
			{
				return;
			}
			_blue = blue;
			Set(air, ref _air);
			Set(water, ref _water);

			void Set(ParticleSystem particles, ref ParticleSystem.MinMaxGradient original)
			{
				if (particles == null)
				{
					return;
				}
				var main = particles.main;
				if (blue)
				{
					original = main.startColor;
					main.startColor = new ParticleSystem.MinMaxGradient(
						new Color(0.3f, 0.8f, 1f), new Color(0.3f, 0.5f, 1f));
				}
				else
				{
					main.startColor = original;
				}
			}
		}
	}
}
