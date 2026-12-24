// recipe: cutscene-skip
// args: none
// returns: ok, before, after, error
//
// Advances the scientist and the local subject through their own native Skip(), so
// the ending cutscene's fixed dialogue waits do not dominate an acceptance run.
// This changes no cutscene decision: it only tells the Talker that the current
// line has been displayed for longer than its text needs.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags InstanceAny =
		System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var end = EndLabScript.instance;
	if (end == null) { return "{\"ok\":false,\"error\":\"no-endlab\"}"; }
	var talker = end.scientistTalker;
	if (talker == null) { return "{\"ok\":false,\"error\":\"no-talker\"}"; }
	var field = talker.GetType().GetField("timeSinceTalked", InstanceAny);
	if (field == null) { return "{\"ok\":false,\"error\":\"no-timer\"}"; }
	var before = System.Convert.ToSingle(field.GetValue(talker), System.Globalization.CultureInfo.InvariantCulture);
	talker.Skip();
	var camera = PlayerCamera.main;
	if (camera != null && camera.body != null && camera.body.talker != null) {
		camera.body.talker.Skip();
	}
	return "{\"ok\":true,\"before\":" + before.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ",\"after\":999}";
}))()
