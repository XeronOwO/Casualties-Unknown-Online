// recipe: blueprint-recipe-visibility
// args: mode=s index=n
// requires: blueprint-recipe-visibility
// serves: shared-skill-gated-recipe-discovery — verify a blueprint-unlocked row on an already-open recipient panel
// returns: ok, mode, index, localIntelligence, recipeIntelligence, rowBound, matchingRows, panelOpen, error
((System.Func<string>)(() => {
    var requestedIndex = (int)({{n:index}});
    var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
    System.Type declaration = null;
    for (var i = 0; i < assemblies.Length && declaration == null; i++) {
        try { declaration = assemblies[i].GetType("AcceptanceBlueprintRecipeVisibility", false); } catch { declaration = null; }
        if (declaration != null) { break; }
        System.Type[] types = null;
        try { types = assemblies[i].GetTypes(); } catch { types = null; }
        if (types == null) { continue; }
        for (var j = 0; j < types.Length; j++) {
            if (types[j] != null && types[j].Name == "AcceptanceBlueprintRecipeVisibility") { declaration = types[j]; break; }
        }
    }
    if (declaration == null) { return "{\"ok\":false,\"error\":\"not-declared\"}"; }
    var observe = declaration.GetMethod("Observe", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    if (observe == null) { return "{\"ok\":false,\"error\":\"observe-method-unavailable\"}"; }
    return (string)observe.Invoke(null, new object[] { requestedIndex });
}))()
