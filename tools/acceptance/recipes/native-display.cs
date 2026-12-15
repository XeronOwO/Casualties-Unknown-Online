// recipe: native-display
// args: none
// serves: console-completion
// returns: ok, forced, font, scrolled, pages, draft, hand, angle, blade, grasp, error
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var game = MinigameBase.main;
	var editor = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession));
	if (camera == null || camera.body == null || game == null || game.currentMinigame != null || ScrollableText.textExists || !editor.IsOpen)
		return "{\"ok\":false,\"error\":\"native-display-busy\"}";
	var draft = editor.Input;
	var caret = editor.Cursor;
	var body = camera.body;
	var slot = body.handSlot;
	var hand = game.handTransform;
	var image = hand.GetComponent<UnityEngine.UI.Image>();
	var sprite = image.sprite;
	var color = image.color;
	var rotation = hand.localRotation;
	var scale = hand.localScale;
	var anchor = hand.anchoredPosition;
	var velocity = game.handVelocity;
	var clicking = game.handClicking;
	var started = game.handStartedClicking;
	var stopped = game.handStoppedClicking;
	var language = Locale.currentLang;
	var languageName = Locale.currentLangName;
	var font = UnityEngine.Resources.Load<UnityEngine.GameObject>("Special/VolumeWarning").GetComponent<TMPro.TextMeshProUGUI>().font;
	var alternate = UnityEngine.Object.Instantiate(font);
	try {
		body.handSlot = 1;
		game.currentMinigame = new AmputationMinigame(body.limbs[4]);
		game.handVelocity = UnityEngine.Vector2.zero;
		game.UpdateHandVisuals();
		var angle = hand.eulerAngles.z;
		var blade = hand.localScale.x;
		var bladeSprite = image.sprite == game.handSprites[13];
		game.currentMinigame = new ProsthesisRepairMinigame(body.limbs[4], 1);
		game.UpdateHandSprite();
		var grasp = hand.localScale.x;
		game.currentMinigame = null;
		Locale.currentLang = Newtonsoft.Json.JsonConvert.DeserializeObject<Language>(System.IO.File.ReadAllText(UnityEngine.Application.dataPath + "/Lang/zh-CN.json"));
		Locale.currentLangName = "zh-CN";
		Locale.currentLang.forceUnifont = true;
		ScrollableText.CreateText(Locale.GetItem("canvas") + "<>" + Locale.GetItem("duffelbag"), false, null, alternate);
		var scroll = UnityEngine.Object.FindObjectOfType<ScrollableText>();
		if (scroll == null || scroll.text == null) return "{\"ok\":false,\"error\":\"no-native-text\"}";
		var text = scroll.text;
		var ignored = text.font != alternate;
		var force = text.GetComponent<UnifontForce>();
		if (force != null) typeof(UnifontForce).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(force, null);
		var forced = ignored && text.font == font;
		var rect = text.rectTransform;
		var size = rect.sizeDelta.y;
		var y = rect.position.y;
		scroll.ScrollDown();
		var scrolled = UnityEngine.Mathf.Abs(rect.sizeDelta.y - size - 200f) < 0.01f && UnityEngine.Mathf.Abs(rect.position.y - y - 100f) < 0.01f;
		var first = !ScrollableText.onLastPanel;
		scroll.Skip();
		scroll.Skip();
		var pages = first && ScrollableText.onLastPanel;
		ScrollableText.ForceClose();
		var preserved = !ScrollableText.textExists && editor.IsOpen && draft == editor.Input && caret == editor.Cursor;
		var correct = bladeSprite && blade == 1f && grasp == -1f && UnityEngine.Mathf.Abs(angle - 100f) < 0.01f;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = correct && pages && scrolled && forced && preserved,
			forced, ignored, component = force != null, font = font.name, scrolled, pages, draft = preserved, hand = bladeSprite, angle, blade, grasp });
	} finally {
		if (ScrollableText.textExists) ScrollableText.ForceClose();
		UnityEngine.Object.Destroy(alternate);
		Locale.currentLang = language;
		Locale.currentLangName = languageName;
		game.currentMinigame = null;
		body.handSlot = slot;
		hand.localScale = scale;
		hand.localRotation = rotation;
		hand.anchoredPosition = anchor;
		image.sprite = sprite;
		image.color = color;
		game.handVelocity = velocity;
		game.handClicking = clicking;
		game.handStartedClicking = started;
		game.handStoppedClicking = stopped;
	}
}))()
