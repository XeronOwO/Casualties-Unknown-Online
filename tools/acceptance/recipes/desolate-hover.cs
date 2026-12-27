// recipe: desolate-hover
// args: mode=s pack=s preset=s
// serves: desolate-hover
// returns: ok, ready, handled, frame, x, y, resolved, shown, fits, red, original, extra, stable, divider, count, section, lines, trailingRows, expanded, error
//
// Use the actual menu tooltip. Resolve the test language through UITooltip.Start
// without changing a language preference, game file or translation on disk.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var pack = {{s:pack}};
	var preset = {{s:preset}};
	var menu = PreRunScript.instance;
	if (menu == null || WorldGeneration.world != null || !menu.runSettingsScreen.activeInHierarchy || menu.runSettingObjects == null)
		return "{\"ok\":true,\"ready\":false}";
	var key = "preset" + preset + "dsc";
	var tips = menu.runSettingsScreen.GetComponentsInChildren<UITooltip>(true);
	UITooltip target = System.Array.Find<UITooltip>(tips, t => t.localeDesc == key);
	if (target == null) {
		var keys = System.Array.ConvertAll<UITooltip, string>(tips, t => t.localeDesc);
		return Newtonsoft.Json.JsonConvert.SerializeObject(new { ok = false, error = "missing-preset", keys });
	}
	const string slot = "CUO.Acceptance.DesolateHover";
	var domain = System.AppDomain.CurrentDomain;
	var saved = domain.GetData(slot) as object[];
	if (mode == "save" && saved == null) {
		saved = new object[] { target.tipName, target.tipDesc, menu.currentPreset, new System.Collections.Generic.Dictionary<string, object>(menu.runSettings) };
		domain.SetData(slot, saved);
	}
	if (mode == "restore" && saved != null) {
		target.tipName = (string)saved[0];
		target.tipDesc = (string)saved[1];
		menu.runSettings.Clear();
		foreach (var pair in (System.Collections.Generic.Dictionary<string, object>)saved[3]) menu.runSettings.Add(pair.Key, pair.Value);
		menu.currentPreset = (int)saved[2];
		menu.UpdateAllSettingDisplays();
		domain.SetData(slot, null);
		menu.runSettingsScreen.SetActive(false);
		return "{\"ok\":true,\"ready\":false}";
	}
	if (mode == "load" && saved != null && preset == "desolate") {
		var previous = Locale.currentLang;
		var previousName = Locale.currentLangName;
		try {
			var json = pack == "EN" || pack == "zh-CN"
				? System.IO.File.ReadAllText(UnityEngine.Application.dataPath + "/Lang/" + pack + ".json")
				: Newtonsoft.Json.JsonConvert.SerializeObject(new { name = "Orchid", other = new System.Collections.Generic.Dictionary<string, string> {
					[target.localeName] = "North", [target.localeDesc] = "<b>Climb</b>\n<color=#88DDEE>Beyond the ridge</color>" } });
			Locale.currentLang = Newtonsoft.Json.JsonConvert.DeserializeObject<Language>(json);
			Locale.currentLangName = pack;
			typeof(UITooltip).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(target, null);
		}
		finally {
			Locale.currentLang = previous;
			Locale.currentLangName = previousName;
		}
	}
	if (mode == "load" || mode == "switch") menu.ApplyPreset(preset);
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var native = target.tipDesc ?? "";
	var expected = native + (preset == "desolate" ? "\n<color=#FF5050>" + locale.T("challenge.desolate") + "</color>" : "");
	var hit = new UnityEngine.EventSystems.RaycastResult { gameObject = target.gameObject };
	var resolvedTip = UIUtil.GetUITooltip(new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> { hit });
	var rect = (RectTransform)target.transform;
	var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
	var dark = GlobalDark.main;
	var text = dark.tooltipDescObj;
	var shown = dark.tooltipRect.gameObject.activeInHierarchy && text.text == expected && dark.tooltipNameObj.text == target.tipName;
	var red = 0;
	var noticeLines = new System.Collections.Generic.HashSet<int>();
	var fits = shown && text.richText && !text.isTextOverflowing;
	if (shown) {
		text.ForceMeshUpdate();
		for (var i = 0; i < text.textInfo.characterCount; i++) {
			var c = text.textInfo.characterInfo[i];
			if (!c.isVisible) continue;
			if (c.index > native.Length && c.color.r == 255 && c.color.g == 80 && c.color.b == 80) { red++; noticeLines.Add(c.lineNumber); }
			var bl = text.rectTransform.TransformPoint(c.bottomLeft);
			var tr = text.rectTransform.TransformPoint(c.topRight);
			fits &= bl.x >= 0 && bl.y >= 0 && tr.x <= Screen.width && tr.y <= Screen.height;
		}
	}
	var stable = menu.currentPreset == RunSettings.presets.IndexOf(RunSettings.GetPreset(preset));
	var count = 0;
	var divider = false;
	var section = "";
	var trailingRows = 0;
	foreach (var row in menu.runSettingObjects) {
		var k = row.associated.name;
		if (!k.StartsWith("cuo", System.StringComparison.Ordinal)) continue;
		if (count == 0) {
			var index = row.transform.GetSiblingIndex();
			var heading = row.transform.parent.GetChild(index - 1).GetChild(0).GetComponent<TMPro.TextMeshProUGUI>();
			section = heading != null ? heading.text : "";
			// The title on screen survives replacing the test language table. Inspect the rendered divider.
			trailingRows = menu.runSettingObjects.Count - menu.runSettingObjects.IndexOf(row);
			divider = trailingRows == 7 && (section == "Extra challenges" || section == "额外挑战");
		}
		count++;
		var value = (bool)menu.runSettings[k];
		stable &= value == (preset == "desolate") && row.transform.GetChild(1).GetComponent<UnityEngine.UI.Toggle>().isOn == value;
	}
	return Newtonsoft.Json.JsonConvert.SerializeObject(new {
		ok = true, ready = !string.IsNullOrEmpty(native), handled = target.localeDesc, frame = Time.frameCount, x = point.x, y = point.y,
		resolved = resolvedTip.Item1 == target.tipName && resolvedTip.Item2 == expected, shown, fits, red,
		original = native.Length, extra = resolvedTip.Item2.Length - native.Length, stable, divider, count, section, lines = noticeLines.Count, trailingRows,
		expanded = dark.tooltipRect.localScale.x >= 0.97f * Screen.height / 1080f
	});
}))()
