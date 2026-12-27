// eval declaration: shared-recipe-visibility
// declares: AcceptanceSharedRecipeVisibility
// serves: shared-skill-gated-recipe-discovery — inspect a recipient's open native crafting row through reflection when the evaluator does not reference Assembly-CSharp directly
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

public static class AcceptanceSharedRecipeVisibility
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

    static bool BoolMember(object instance, string name)
    {
        var value = Member(instance, name);
        return value is bool && (bool)value;
    }

    static int IntMember(object instance, string name, int fallback)
    {
        var value = Member(instance, name);
        return value == null ? fallback : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    static string Result(int index, int localIntelligence, int recipeIntelligence, bool nativeVisible, bool specialKnown, bool rowBound, int matchingRows, bool panelOpen, bool ok, string error)
    {
        return "{\"ok\":" + (ok ? "true" : "false")
            + ",\"mode\":\"observe\",\"index\":" + index
            + ",\"localIntelligence\":" + localIntelligence
            + ",\"recipeIntelligence\":" + recipeIntelligence
            + ",\"nativeVisible\":" + (nativeVisible ? "true" : "false")
            + ",\"specialKnown\":" + (specialKnown ? "true" : "false")
            + ",\"rowBound\":" + (rowBound ? "true" : "false")
            + ",\"matchingRows\":" + matchingRows
            + ",\"panelOpen\":" + (panelOpen ? "true" : "false")
            + ",\"error\":\"" + error + "\"}";
    }

    public static string Observe(int requestedIndex)
    {
        var cameraType = Find("PlayerCamera");
        var recipesType = Find("Recipes");
        if (cameraType == null || recipesType == null) return Result(requestedIndex, -1, -1, false, false, false, 0, false, false, "native-types-unavailable");
        var camera = StaticMember(cameraType, "main");
        var recipes = StaticMember(recipesType, "recipes") as IList;
        if (camera == null || recipes == null) return Result(requestedIndex, -1, -1, false, false, false, 0, false, false, "no-live-crafting-state");
        if (requestedIndex < 0 || requestedIndex >= recipes.Count || recipes[requestedIndex] == null) return Result(requestedIndex, -1, -1, false, false, false, 0, false, false, "bad-recipe-index");

        var panel = Member(camera, "craftingPanel");
        if (panel == null) return Result(requestedIndex, -1, -1, false, false, false, 0, false, false, "crafting-panel-unavailable");
        if (!BoolMember(panel, "activeSelf"))
        {
            var open = cameraType.GetMethod("OpenCraftScreen", Any);
            if (open != null) open.Invoke(camera, null);
        }
        panel = Member(camera, "craftingPanel");
        var panelOpen = BoolMember(panel, "activeSelf");
        if (!panelOpen) return Result(requestedIndex, -1, -1, false, false, false, 0, false, false, "crafting-panel-did-not-open");

        var filter = Member(camera, "recipeFilter") as string;
        var itemFilter = Member(camera, "recipeItemFilter");
        if (!string.IsNullOrEmpty(filter) || itemFilter != null)
        {
            var clear = cameraType.GetMethod("ClearRecipeFilter", Any);
            if (clear != null) clear.Invoke(camera, null);
        }

        var body = Member(camera, "body");
        var skills = Member(body, "skills");
        var localIntelligence = IntMember(skills, "INT", -1);
        var recipe = recipes[requestedIndex];
        var recipeIntelligence = IntMember(recipe, "INT", -1);
        var specialKnown = BoolMember(recipe, "specialKnown");
        var nativeVisible = localIntelligence >= recipeIntelligence - 3;
        var rows = Member(camera, "recipeObjects") as IEnumerable;
        var frameType = Find("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame");
        var rowBound = false;
        var matchingRows = 0;
        if (rows != null && frameType != null)
        {
            foreach (var row in rows)
            {
                if (row == null) continue;
                var getComponent = row.GetType().GetMethod("GetComponent", Any, null, new[] { typeof(Type) }, null);
                var frame = getComponent == null ? null : getComponent.Invoke(row, new object[] { frameType });
                var boundRecipe = Member(frame, "_recipe");
                if (!object.ReferenceEquals(boundRecipe, recipe)) continue;
                matchingRows++;
                rowBound = true;
            }
        }
        var ok = specialKnown && rowBound && matchingRows == 1 && !nativeVisible;
        return Result(requestedIndex, localIntelligence, recipeIntelligence, nativeVisible, specialKnown, rowBound, matchingRows, panelOpen, ok, ok ? "" : "shared-visibility-not-observed");
    }
}