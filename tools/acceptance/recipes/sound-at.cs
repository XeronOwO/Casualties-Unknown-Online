// recipe: sound-at
// args: clip=s x=n y=n
// serves: count native plays of one clip at a world source or the local UI origin in the active sound-log interval.
// returns: ok, plays, error
((System.Func<string>)(() => {
    var at = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
    var type = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
    if (type == null) { return "{\"ok\":false,\"error\":\"no-recorder\"}"; }
    var method = type.GetMethod("CountAt", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, plays = (int)method.Invoke(null, new object[] { {{s:clip}}, at }) });
}))()
