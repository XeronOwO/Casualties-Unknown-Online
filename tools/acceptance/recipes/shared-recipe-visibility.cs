// recipe: shared-recipe-visibility
// args: mode=s index=n
// requires: shared-recipe-visibility
// serves: shared-skill-gated-recipe-discovery — inspect a recipient's open list after another member's Intelligence discovery
// returns: ok, mode, index, localIntelligence, recipeIntelligence, nativeVisible, specialKnown, rowBound, matchingRows, panelOpen, error
//
// `observe` opens the native crafting panel, clears its current filter, and reads the row bound to the requested recipe.
// The caller supplies the index returned by the member that crossed the Intelligence boundary. The recipe remains above
// the observer's native visibility threshold, so a passing row proves shared visibility rather than a local skill change.
((System.Func<string>)(() => {
    var requestedIndex = (int)({{n:index}});
    var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
    System.Type declaration = null;
    for (var i = 0; i < assemblies.Length && declaration == null; i++) {
        try { declaration = assemblies[i].GetType("AcceptanceSharedRecipeVisibility", false); } catch { declaration = null; }
        if (declaration != null) { break; }
        System.Type[] types = null;
        try { types = assemblies[i].GetTypes(); } catch { types = null; }
        if (types == null) { continue; }
        for (var j = 0; j < types.Length; j++) {
            if (types[j] != null && types[j].Name == "AcceptanceSharedRecipeVisibility") { declaration = types[j]; break; }
        }
    }
    if (declaration == null) { return "{\"ok\":false,\"error\":\"not-declared\"}"; }
    var observe = declaration.GetMethod("Observe", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    if (observe == null) { return "{\"ok\":false,\"error\":\"observe-method-unavailable\"}"; }
    return (string)observe.Invoke(null, new object[] { requestedIndex });
}))()
