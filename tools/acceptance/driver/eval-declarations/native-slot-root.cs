// eval declaration: native-slot-root
// declares: AcceptanceNativeSlotRoot
// serves: native-slots
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text.Json;
using HarmonyLib;

public static class AcceptanceNativeSlotRoot
{
	static Harmony hooks;
	static string root;
	static int installed, visits;

	public static string IsolatedDirectory() {
		visits++;
		return root;
	}

	// Only the two native .sv methods see this path. Settings and CUO archives retain their own roots.
	public static IEnumerable<CodeInstruction> Route(IEnumerable<CodeInstruction> instructions) {
		var data = AccessTools.PropertyGetter(typeof(UnityEngine.Application), "persistentDataPath");
		var replacement = typeof(AcceptanceNativeSlotRoot).GetMethod("IsolatedDirectory");
		int sites = 0;
		foreach (var op in instructions) {
			if (op.Calls(data)) {
				op.opcode = OpCodes.Call;
				op.operand = replacement;
				sites++;
			}
			yield return op;
		}
		if (sites == 0) throw new InvalidOperationException("no native slot directory read");
		installed++;
	}

	public static string Run(string mode) {
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			return "{\"ok\":true,\"hashes\":[]}";
		}
		if (mode == "stage") {
			var saves = Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
			if (hooks != null || string.IsNullOrEmpty(saves) || !Path.IsPathRooted(saves)) return "{\"ok\":false,\"error\":\"no-private-root\"}";
			root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(saves)), "native-slots", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(root);
			visits = installed = 0;
			hooks = new Harmony("cuo.acceptance.native-slots");
			var redirect = new HarmonyMethod(typeof(AcceptanceNativeSlotRoot).GetMethod("Route"));
			hooks.Patch(AccessTools.Method(typeof(PreRunScript), "RefreshSaves"), transpiler: redirect);
			hooks.Patch(AccessTools.Method(typeof(SaveSystem), "SaveGame"), transpiler: redirect);
			if (installed != 2) return "{\"ok\":false,\"error\":\"directory-routing\"}";
			SaveSystem.SaveGame();
			SaveSystem.SaveGame();
		}
		var files = Directory.GetFiles(root, "*.sv");
		Array.Sort(files, StringComparer.Ordinal);
		var hashes = new List<string>();
		using (var sha = SHA256.Create()) {
			foreach (var path in files) {
				Guid id;
				var bytes = File.ReadAllBytes(path);
				if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "D", out id) || !SaveSystem.Unzip(bytes).Contains("\"runSettings\""))
					return "{\"ok\":false,\"error\":\"unexpected-slot\"}";
				hashes.Add(Convert.ToBase64String(sha.ComputeHash(id.ToByteArray())) + "/" + Convert.ToBase64String(sha.ComputeHash(bytes)));
			}
		}
		return JsonSerializer.Serialize(new { ok = files.Length == 2 && visits == 2 && string.IsNullOrEmpty(SaveSystem.runToLoad), hashes, visits });
	}
}
