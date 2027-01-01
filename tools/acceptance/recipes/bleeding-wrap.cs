// recipe: bleeding-wrap
// args: mode=s
// serves: bleeding-wrap, teammate-wrap
// Use matched live wounds. Only seed and baseline are allowed to change this disposable case.
((System.Func<string>)(() => {
    var mode = {{s:mode}};
    var body = PlayerCamera.main.body;
    var domain = System.AppDomain.CurrentDomain;
    const string key = "CUO.acceptance.wrap";
    var saved = domain.GetData(key) as float[];
    if (mode == "seed")
    {
        var candidates = new System.Collections.Generic.List<int>();
        for (int i = body.limbs.Length - 1; i >= 0; i--)
        {
            var l = body.limbs[i];
            if (!l || l.dismembered || l.isHead || l.isVital || l.prostheticInfo.hasProsthetic || !l.gameObject.activeInHierarchy)
            {
                continue;
            }

            candidates.Add(i);
        }
        if (candidates.Count < 2)
        {
            return "{\"ok\":false,\"error\":\"no-pair\"}";
        }

        saved = new float[6];
        domain.SetData(key, saved);
        for (int n = 0; n < 2; n++)
        {
            var l = body.limbs[candidates[n]];
            saved[n] = candidates[n];
            l.skinHealth = 48f;
            l.bleedAmount = 22f;
            l.bandageSlowAmount = 0f;
            l.skinHealAmount = 0f;
            l.blockedBleeding = false;
            l.shrapnel = 0;
        }
    }
    var treated = body.limbs[(int)saved[0]];
    var control = body.limbs[(int)saved[1]];
    if (mode == "start")
    {
        saved[2] = Time.time;
        saved[3] = treated.bleedAmount;
        saved[4] = control.bleedAmount;
    }
    var item = MinigameBase.main.currentItem;
    var active = MinigameBase.main.currentMinigame is BandageMinigame;
    var held = 0;
    for (int j = 0; j < body.slots.Length; j++)
    {
        if (body.GetItem(j) && body.GetItem(j).id == "bandage")
        {
            held++;
        }
    }

    var effect = (saved[3] - treated.bleedAmount) - (saved[4] - control.bleedAmount);
    return System.Text.Json.JsonSerializer.Serialize(new
    {
        ok = true,
        index = (int)saved[0],
        controlIndex = (int)saved[1],
        seconds = Time.time - saved[2],
        active,
        held,
        roll = item ? item.condition : -1f,
        wound = treated.bleedAmount,
        untreated = control.bleedAmount,
        dressing = treated.bandageSlowAmount,
        comparison = control.bandageSlowAmount,
        skin = treated.skinHealAmount,
        effect,
        timeScale = Time.timeScale,
        blood = body.bloodVolume,
        rate = body.totalBleedSpeed
    });
}))()
