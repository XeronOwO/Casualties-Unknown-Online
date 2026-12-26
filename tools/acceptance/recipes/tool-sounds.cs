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
        values = new float[10];
        domain.SetData(motor,values);
        System.Collections.IEnumerator Listen()
        {
            var start = Time.realtimeSinceStartup;
            while (domain.GetData(motor) == values && Time.realtimeSinceStartup-start < 18f)
            {
                yield return null;
                var level = 0f;
                var voices = 0;
                foreach (var src in UnityEngine.Object.FindObjectsOfType<AudioSource>())
                {
                    if (src.clip != clip || !src.isPlaying) continue;
                    voices++;
                    level = Mathf.Max(level,src.volume);
                }
                values[0]++;
                values[1] = Mathf.Max(values[1],level);
                values[2] = Mathf.Max(voices,values[2]);
                if (values[3] > 0f && level == 0f) values[4] = values[3];
                if (values[3] > level && level > 0f) values[5]++;
                if (values[3] == 0f && level > 0f) values[6]++;
                if (level==0f && values[1] > 0.8f) values[7]++;
                values[3] = level;
            }
        }
        PlayerCamera.main.StartCoroutine(Listen());
    }
    if (mode == "press" || mode == "repeat")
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
                body.UseItemInHand();
                if (ready && body.attackCooldown > 0f) hits++;
                values[8] = hits;
                yield return null;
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
        if (mode == "empty") held.condition = 0f;
        if (mode == "stop") domain.SetData(motor,null);
    }
    var proxies = 0;
    foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
    {
        if (item.id != kind) continue;
        var parent = item.GetComponentInParent<Body>();
        if (parent && parent != body) proxies++;
    }
    var state = values ?? new float[10];
    return System.Text.Json.JsonSerializer.Serialize(new {ok=true,x=body.transform.position.x,y=body.transform.position.y,hand=body.handSlot,held=held ? held.id : "",charge=held ? held.condition : -1f,
        cooldown=body.attackCooldown,proxies,frames=state[0],peak=state[1],voices=state[2],now=state[3],last=state[4],fall=state[5],
        starts=state[6],silent=state[7],hits=state[8],finished=state[9]});
}))()
