// recipe: craft-artwork
// args: none
// serves: craft-artwork-scale
// returns: ok, icons, sprites
// Read the actual layout, including hidden side effects. Use the unrotated sprite
// and world scale so a tilted bow does not look shorter in the measurement.
((System.Func<string>)(() => {
	var icons = new System.Collections.Generic.List<object>();
	foreach (var effect in UnityEngine.Object.FindObjectsOfType<Moodle>()) {
		var frame = effect.GetComponent<UnityEngine.UI.Image>();
		var child = effect.transform.Find("MoodleInside");
		var image = child == null ? null : child.GetComponent<UnityEngine.UI.Image>();
		if (!frame || !image || !image.sprite) continue;
		var size = image.rectTransform.rect.size;
		var parent = frame.rectTransform.rect.size;
		icons.Add(new {effect.type, shown=image.enabled, icon=image.sprite.name, ppu=image.sprite.pixelsPerUnit,
			width=size.x, height=size.y, frameWidth=parent.x, frameHeight=parent.y,
			sourceWidth=image.sprite.rect.width, sourceHeight=image.sprite.rect.height});
	}
	var sprites = new System.Collections.Generic.List<object>();
	foreach (var item in UnityEngine.Resources.FindObjectsOfTypeAll<Item>()) {
		if (item == null || (item.id != "bandage" && item.id != "plasmacutter" && !item.GetComponent("CustomItemVisualState"))) continue;
		var art = item.GetComponent<UnityEngine.SpriteRenderer>();
		if (!art || !art.sprite) continue;
		var sprite = art.sprite;
		var scale = art.transform.lossyScale;
		var carrier = item.GetComponentInParent<Body>();
		var holder = !item.gameObject.activeInHierarchy ? "inactive" : !carrier ? "world" :
			carrier == PlayerCamera.main.body ? "local" : "peer";
		sprites.Add(new {item.id, holder, shown=art.enabled, art=sprite.name, ppu=sprite.pixelsPerUnit,
			width=sprite.rect.width, height=sprite.rect.height,
			unitsX=sprite.bounds.size.x*UnityEngine.Mathf.Abs(scale.x),
			unitsY=sprite.bounds.size.y*UnityEngine.Mathf.Abs(scale.y)});
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,icons,sprites});
}))()
