// recipe: host-recipe-discovery
// args: index=n
// requires: host-recipe-discovery
// serves: shared-skill-gated-recipe-discovery — drive the host-side native Intelligence transition without changing the game through OS input
// returns: ok, mode, index, intelligenceBefore, intelligenceAfter, recipeIntelligence, visibleBefore, visibleAfter, detectorCalled, error
((System.Func<string>)(() => {
    var requestedIndex = (int)({{n:index}});
    var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
    System.Type declaration = null;
    for (var i = 0; i < assemblies.Length && declaration == null; i++) {
        try { declaration = assemblies[i].GetType("AcceptanceHostRecipeDiscovery", false); } catch { declaration = null; }
        if (declaration != null) { break; }
        System.Type[] types = null;
        try { types = assemblies[i].GetTypes(); } catch { types = null; }
        if (types == null) { continue; }
        for (var j = 0; j < types.Length; j++) {
            if (types[j] != null && types[j].Name == "AcceptanceHostRecipeDiscovery") { declaration = types[j]; break; }
        }
    }
    if (declaration == null) { return "{\"ok\":false,\"error\":\"not-declared\"}"; }
    var run = declaration.GetMethod("Run", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    if (run == null) { return "{\"ok\":false,\"error\":\"run-method-unavailable\"}"; }
    return (string)run.Invoke(null, new object[] { requestedIndex });
}))()
