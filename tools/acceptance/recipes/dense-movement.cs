// recipe: dense-movement
// args: mode=s
// serves: dense-movement
// Use only in a disposable world. Recreate the position of older floating drops without changing gameplay.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	var level = WorldGeneration.world;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService))
		as CasualtiesUnknownOnline.Runtime.Session.SessionService;
	if (!level || !camera || !camera.body || !ConsoleScript.instance || session == null) return "{\"ok\":false,\"error\":\"missing-world\"}";
	var guest = session.Role == CasualtiesUnknownOnline.Runtime.Session.SessionRole.Guest;
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.dense-movement";
	var phases = domain.GetData(key) as System.Collections.Generic.List<object>;
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.FrameWorkRecorder, CasualtiesUnknownOnline.Acceptance",true);
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	if (mode == "compare")
	{
		var scan = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.TrapEntityScan", true);
		var grouped = scan.GetMethod("GroupByComponent",flags);
		var watch = System.Diagnostics.Stopwatch.StartNew();
		var groups = (System.Collections.IDictionary)grouped.Invoke(null,null);
		var single = watch.Elapsed.TotalMilliseconds;
		var reference = 0.0;
		var count = 0;
		var inactive = 0;
		var differences = 0;
		foreach (System.Type type in groups.Keys)
		{
			var components = (System.Collections.IList)groups[type];
			watch.Restart();
			var expected = UnityEngine.Object.FindObjectsOfType(type,true);
			reference += watch.Elapsed.TotalMilliseconds;
			if (expected.Length != components.Count) { differences++; continue; }
			for (int i=0; i<expected.Length; i++)
			{
				if (expected[i] != (UnityEngine.Object)components[i]) differences++;
				if (!((Component)components[i]).gameObject.activeInHierarchy) inactive++;
				count++;
			}
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,single,reference,count,inactive,differences,types=groups.Count});
	}
	if (mode == "read")
	{
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true, finished=phases != null && phases.Count == 5, result=phases});
	}
	var x = 12;
	var y = (int)level.halfHeight - 244;
	if (mode == "site") return System.Text.Json.JsonSerializer.Serialize(new {ok=true,x,y,width=level.width,height=level.height});
	if (mode == "seed")
	{
		const string sample = "acceptancedensity";
		var pool = ItemLootPool.pool;
		var types = new System.Collections.Generic.List<string>();
		foreach (var category in new [] {"medical","tool","trash","weapon","utility","food","clothing","electronics"})
		{
			if (!pool.ContainsKey(category)) continue;
			foreach (var name in pool[category]) if (!types.Contains(name) && types.Count < 57) types.Add(name);
		}
		if (types.Count < 50 || pool.ContainsKey(sample))
			return System.Text.Json.JsonSerializer.Serialize(new {ok=false,error="pool",count=types.Count,keys=string.Join(",",pool.Keys)});
		var console = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl))
			as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
		pool.Add(sample,types);
		try
		{
			foreach (var offset in new [] {0,-72,72})
			{
				if (!console.TryExecute("/spawncategory "+sample+" "+(x+offset)+","+y))
					return "{\"ok\":false,\"error\":\"command-rejected\"}";
			}
		}
		finally { pool.Remove(sample); }
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,count=types.Count,kinds=types,reply=console.Lines[console.Lines.Count-1].Key});
	}
	var items = new System.Collections.Generic.List<Item>();
	var sprites = new System.Collections.Generic.List<UnityEngine.SpriteRenderer>();
	var names = new System.Collections.Generic.HashSet<string>();
	var identities = new System.Collections.Generic.List<string>();
	var rows = new System.Collections.Generic.List<object>();
	var unbound = 0;
	foreach (var item in Item.allItems)
	{
		if (!item || item.transform.parent || !item.rb) continue;
		var pos = item.transform.position;
		if (Mathf.Abs(pos.y-y) > 6f || Mathf.Abs(pos.x-x) > 7f) continue;
		var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (!identity || identity.Id == 0) { unbound++; continue; }
		items.Add(item);
		names.Add(item.id);
		identities.Add(identity.Id.ToString());
		rows.Add(new {id=identity.Id.ToString(),kind=item.id});
		sprites.Add(item.GetComponent<UnityEngine.SpriteRenderer>());
		if (mode == "freeze" || mode == "sample") item.rb.gravityScale = 0f;
	}
	if (mode == "inspect")
	{
		var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority))
			as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
		var carried = new System.Collections.Generic.List<object>();
		foreach (var entry in kernel.QueryItems().Values)
		{
			if (entry.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.Carried)
				carried.Add(new {id=entry.Identity.InstanceId.ToString(),owner=entry.Location.Owner.Value.ToString()});
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,rows,unbound,carried});
	}
	if (mode == "near")
	{
		for (var i=0; i<items.Count; i++)
		{
			if (camera.body.DoPickupCheck(items[i],true))
				return System.Text.Json.JsonSerializer.Serialize(new {ok=true,target=identities[i],kind=items[i].id});
		}
		return "{\"ok\":true,\"target\":\"\"}";
	}
	if (mode == "sample")
	{
		var ticks = (long[])recorder.GetMethod("Start",flags).Invoke(null,null);
		phases = new System.Collections.Generic.List<object>();
		domain.SetData(key,phases);
		var original = camera.body.transform.position;
		var native = ConsoleScript.instance;
		var wasFlying = native.noClip;
		var wasSimulated = camera.body.rb.simulated;
		var previousPosition = native.noClipPos;
		System.Collections.IEnumerator Observe()
		{
			var sw = System.Diagnostics.Stopwatch.StartNew();
			var scale = 1000000.0 / System.Diagnostics.Stopwatch.Frequency;
			var gaps = new System.Collections.Generic.List<int>(2048);
			var peaks = new System.Collections.Generic.List<int[]>(16);
			var spent = new int[ticks.Length];
			var maxima = new int[ticks.Length-1];
			try
			{
				if (guest) { native.noClip = true; camera.body.rb.simulated = false; native.noClipPos = original; }
				yield return null;
				foreach (var phase in new [] {"idle","approach","pass","return","away"})
				{
					var duration = phase=="idle" ? 2800 : (phase=="pass" || phase=="return") ? 3200 : 5400;
					gaps.Clear();
					peaks.Clear();
					System.Array.Clear(maxima,0,maxima.Length);
					var prev = sw.ElapsedTicks;
					var mem = System.GC.CollectionCount(0);
					var count = 0;
					var before = -1;
					var shown = 0;
					int low = int.MaxValue;
					int high = 0;
					var max = 0;
					var start = sw.ElapsedMilliseconds;
					while (sw.ElapsedMilliseconds-start < duration)
					{
						var t = (float)(sw.ElapsedMilliseconds-start)/duration;
						if (guest)
						{
							float height = y;
							if (phase=="idle") height = original.y;
							if (phase=="approach") height = Mathf.Lerp(original.y,y+29,t);
							if (phase=="pass") height = Mathf.Lerp(y+29,y-26,t);
							if (phase=="return") height = Mathf.Lerp(y-26,y+29,t);
							if (phase=="away") height = Mathf.Lerp(y+29,y-210,t);
							native.noClipPos = new Vector2(x,height);
							camera.body.transform.position = native.noClipPos;
						}
						System.Array.Clear(ticks,0,ticks.Length);
						yield return null;
						if (!camera || !camera.body || domain.GetData(key) != phases) yield break;
						var stamp = sw.ElapsedTicks;
						var gap = (int)((stamp-prev)*scale);
						prev = stamp;
						gaps.Add(gap);
						var current = System.GC.CollectionCount(0);
						var active = 0;
						var visible = 0;
						for (int i=0; i<items.Count; i++)
						{
							if (items[i] && items[i].rb && items[i].rb.simulated) active++;
							if (sprites[i] && sprites[i].isVisible) visible++;
						}
						low = Mathf.Min(low, active);
						high = Mathf.Max(high, active);
						shown = Mathf.Max(shown,visible);
						for (int i=0; i<ticks.Length-1; i++)
						{
							spent[i] = (int)(ticks[i]*scale);
							maxima[i] = Mathf.Max(maxima[i],spent[i]);
						}
						if (gap>max || gap>=40000 || spent[8]>=10000 || current>mem || active!=before || spent[2]>0 || spent[3]>0)
						{
							peaks.Add(new [] {(int)sw.ElapsedMilliseconds,gap,active,visible,current-mem,spent[0],spent[1],spent[2],spent[3],spent[4],spent[5],spent[6],spent[7],spent[8],(int)ticks[9]});
						}
						max = Mathf.Max(max,gap);
						before = active;
						count += current-mem;
						mem = current;
					}
					gaps.Sort();
					phases.Add(new {phase,frames=gaps.Count,low,high,shown,max,p50=gaps[gaps.Count/2],p99=gaps[gaps.Count*99/100],
						collections=count,work=(int[])maxima.Clone(),events=peaks.ToArray()});
				}
			}
			finally
			{
				recorder.GetMethod("Stop",flags).Invoke(null,null);
				if (guest && camera && camera.body)
				{
					native.noClip = wasFlying;
					native.noClipPos = previousPosition;
					camera.body.transform.position = original;
					camera.body.rb.simulated = wasSimulated;
				}
			}
		}
		camera.StartCoroutine(Observe());
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,items=items.Count,types=names.Count,total=Item.allItems.Count,unbound,rows});
}))()
