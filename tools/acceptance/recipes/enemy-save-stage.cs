// recipe: enemy-save-stage
// args: none
// serves: save-continue-reentry
// returns: ok, survivor, killed, error
//
// Use two bound generated animals away from the players. Native damage removes
// one, and a new animal spawned nearby must keep its own runtime ID across Continue.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
		System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("EnemySync", flags).GetValue(domains);
	var idOf = sync.GetType().GetMethod("TryGetHostEnemyId", flags);
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-host-body\"}"; }
	BuildingEntity survivor = null;
	BuildingEntity killed = null;
	var survivorId = "";
	var killedId = "";
	var animals = UnityEngine.Object.FindObjectsOfType<BuildingEntity>();
	foreach (var animal in animals) {
		if (!animal.animal || animal.id != "shadecrawler" || animal.health < 60f ||
			UnityEngine.Vector2.Distance(animal.transform.position, body.transform.position) < 45f ||
			animal.GetComponent("CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation") != null) { continue; }
		var call = new object[] { animal, null };
		if (!(bool)idOf.Invoke(sync, call)) { continue; }
		if (survivor == null) {
			survivor = animal;
			survivorId = call[1].ToString();
		} else if (UnityEngine.Vector2.Distance(animal.transform.position, survivor.transform.position) > 70f) {
			killed = animal;
			killedId = call[1].ToString();
			break;
		}
	}
	if (killed == null) { return "{\"ok\":false,\"error\":\"two-generated-animals-required\"}"; }
	var spawned = Utils.Create("shadecrawler", survivor.transform.position, 0f).GetComponent<BuildingEntity>();
	if (spawned == null || !spawned.animal) { return "{\"ok\":false,\"error\":\"runtime-animal-required\"}"; }
	survivor.health = 41.25f;
	spawned.health = 37.125f;
	killed.health = 0f;
	return "{\"ok\":true,\"survivor\":\"" + survivorId + "\",\"killed\":\"" + killedId + "\"}";
}))()
