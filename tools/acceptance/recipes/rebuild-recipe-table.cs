// recipe: rebuild-recipe-table
// args: mode=s
// serves: shared-skill-gated-recipe-discovery — force the native recipe table to be rebuilt so the CUO shared-knowledge reapply path can be observed
// returns: ok, mode, beforeCount, afterCount, error
((System.Func<string>)(() => {
    var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
    System.Type recipesType = null;
    for (var i = 0; i < assemblies.Length && recipesType == null; i++) {
        try { recipesType = assemblies[i].GetType("Recipes", false); } catch { recipesType = null; }
        if (recipesType != null) { break; }
        System.Type[] types = null;
        try { types = assemblies[i].GetTypes(); } catch { types = null; }
        if (types == null) { continue; }
        for (var j = 0; j < types.Length; j++) {
            if (types[j] != null && types[j].Name == "Recipes") { recipesType = types[j]; break; }
        }
    }
    if (recipesType == null) { return "{\"ok\":false,\"error\":\"recipes-type-unavailable\"}"; }
    var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    var field = recipesType.GetField("recipes", flags);
    var before = field == null || field.GetValue(null) == null ? -1 : ((System.Collections.ICollection)field.GetValue(null)).Count;
    var setup = recipesType.GetMethod("SetUpRecipes", flags);
    if (setup == null) { return "{\"ok\":false,\"error\":\"setup-method-unavailable\"}"; }
    setup.Invoke(null, null);
    var after = field == null || field.GetValue(null) == null ? -1 : ((System.Collections.ICollection)field.GetValue(null)).Count;
    return "{\"ok\":true,\"mode\":\"rebuild\",\"beforeCount\":" + before + ",\"afterCount\":" + after + "}";
}))()
