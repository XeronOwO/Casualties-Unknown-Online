// recipe: native-heal
// args: none
// returns: ok, healed, consoleRestored, error
// serves: native-heal-fixture
//
// Arrange a healthy body through the native delegate. This does not exercise console input or permissions.
((System.Func<string>)(() => {
    var type = typeof(ConsoleScript);
    var commands = type.GetField("Commands", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).GetValue(null) as System.Collections.IList;
    if (commands == null) return "{\"ok\":false,\"error\":\"no command table\"}";
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    foreach (var c in commands)
    {
        var nameField = c.GetType().GetField("name", flags);
        if (nameField == null) continue;
        if (!string.Equals(nameField.GetValue(c) as string, "heal", System.StringComparison.OrdinalIgnoreCase)) continue;
        foreach (var f in c.GetType().GetFields(flags))
        {
            var action = f.GetValue(c) as System.Delegate;
            if (action == null)
            {
                continue;
            }
            // The first cheat invokes ConsoleScript.Alert. Restore only the console opened by this fixture.
            var console = ConsoleScript.instance;
            var wasOpen = console != null && console.active;
            try
            {
                action.DynamicInvoke(new object[] { new string[0] });
            }
            finally
            {
                if (!wasOpen && console != null && console.active)
                {
                    console.ToggleActiveState();
                }
            }
            var restored = console != null && console.active == wasOpen;
            return System.Text.Json.JsonSerializer.Serialize(new { ok = restored, healed = true, consoleRestored = restored });
        }
        return "{\"ok\":false,\"error\":\"the heal command carries no delegate\"}";
    }
    return "{\"ok\":false,\"error\":\"no heal command\"}";
}))()
