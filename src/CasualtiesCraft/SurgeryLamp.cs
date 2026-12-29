using System;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCraft;

/// <summary>The game's renderer supplies Light2D at runtime. No render pipeline is bundled with the mod.</summary>
internal static class SurgeryLamp
{
	internal static GameObject? Create(Transform table)
	{
		var type = AccessTools.TypeByName("UnityEngine.Rendering.Universal.Light2D");
		if (type == null)
		{
			return null;
		}
		var lamp = new GameObject("OperatingLight");
		lamp.SetActive(false);
		lamp.transform.SetParent(table, false);
		lamp.transform.localPosition = new Vector3(3.5f, 4.5f, 0);
		lamp.transform.localEulerAngles = new Vector3(0, 0, -200);
		var light = lamp.AddComponent(type);
		var kind = type.GetProperty("lightType");
		if (kind != null && kind.PropertyType.IsEnum)
		{
			kind.SetValue(light, Enum.Parse(kind.PropertyType, "Point"));
		}
		Set("color", Color.white);
		Set("intensity", 3f);
		Set("pointLightInnerRadius", 2.5f);
		Set("pointLightOuterRadius", 20f);
		Set("pointLightInnerAngle", 60f);
		Set("pointLightOuterAngle", 90f);
		Set("falloffIntensity", 2f);
		return lamp;

		void Set(string name, object value) => type.GetProperty(name)?.SetValue(light, value);
	}
}
