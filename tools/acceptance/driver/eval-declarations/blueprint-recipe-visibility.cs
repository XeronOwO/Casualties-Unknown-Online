// eval declaration: blueprint-recipe-visibility
// declares: AcceptanceBlueprintRecipeVisibility
// serves: shared-skill-gated-recipe-discovery — inspect a recipient's open native crafting row after a blueprint unlock
using System;
using System.Collections;
using System.Reflection;

public static class AcceptanceBlueprintRecipeVisibility
{
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static Type Find(string name)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (var i = 0; i < assemblies.Length; i++)
        {
            var type = assemblies[i].GetType(name, false);
            if (type != null) return type;
        }
        return null;
    }

    static object Member(object instance, string name)
    {
        if (instance == null) return null;
        var type = instance.GetType();
        var field = type.GetField(name, Any);
        if (field != null) return field.GetValue(instance);
        var property = type.GetProperty(name, Any);
        return property == null ? null : property.GetValue(instance, null);
    }

    static object StaticMember(Type type, string name)
    {
        if (type == null) return null;
        var field = type.GetField(name, Any);
        if (field != null) return field.GetValue(null);
        var property = type.GetProperty(name, Any);
        return property == null ? null : property.GetValue(null, null);
    }

    static int IntMember(object instance, string name, int fallback)
    {
        var value = Member(instance, name);
        return value == null ? fallback : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    static string Result(int index, int localIntelligence, int recipeIntelligence, bool rowBound, int matchingRows, bool panelOpen, bool ok, string error)
    {
        return "{\"ok\":" + (ok ? "true" : "false")
            + ",\"mode\":\"blueprint-observe\",\"index\":" + index
            + ",\"localIntelligence\":" + localIntelligence
            + ",\"recipeIntelligence\":" + recipeIntelligence
            + ",\"rowBound\":" + (rowBound ? "true" : "false")
            + ",\"matchingRows\":" + matchingRows
            + ",\"panelOpen\":" + (panelOpen ? "true" : "false")
            + ",\"error\":\"" + error + "\"}";
    }

    public static string Observe(int requestedIndex)
    {
        var cameraType = Find("PlayerCamera");
        var recipesType = Find("Recipes");
        if (cameraType == null || recipesType == null) return Result(requestedIndex, -1, -1, false, 0, false, false, "native-types-unavailable");
        var camera = StaticMember(cameraType, "main");
        var recipes = StaticMember(recipesType, "recipes") as IList;
        if (camera == null || recipes == null) return Result(requestedIndex, -1, -1, false, 0, false, false, "no-live-crafting-state");
        if (requestedIndex < 0 || requestedIndex >= recipes.Count || recipes[requestedIndex] == null) return Result(requestedIndex, -1, -1, false, 0, false, false, "bad-recipe-index");

        var panel = Member(camera, "craftingPanel");
        var panelOpen = panel != null && Convert.ToBoolean(Member(panel, "activeSelf"), System.Globalization.CultureInfo.InvariantCulture);
        if (!panelOpen) return Result(requestedIndex, -1, -1, false, 0, false, false, "crafting-panel-closed");

        var body = Member(camera, "body");
        var skills = Member(body, "skills");
        var localIntelligence = IntMember(skills, "INT", -1);
        var recipe = recipes[requestedIndex];
        var recipeIntelligence = IntMember(recipe, "INT", -1);
        var rows = Member(camera, "recipeObjects") as IEnumerable;
        var frameType = Find("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame");
        var matchingRows = 0;
        if (rows != null && frameType != null)
        {
            foreach (var row in rows)
            {
                if (row == null) continue;
                var getComponent = row.GetType().GetMethod("GetComponent", Any, null, new[] { typeof(Type) }, null);
                var frame = getComponent == null ? null : getComponent.Invoke(row, new object[] { frameType });
                if (object.ReferenceEquals(Member(frame, "_recipe"), recipe)) matchingRows++;
            }
        }
        var rowBound = matchingRows == 1;
        var ok = recipeIntelligence == 0 && rowBound && panelOpen;
        return Result(requestedIndex, localIntelligence, recipeIntelligence, rowBound, matchingRows, panelOpen, ok, ok ? "" : "blueprint-visibility-not-observed");
    }
}
