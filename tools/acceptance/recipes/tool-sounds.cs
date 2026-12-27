// recipe: tool-sounds
// args: mode=s kind=s
// serves: tool-sounds
// One pair in a disposable world. Both sides sample real sources every frame, including across renderer replacement.
// The attack driver enters through Body.UseItemInHand while the chosen hand still holds the original object.
((System.Func<string>)(() => {
    var mode = {{s:mode}};
    var kind = {{s:kind}};
    var body = PlayerCamera.main.body;
    var domain = System.AppDomain.CurrentDomain;
    const string motor = "CUO.acceptance.tool-sounds";
    const string attack = motor + ".attacking";
    var clip = Resources.Load<GameObject>("heavydrill").GetComponent<AudioSource>().clip;
    var values = domain.GetData(motor) as float[];
    var hand = body.handSlot;
    var held = body.GetItem(hand);
    if (mode == "take" && !held)
    {
        foreach (var it in UnityEngine.Object.FindObjectsOfType<Item>())
        {
            if (!it || it.transform.parent || it.id != kind || Vector2.Distance(it.transform.position,body.transform.position) > 12f) continue;
            it.transform.position = body.transform.position + Vector3.up;
            Physics2D.SyncTransforms();
            body.PickUpItem(it,hand,true);
            held = body.GetItem(hand);
            break;
        }
    }
    if (mode == "watch")
    {
        values = new float[14];
        domain.SetData(motor,values);
        domain.SetData(motor + ".edges","");
        System.Collections.IEnumerator Listen()
        {
            var start = Time.realtimeSinceStartup;
            while (domain.GetData(motor) == values && Time.realtimeSinceStartup-start < 18f)
            {
                yield return null;
                var level = 0f;
                var voices = 0;
                var source = "none";
                foreach (var src in UnityEngine.Object.FindObjectsOfType<AudioSource>())
                {
                    if (src.clip != clip || !src.isPlaying) continue;
                    voices++;
                    source = (held && src.gameObject == held.gameObject ? "hand" : "other") + src.GetInstanceID().ToString();
                    level = Mathf.Max(level,src.volume);
                }
                values[0]++;
                if ((values[3] == 0f) != (level == 0f) && values[6] < 6f) {
                    var edges = (string)domain.GetData(motor + ".edges");
                    domain.SetData(motor + ".edges", edges + " " + values[0] + ":" + source + "@" + level.ToString("F3") + "/" + body.attackCooldown.ToString("F3") + "/" + Time.deltaTime.ToString("F3"));
                }
                values[1] = Mathf.Max(values[1],level);
                values[2] = Mathf.Max(voices,values[2]);
                if (values[3] > 0f && level == 0f) values[4] = values[3];
                if (values[3] > level && level > 0f) values[5]++;
                if (values[3] == 0f && level > 0f) {
                    values[6]++;
                    values[11] = held ? held.condition : -1f;
                    values[12] = values[0];
                }
                if (level==0f && values[1] > 0.8f) values[7]++;
                values[3] = level;
            }
        }
        PlayerCamera.main.StartCoroutine(Listen());
    }
    if (mode == "press" || mode == "repeat" || mode == "hitch")
    {
        if (!held || held.id != kind) return "{\"ok\":false,\"error\":\"missing-tool\"}";
        var lease = new object();
        domain.SetData(attack,lease);
        System.Collections.IEnumerator Press()
        {
            var start = Time.realtimeSinceStartup;
            var hits = 0;
            var left = mode == "repeat" ? 3 : 999;
            while (domain.GetData(attack) == lease && held && body.GetItem(hand)==held && hand==body.handSlot
                && Time.realtimeSinceStartup-start < 10f && hits < left)
            {
                var ready = body.attackCooldown <= 0f;
                body.targetLookPos = body.transform.position + Vector3.up * 5f;
                if (ready && values[10] == 1f) {
                    // A real last hit drains the battery and goes through the use hook.
                    held.condition = 0.0001f;
                    body.targetLookPos = body.limbs[1].transform.position + Vector3.down * 4f;
                    values[10] = 2f;
                }
                body.UseItemInHand();
                if (ready && body.attackCooldown > 0f) hits++;
                values[8] = hits;
                if (mode == "hitch" && values[1] > 0f && values[13] == 0f) {
                    // Advance exactly one simulated frame across the motor's cooldown.
                    var previous = Time.captureDeltaTime;
                    try {
                        Time.captureDeltaTime = 0.31f;
                        yield return null;
                        values[13] = Time.deltaTime;
                    } finally {
                        Time.captureDeltaTime = previous;
                    }
                } else {
                    yield return null;
                }
            }
            values[9] = 1;
        }
        PlayerCamera.main.StartCoroutine(Press());
    }
    if (mode == "release" || mode == "drop" || mode == "stop" || mode == "swap" || mode == "empty")
    {
        if (mode != "empty") domain.SetData(attack,null);
        if (mode == "drop" && held) body.DropItem(held);
        if (mode == "swap") body.handSlot = hand == 0 ? 1 : 0;
        if (mode == "empty") values[10] = 1f;
        if (mode == "stop") domain.SetData(motor,null);
    }
    var proxies = 0;
    foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
    {
        if (item.id != kind) continue;
        var parent = item.GetComponentInParent<Body>();
        if (parent && parent != body) proxies++;
    }
    var stamp = held ? held.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>() : null;
    var state = values ?? new float[14];
    return System.Text.Json.JsonSerializer.Serialize(new {ok=true,x=body.transform.position.x,y=body.transform.position.y,hand=body.handSlot,held=held ? held.id : "",charge=held ? held.condition : -1f,
        cooldown=body.attackCooldown,proxies,frames=state[0],peak=state[1],voices=state[2],now=state[3],last=state[4],fall=state[5],
        edges=(string)domain.GetData(motor + ".edges"),starts=state[6],silent=state[7],hits=state[8],finished=state[9],depletion=state[10],startCharge=state[11],startFrame=state[12],hitch=state[13],id=stamp==null ? "0" : stamp.Id.ToString()});
}))()
