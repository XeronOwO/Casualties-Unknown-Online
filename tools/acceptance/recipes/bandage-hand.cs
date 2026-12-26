// recipe: bandage-hand
// args: mode=s radius=n step=n
// serves: medical-bandage, bleeding-wrap, teammate-wrap
// returns: ok, mode, active, frames, angle
//
// Starts or stops the staged bandage gesture. The driver places the hand at the roll and stages the attack edge
// when the game's own UpdateHandVisuals is about to read it. The game validates the grab and runs the wrap.
((System.Func<string>)(() => {
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var mode = {{s:mode}};
	var radius = {{n:radius}};
	var step = {{n:step}};
	var findType = new System.Func<string, System.Type>((simpleName) => { var assemblies = System.AppDomain.CurrentDomain.GetAssemblies(); for (var i = 0; i < assemblies.Length; i++) { System.Type[] types; try { types = assemblies[i].GetTypes(); } catch { continue; } for (var t = 0; t < types.Length; t++) { if (types[t].Name == simpleName) { return types[t]; } } } return null; });
	var type = findType("BandageHandDrive");
	if (type == null) { return "{\"ok\":false,\"error\":\"the hand drive is not in this build\"}"; }
	const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	if (mode == "start" || mode == "full")
	{
		type.GetMethod(mode == "full" ? "StartFull" : "Start", Flags).Invoke(null, new object[] { (float)radius, (float)step });
	}
	else if (mode == "stop")
	{
		type.GetMethod("Stop", Flags).Invoke(null, new object[0]);
	}
	else
	{
		return "{\"ok\":false,\"error\":\"mode must be start, full or stop\"}";
	}
	var active = (bool)type.GetProperty("Active", Flags).GetValue(null, null);
	var frames = (int)type.GetProperty("Frames", Flags).GetValue(null, null);
	var angle = (float)type.GetProperty("Angle", Flags).GetValue(null, null);
	return "{\"ok\":true,\"mode\":\"" + mode + "\",\"active\":" + (active ? "true" : "false") + ",\"frames\":" + frames.ToString(inv) + ",\"angle\":" + angle.ToString("0.###", inv) + "}";
}))()
