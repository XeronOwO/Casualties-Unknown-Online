// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SkinSyncMod;

/// <summary>驱动区块点光源的强度呼吸与双色渐变动画。</summary>
public class ZoneLightAnimator : MonoBehaviour
{
	public Light2D Light;
	public Color BaseColor;
	public Color SecondColor;
	public bool UseColorGradient;
	public bool Breathing;
	public float BaseIntensity;
	public float BreathSpeed;
	public float BreathAmplitude;

	private float _t;

	private void Update()
	{
		if (Light == null)
		{
			return;
		}

		_t += Time.deltaTime;
		if (Breathing)
		{
			var phase = Mathf.Sin(_t * BreathSpeed * Mathf.PI * 2f);
			Light.intensity = Mathf.Max(0f, BaseIntensity * (1f + phase * BreathAmplitude));
		}
		if (UseColorGradient)
		{
			var k = (Mathf.Sin(_t * BreathSpeed * Mathf.PI) + 1f) * 0.5f;
			Light.color = Color.Lerp(BaseColor, SecondColor, k);
		}
	}
}
