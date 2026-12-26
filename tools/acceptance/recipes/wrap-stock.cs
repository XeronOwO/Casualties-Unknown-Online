// recipe: wrap-stock
// args: member=s instance=s
// serves: teammate-wrap
// Read the same caregiver inventory that admits a cross-player operation.
((System.Func<string>)(() => {
    var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
    var store = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore))
        as CasualtiesUnknownOnline.Runtime.Session.CharacterData.CharacterDataStore;
    var member = System.Convert.ToUInt64({{s:member}});
    var instance = System.Convert.ToUInt64({{s:instance}});
    var data = member == 0 ? store.GetHostCharacterData() : store.GetSavedCharacter(member);
    if (data != null)
    {
        foreach (var item in data.Items)
        {
            if (item.InstanceId == instance)
            {
                return System.Text.Json.JsonSerializer.Serialize(new { ok = true, kind = item.ItemId, condition = item.Condition });
            }
        }
    }
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, kind = "missing" });
}))()
