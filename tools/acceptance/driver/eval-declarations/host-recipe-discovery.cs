// eval declaration: host-recipe-discovery
// declares: AcceptanceHostRecipeDiscovery
// serves: blueprint-sharing — raise the host's native Intelligence across one visibility threshold and refresh the native panel
using System;
using System.Collections;
using System.Reflection;

public static class AcceptanceHostRecipeDiscovery
{
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static Type Find(string name)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (var i = 0; i < assemblies.Length; i++)
        {
            var type = assemblies[i].GetType(name, false);
            if (type != null) return type;
            Type[] types = null;
            try { types = assemblies[i].GetTypes(); } catch { types = null; }
            if (types == null) continue;
            for (var j = 0; j < types.Length; j++) if (types[j] != null && types[j].Name == name) return types[j];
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

    static void SetMember(object instance, string name, object value)
    {
        var type = instance.GetType();
        var field = type.GetField(name, Any);
        if (field != null) { field.SetValue(instance, value); return; }
        var property = type.GetProperty(name, Any);
        if (property != null && property.CanWrite) { property.SetValue(instance, value, null); return; }
        throw new InvalidOperationException("member-unavailable:" + name);
    }

    static string Result(int index, int before, int after, int recipeInt, bool visibleBefore, bool visibleAfter, bool refreshed, string error)
    {
        return "{\"ok\":" + (error.Length == 0 && !visibleBefore && visibleAfter && refreshed ? "true" : "false")
            + ",\"mode\":\"host-discovery\",\"index\":" + index
            + ",\"intelligenceBefore\":" + before
            + ",\"intelligenceAfter\":" + after
            + ",\"recipeIntelligence\":" + recipeInt
            + ",\"visibleBefore\":" + (visibleBefore ? "true" : "false")
            + ",\"visibleAfter\":" + (visibleAfter ? "true" : "false")
            + ",\"refreshed\":" + (refreshed ? "true" : "false")
            + ",\"error\":\"" + error + "\"}";
    }

    public static string Run(int requestedIndex)
    {
        try
        {
            var camera = StaticMember(Find("PlayerCamera"), "main");
            var recipes = StaticMember(Find("Recipes"), "recipes") as IList;
            if (camera == null || recipes == null) return Result(requestedIndex, -1, -1, -1, false, false, false, "no-live-crafting-state");
            var body = Member(camera, "body");
            var skills = Member(body, "skills");
            var current = Convert.ToInt32(Member(skills, "INT"), System.Globalization.CultureInfo.InvariantCulture);
            var index = requestedIndex;
            if (index < 0)
            {
                for (var i = 0; i < recipes.Count; i++)
                {
                    var candidate = recipes[i];
                    if (candidate == null || Convert.ToBoolean(Member(candidate, "specialKnown"), System.Globalization.CultureInfo.InvariantCulture)) continue;
                    var requirement = Convert.ToInt32(Member(candidate, "INT"), System.Globalization.CultureInfo.InvariantCulture);
                    if (requirement > current + 3) { index = i; break; }
                }
            }
            if (index < 0 || index >= recipes.Count || recipes[index] == null) return Result(index, current, current, -1, false, false, false, "no-hidden-recipe-candidate");
            var target = recipes[index];
            var recipeInt = Convert.ToInt32(Member(target, "INT"), System.Globalization.CultureInfo.InvariantCulture);
            var baseline = recipeInt - 4;
            SetMember(skills, "INT", baseline);
            var updateBoundaries = skills.GetType().GetMethod("UpdateExpBoundaries", Any);
            if (updateBoundaries != null) updateBoundaries.Invoke(skills, null);
            var refresh = camera.GetType().GetMethod("RefreshRecipeList", Any);
            if (refresh != null) refresh.Invoke(camera, null);
            var visibleBefore = Convert.ToBoolean(Member(target, "visible"), System.Globalization.CultureInfo.InvariantCulture);
            SetMember(skills, "INT", baseline + 1);
            if (updateBoundaries != null) updateBoundaries.Invoke(skills, null);
            var visibleAfter = Convert.ToBoolean(Member(target, "visible"), System.Globalization.CultureInfo.InvariantCulture);
            if (refresh != null) refresh.Invoke(camera, null);
            return Result(index, baseline, baseline + 1, recipeInt, visibleBefore, visibleAfter, refresh != null, "");
        }
        catch (Exception exception)
        {
            var inner = exception.InnerException ?? exception;
            return Result(requestedIndex, -1, -1, -1, false, false, false, inner.GetType().Name + ":" + inner.Message.Replace("\"", "'"));
        }
    }
}
