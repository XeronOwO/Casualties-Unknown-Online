// recipe: native-slots
// args: none
// Compare the native directory in each client's own filesystem view. Never parse or modify a save.
((System.Func<string>)(() => {
	var files = System.IO.Directory.GetFiles(UnityEngine.Application.persistentDataPath, "*.sv");
	System.Array.Sort(files, System.StringComparer.Ordinal);
	var slots = new System.Collections.Generic.List<string>();
	using (var sha = System.Security.Cryptography.SHA256.Create()) {
		foreach (var path in files) {
			var name = System.Text.Encoding.UTF8.GetBytes(System.IO.Path.GetFileName(path));
			var fingerprint = System.Convert.ToBase64String(sha.ComputeHash(name));
			using (var input = System.IO.File.OpenRead(path)) {
				slots.Add(fingerprint + ":" + System.Convert.ToBase64String(sha.ComputeHash(input)));
			}
		}
	}
	var menu = PreRunScript.instance;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, slots, atMenu = menu != null,
		nativeRows = menu == null ? 0 : menu.saveContent.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length,
		nativeFileSelected = !string.IsNullOrEmpty(SaveSystem.runToLoad) });
}))()
