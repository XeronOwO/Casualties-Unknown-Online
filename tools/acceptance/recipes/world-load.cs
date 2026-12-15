// recipe: world-load
// args: none
// returns: ok, frame, time, managedBytes, collections, objects, buildings, items, bodies
// serves: layer-arrival
// Sample before allocating the census arrays. Include inactive display bodies in the count.
((System.Func<string>)(() => {
	var frame = UnityEngine.Time.frameCount;
	var time = UnityEngine.Time.unscaledTime;
	var managedBytes = System.GC.GetTotalMemory(false);
	var collections = System.GC.CollectionCount(0);
	var objects = UnityEngine.Object.FindObjectsOfType<UnityEngine.GameObject>(true).Length;
	var buildings = UnityEngine.Object.FindObjectsOfType<BuildingEntity>(true).Length;
	var items = UnityEngine.Object.FindObjectsOfType<Item>(true).Length;
	var bodies = UnityEngine.Object.FindObjectsOfType<Body>(true).Length;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, frame, time, managedBytes, collections, objects, buildings, items, bodies });
}))()
