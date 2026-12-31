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
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true, finished=phases != null && phases.Count == 7, result=phases});
	}
	var x = 12;
	var y = (int)level.halfHeight - 244;
	// Cross the native probe threshold at one fixed cell, even on a slow frame.
	var crossing = Mathf.CeilToInt(level.halfHeight * 0.2f) - 1;
	var probeY = crossing - 25;
	if (mode == "site") return System.Text.Json.JsonSerializer.Serialize(new {ok=true,x,y,probeY,width=level.width,height=level.height});
	if (mode == "terrain")
	{
		int solid = 0, ring = 0;
		var center = level.WorldToBlockPos(new Vector2(x,probeY));
		for (int dx=-6;dx<=6;dx++)
		for (int dy=-6;dy<=6;dy++)
		{
			if (level.GetBlock(center + new Vector2Int(dx,dy)) == 0) continue;
			if (dx*dx+dy*dy < 36) solid++;
			else ring++;
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,solid,ring});
	}
	if (mode == "chunk")
	{
		var size = WorldGeneration.CHUNKSIZE;
		var half = level.HALFCHUNKSIZE;
		var origin = level.WorldToBlockPos(new Vector2(x,y));
		var chunk = new Vector2Int(origin.x/size,origin.y/size);
		var map = level.GetClosestChunk(origin);
		var changed = level.ChunkUpdated[chunk.x,chunk.y];
		var blocks = (ushort[,])typeof(WorldGeneration).GetField("worldBlocks",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(level);
		var values = new UnityEngine.Tilemaps.TileBase[size*size];
		int n=0, errors=0, wrongOrder=0, callbacks=0;
		for (var j=0;j<size;j++)
		for (var i=0;i<size;i++)
			values[n++] = level.tiles[blocks[chunk.x*size+i,chunk.y*size+j]];
		var other = System.Array.Find(level.tiles,tile=>tile != null);
		var probes = new [] {0,n-1,2+(size-3)*size};
		Vector3Int Cell(int index) => new Vector3Int(index%size-half,index/size-half,0);
		void ObserveChunk()
		{
			callbacks++;
			foreach(var index in probes)
				if(map.GetTile(Cell(index))!=values[index]) wrongOrder++;
		}
		changed.AddListener(ObserveChunk);
		const int attempts=12;
		var timer = new System.Diagnostics.Stopwatch();
		try
		{
			// Correct stale cells at opposite edges and off the diagonal. Include
			// unchanged refreshes: subscribers still need every notification.
			for(var iter=-1;iter<attempts;iter++)
			{
				if(iter%2==0)
				{
					foreach(var index in probes)
					{
						map.SetTile(Cell(index),values[index]!=null?null:other);
					}
				}
				if(iter>=0)
				{
					timer.Start();
				}
				level.UpdateChunk(chunk);
				timer.Stop();
			}
			for (var i=0;i<n;i++)
				if (map.GetTile(Cell(i))!=values[i]) errors++;
		}
		finally
		{
			changed.RemoveListener(ObserveChunk);
			foreach(var index in probes) map.SetTile(Cell(index),values[index]);
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,cells=n,errors,wrongOrder,callbacks,attempts,elapsedMs=timer.Elapsed.TotalMilliseconds});
	}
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
		// Start registers Item.allItems on a later frame. Capture just the new scene
		// instances synchronously so nearby loot cannot stand in for a missing drop.
		var prior = new System.Collections.Generic.HashSet<Item>(UnityEngine.Object.FindObjectsOfType<Item>());
		var random = UnityEngine.Random.state;
		var groups = new System.Collections.Generic.List<object>();
		pool.Add(sample,types);
		try
		{
			UnityEngine.Random.InitState(1231);
			foreach (var center in new [] {x-5,x,x+5})
			{
				if (!console.TryExecute("/spawncategory "+sample+" "+center+","+y))
					return "{\"ok\":false,\"error\":\"command-rejected\"}";
				var response = console.Lines[console.Lines.Count-1];
				var created = 0;
				if (response.Key == "native.created" && response.Args != null && response.Args.Count > 0)
					int.TryParse(response.Args[0],out created);
				groups.Add(new {center,created});
			}
		}
		finally
		{
			UnityEngine.Random.state = random;
			pool.Remove(sample);
		}
		var spawned = new System.Collections.Generic.List<object>();
		foreach (var created in UnityEngine.Object.FindObjectsOfType<Item>())
		{
			if (prior.Contains(created) || created.transform.parent) continue;
			var marker = created.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			spawned.Add(new {id=marker ? marker.Id.ToString() : "",kind=created.id});
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,count=types.Count,kinds=types,groups,rows=spawned});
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
		if (Mathf.Abs(pos.y-y) > 12f || Mathf.Abs(pos.x-x) > 12f) continue;
		var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (!identity || identity.Id == 0) { unbound++; continue; }
		items.Add(item);
		names.Add(item.id);
		identities.Add(identity.Id.ToString());
		sprites.Add(item.GetComponent<UnityEngine.SpriteRenderer>());
		if (mode == "freeze" || mode == "sample") item.rb.gravityScale = 0f;
		if (mode == "freeze" && !guest)
		{
			var rb = item.rb;
			var prefab = Resources.Load<GameObject>(item.id);
			var source = prefab ? prefab.GetComponent<Rigidbody2D>() : null;
			rows.Add(new {id=identity.Id.ToString(),kind=item.id,actual=(int)rb.collisionDetectionMode,
				authored=source ? (int)source.collisionDetectionMode : -1,stationary=rb.velocity.sqrMagnitude==0f && rb.angularVelocity==0f});
		}
		else rows.Add(new {id=identity.Id.ToString(),kind=item.id});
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
		var targets = new System.Collections.Generic.List<string>();
		for (var i=0; i<items.Count; i++)
		{
			if (camera.body.DoPickupCheck(items[i],true)) targets.Add(identities[i]);
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,targets});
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
		var eligible = level.canStartMercRun;
		System.Collections.IEnumerator Observe()
		{
			var sw = System.Diagnostics.Stopwatch.StartNew();
			var scale = 1000000.0 / System.Diagnostics.Stopwatch.Frequency;
			var gaps = new System.Collections.Generic.List<int>(2048);
			var peaks = new System.Collections.Generic.List<int[]>(16);
			var spent = new int[9];
			var maxima = new int[9];
			try
			{
				if (guest) { native.noClip = true; camera.body.rb.simulated = false; native.noClipPos = original; level.canStartMercRun = false; }
				yield return null;
				foreach (var phase in new [] {"idle","approach","pass","return","control","away","repeat"})
				{
					if (guest && (phase=="away" || phase=="repeat"))
					{
						native.noClipPos = new Vector2(x,y+29);
						camera.body.transform.position = native.noClipPos;
						yield return null;
						if (phase=="away") level.canStartMercRun = true;
					}
					bool crossed = false;
					var duration = phase=="idle" ? 2800 : (phase=="pass" || phase=="return") ? 3200 : 5400;
					gaps.Clear();
					peaks.Clear();
					var terrain = new int[12];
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
							if (phase=="control" || phase=="away" || phase=="repeat")
							{
								height = Mathf.Lerp(y+29,y-210,t);
								if (!crossed && height < level.halfHeight * 0.2f)
								{
									height = crossing;
									crossed = true;
								}
							}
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
						for (int i=0; i<spent.Length; i++)
						{
							spent[i] = (int)(ticks[i]*scale);
							maxima[i] = Mathf.Max(maxima[i],spent[i]);
						}
						for (var k=0;k<terrain.Length;k+=2)
						{
							terrain[k] += (int)(ticks[k+10]*scale);
							terrain[k+1] += (int)ticks[k+11];
						}
						if (gap>max || gap>=40000 || spent[8]>=10000 || current>mem || active!=before || spent[2]>0 || spent[3]>0 || ticks[11]>1 || ticks[13]>0)
						{
							peaks.Add(new [] {(int)sw.ElapsedMilliseconds,gap,active,visible,current-mem,spent[0],spent[1],spent[2],spent[3],spent[4],spent[5],spent[6],spent[7],spent[8],(int)ticks[9],
								(int)(ticks[10]*scale),(int)ticks[11],(int)(ticks[12]*scale),(int)ticks[13],(int)(ticks[14]*scale),(int)(ticks[16]*scale),(int)(ticks[18]*scale),(int)(ticks[20]*scale)});
						}
						max = Mathf.Max(max,gap);
						before = active;
						count += current-mem;
						mem = current;
					}
					gaps.Sort();
					phases.Add(new {phase,frames=gaps.Count,low,high,shown,max,p50=gaps[gaps.Count/2],p99=gaps[gaps.Count*99/100],
						collections=count,work=(int[])maxima.Clone(),events=peaks.ToArray(),
						chunkMicros=terrain[0],chunkCalls=terrain[1],carves=terrain[3],terrain});
				}
			}
			finally
			{
				recorder.GetMethod("Stop",flags).Invoke(null,null);
				if (guest && level) level.canStartMercRun = eligible;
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
