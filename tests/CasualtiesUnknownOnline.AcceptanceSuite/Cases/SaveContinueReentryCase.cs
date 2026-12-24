using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using static CasualtiesUnknownOnline.AcceptanceSuite.Cases.SaveContinueCycle;

namespace CasualtiesUnknownOnline.AcceptanceSuite.Cases;

/// <summary>
/// The second-entry row: one save cut, then two continues. The restore is a repair, not a one-shot
/// hand-over: the second entry must find the same characters, items and world the first entry did.
/// The member's colour marks the stored character; the geyser type set marks the world facts.
///
/// The red run leaves the world, then removes the live archive and its backups before the second
/// continue: with no archive the second entry cannot restore, and the case fails. The move is undone
/// in a finally; only the batch's own scratch archive is touched.
/// </summary>
internal sealed class SaveContinueReentryCase : AcceptanceCase
{
	// Earlier save rows can leave their own colored items in this world.
	private const string MemberMarkerLabel = "ReentryGuest";
	private const string HostMarkerLabel = "ReentryHost";

	public override string Name => "save-continue-reentry";

	// The row ends holding the restored bags (measured 2026-11-29 03:11:55: the host read 5 items, the member 4),
	// so the next row must start from the empty staging bags this batch's rows assume: without this declaration the
	// pair carried those items into the next row, whose two grants then found every slot taken (`no-free-slot`).
	public override CaseLeftovers Leaves => CaseLeftovers.Bag | CaseLeftovers.Hands;

	public override CaseCost Cost => CaseCost.NewWorld;


	public override async Task RunAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var saveRoot = context.SaveRoot;
		Require(!string.IsNullOrWhiteSpace(saveRoot), "the case needs --save-root: a real save library must never be the fixture");

		// Some valid layers contain no geysers. Establish the source data before saving so
		// an empty archive cannot spend the restore budget waiting for nonexistent objects.
		var sourceTable = await ReadGeysersAsync(context, cancellationToken).ConfigureAwait(false);
		if (GeyserRows(sourceTable).Count == 0)
		{
			context.Note("the inherited layer has no geysers; starting a fresh world for the restore comparison");
			context.Note(await context.Session.RestartRunAsync(cancellationToken).ConfigureAwait(false));
			var memberId = await context.Session.SingleMemberIdAsync(cancellationToken).ConfigureAwait(false)
				?? throw new AssertionException("the fresh world does not have exactly one member");
			context.UseMember(memberId);
			await WaitForGeneratedLayerAsync(context, cancellationToken).ConfigureAwait(false);
			sourceTable = await ReadGeysersAsync(context, cancellationToken).ConfigureAwait(false);
		}
		Require(GeyserRows(sourceTable).Count > 0, "the world has no source geysers to save: " + Raw(sourceTable));
		context.Read("source geyser table", sourceTable);

		await context.WaitForMemberBodyAsync(cancellationToken).ConfigureAwait(false);

		var memberItem = await FindItemAsync(context, cancellationToken).ConfigureAwait(false);
		var memberSlot = Text(memberItem, "slot");
		Require(memberSlot.Length > 0, "the member has no starting item to colour: " + Raw(memberItem));
		var coloured = await context.MemberRecipeAsync("item-customize-native", cancellationToken, ("slot", memberSlot), ("label", MemberMarkerLabel), ("swatch", "5")).ConfigureAwait(false);
		Require(Boolean(coloured, "ok"), "the member's colour did not apply: " + Raw(coloured));

		// Keep one real nested tree in the same saved character as the marker. This is the
		// custody boundary that the ordinary marker checks cannot see: the child must keep
		// its instance id and parent through both Continue entries.
		var nestedBag = await FindOrCreateMemberItemAsync(context, "trashbag", cancellationToken).ConfigureAwait(false);
		var nestedChild = await FindOrCreateMemberItemAsync(context, "dogfood", cancellationToken).ConfigureAwait(false);
		var filled = await context.MemberRecipeAsync("container-fill", cancellationToken,
			("container", "trashbag"), ("item", "dogfood")).ConfigureAwait(false);
		context.Read("nested fill", filled);
		var nestedBefore = await WaitForNestedPairAsync(context, cancellationToken).ConfigureAwait(false);
		Require(nestedBefore is not null, "the member's nested bag was not visible before the save");
		context.Read("nested before save", nestedBefore);
		var nestedPair = NestedPair(nestedBefore);
		Require(nestedPair is not null, "the member's nested bag did not name a parent and child: " + Raw(nestedBefore));

		// The host's own marker: natively the host's body comes back from the game's own save, so a
		// host item must return. A different label proves the member's bag is read from the member's
		// record, not from that same host save.
		var hostItem = await FindHostItemAsync(context, cancellationToken).ConfigureAwait(false);
		var hostSlot = Text(hostItem, "slot");
		Require(hostSlot.Length > 0, "the host has no starting item to colour: " + Raw(hostItem));
		var hostColoured = await context.RecipeAsync("item-customize-native", cancellationToken, ("slot", hostSlot), ("label", HostMarkerLabel), ("swatch", "3")).ConfigureAwait(false);
		Require(Boolean(hostColoured, "ok"), "the host's colour did not apply: " + Raw(hostColoured));

		var savedEnemies = await SavedEnemyRoster.StageAsync(context, cancellationToken).ConfigureAwait(false);
		await SaveContinueCycle.SaveAsync(context, cancellationToken).ConfigureAwait(false);
		var live = NewestLive(saveRoot!);
		Require(live is not null, "no live archive was written under the batch's save root: " + saveRoot);
		await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
		savedEnemies.VerifyCut(context, "first entry", live!);
		await context.Session.LeaveMemberSessionAndWorldAsync(cancellationToken).ConfigureAwait(false);
		var firstMark = AcceptanceLog.Mark(context.HostLogPath);
		var first = await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
		context.Read("first restored line", TextElement(first));
		var firstStored = await SaveContinueCycle.ReadStoredAsync(context, cancellationToken).ConfigureAwait(false);
		var firstGeysers = await ReadRestoredGeysersAsync(context, firstMark, cancellationToken).ConfigureAwait(false);
		var firstBag = await RejoinAndReadMarkerAsync(context, cancellationToken).ConfigureAwait(false);
		var firstNested = await WaitForNestedPairAsync(context, cancellationToken).ConfigureAwait(false);
		Require(SameNestedPair(firstNested, nestedPair), "the first entry changed the nested parent/child ids: " + Raw(firstNested));
		var firstNestedKernel = await context.RecipeAsync("container-read", cancellationToken, ("mode", "host"), ("guest", context.MemberId)).ConfigureAwait(false);
		Require(HasNestedKernelPair(firstNestedKernel, nestedPair), "the first entry lost the nested kernel parent relation: " + Raw(firstNestedKernel));
		context.Read("first entry nested local", firstNested);
		context.Read("first entry nested kernel", firstNestedKernel);
		await savedEnemies.VerifyAsync(context, "first entry", cancellationToken).ConfigureAwait(false);
		context.Read("first entry stored", firstStored);
		context.Read("first entry geysers", firstGeysers);
		context.Read("first entry member bag", firstBag);
		Require(HasItem(firstStored, MemberMarkerLabel, 5), "the first entry lost the stored character: " + Raw(firstStored));
		var storedId = MarkerInstanceId(firstStored);
		await CheckMemberMarkerIdentityAsync(context, storedId, "first entry", cancellationToken).ConfigureAwait(false);
		var firstGeyserRows = GeyserRows(firstGeysers);
		Require(firstGeyserRows.Count > 0, "the first entry's geyser table is empty: " + Raw(firstGeysers));
		var firstHostBag = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
		context.Read("first entry host bag", firstHostBag);
		Require(DetailsCopies(firstHostBag, HostMarkerLabel, 3) >= 1, "the continue did not restore the host's own body from the game's save: " + Raw(firstHostBag));
		Require(DetailsCopies(firstBag, HostMarkerLabel, 3) == 0, "the member's bag carries the host's marker, so it was read from the host's save: " + Raw(firstBag));

		var liveSource = $"({context.ReportedHostSavePath(live!)});";
		Require(first.Contains(liveSource, StringComparison.OrdinalIgnoreCase), "the first entry did not load the expected live archive: " + first);
		var worldFolder = Path.GetDirectoryName(live!)!;
		var backupFolder = Path.Combine(worldFolder, "backups");
		var backupAside = Path.Combine(worldFolder, "backups.reentry-red");
		var aside = live + ".reentry-red";
		var red = string.Equals(Environment.GetEnvironmentVariable("CUO_ACCEPTANCE_RED"), Name, StringComparison.Ordinal);
		try
		{
			await SaveContinueCycle.LeaveWorldAsync(context, cancellationToken).ConfigureAwait(false);
			savedEnemies.VerifyCut(context, "second entry", live!);
			if (red)
			{
				// The leave rewrites live.cuoz, so the archive is removed after that cut. The
				// backups go too: the reader would otherwise promote one and the red would pass.
				File.Move(live!, aside, overwrite: true);
				if (Directory.Exists(backupFolder))
				{
					Directory.Move(backupFolder, backupAside);
				}

				context.Note("red run: removed the live archive and its backups after the leave cut");
			}

			await context.Session.LeaveMemberSessionAndWorldAsync(cancellationToken).ConfigureAwait(false);
			var secondMark = AcceptanceLog.Mark(context.HostLogPath);
			var second = await SaveContinueCycle.ContinueOnlyAsync(context, cancellationToken).ConfigureAwait(false);
			context.Read("second restored line", TextElement(second));
			Require(second.Contains(liveSource, StringComparison.OrdinalIgnoreCase), "the second entry did not load the same live archive: " + second);
			var secondStored = await SaveContinueCycle.ReadStoredAsync(context, cancellationToken).ConfigureAwait(false);
			var secondGeysers = await ReadRestoredGeysersAsync(context, secondMark, cancellationToken).ConfigureAwait(false);
			var secondBag = await RejoinAndReadMarkerAsync(context, cancellationToken).ConfigureAwait(false);
			var secondNested = await WaitForNestedPairAsync(context, cancellationToken).ConfigureAwait(false);
			Require(SameNestedPair(secondNested, nestedPair), "the second entry changed the nested parent/child ids: " + Raw(secondNested));
			var secondNestedKernel = await context.RecipeAsync("container-read", cancellationToken, ("mode", "host"), ("guest", context.MemberId)).ConfigureAwait(false);
			Require(HasNestedKernelPair(secondNestedKernel, nestedPair), "the second entry lost the nested kernel parent relation: " + Raw(secondNestedKernel));
			context.Read("second entry nested local", secondNested);
			context.Read("second entry nested kernel", secondNestedKernel);
			await savedEnemies.VerifyAsync(context, "second entry", cancellationToken).ConfigureAwait(false);
			context.Read("second entry stored", secondStored);
			context.Read("second entry geysers", secondGeysers);
			context.Read("second entry member bag", secondBag);

			Require(HasItem(secondStored, MemberMarkerLabel, 5), "the second entry lost the stored character: " + Raw(secondStored));
			Require(MarkerInstanceId(secondStored) == storedId, "the second cut reassigned the member's marker ID: " + Raw(secondStored));
			await CheckMemberMarkerIdentityAsync(context, storedId, "second entry", cancellationToken).ConfigureAwait(false);
			var secondHostBag = await context.RecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
			context.Read("second entry host bag", secondHostBag);
			Require(DetailsCopies(secondHostBag, HostMarkerLabel, 3) >= 1, "the second continue did not restore the host's own body from the game's save: " + Raw(secondHostBag));
			Require(DetailsCopies(secondBag, HostMarkerLabel, 3) == 0, "the member's bag carries the host's marker after the second entry: " + Raw(secondBag));
			Require(SameStoredItems(firstStored, secondStored), "the second entry's stored character differs from the first: " + Raw(firstStored) + " then " + Raw(secondStored));
			Require(MarkerCopies(firstBag) == MarkerCopies(secondBag), "the second entry changed the member's stored marker copies: " + MarkerCopies(firstBag) + " then " + MarkerCopies(secondBag));
			Require(SameGeyserTypes(firstGeyserRows, GeyserRows(secondGeysers)), "the second entry's geysers differ from the first: " + Raw(firstGeysers) + " then " + Raw(secondGeysers));
		}
		finally
		{
			if (File.Exists(aside) && !File.Exists(live!))
			{
				File.Move(aside, live!);
			}

			if (Directory.Exists(backupAside))
			{
				if (!Directory.Exists(backupFolder))
				{
					Directory.Move(backupAside, backupFolder);
				}
				else
				{
					foreach (var file in Directory.EnumerateFiles(backupAside))
					{
						File.Move(file, Path.Combine(backupFolder, Path.GetFileName(file)), overwrite: true);
					}

					Directory.Delete(backupAside);
				}
			}
		}
	}

	private static async Task<JsonElement> ReadRestoredGeysersAsync(CaseContext context, long mark, CancellationToken cancellationToken)
	{
		var audit = await AcceptanceLog.WaitAsync(context.HostLogPath, mark, "restored the live world",
			TimeSpan.FromSeconds(40), cancellationToken).ConfigureAwait(false);
		Require(audit is not null, "the Continue did not report applying its world facts");
		context.Note("restore audit: " + audit);
		var table = await ReadGeysersAsync(context, cancellationToken).ConfigureAwait(false);
		Require(GeyserRows(table).Count > 0, "the restored world has no geysers after its world-fact audit: " + Raw(table));
		return table;
	}

	private static async Task<JsonElement> ReadGeysersAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var table = await context.RecipeAsync("geyser-types", cancellationToken).ConfigureAwait(false);
		Require(Boolean(table, "ok"), "the host did not read its geyser table: " + Raw(table));
		return table!.Value;
	}

	private static async Task WaitForGeneratedLayerAsync(CaseContext context, CancellationToken token)
	{
		var budget = Stopwatch.StartNew();
		using var tick = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
		JsonElement? layer;
		do
		{
			layer = await context.RecipeAsync("layer-state", token).ConfigureAwait(false);
			if (Boolean(layer, "worldExists") && !Boolean(layer, "generating") && !Boolean(layer, "regenerating"))
			{
				return;
			}
		} while (budget.Elapsed < TimeSpan.FromSeconds(30) && await tick.WaitForNextTickAsync(token).ConfigureAwait(false));

		throw new AssertionException("the fresh world's native generation did not finish: " + Raw(layer));
	}

	private static async Task<JsonElement> WaitForMarkerAsync(CaseContext context, CancellationToken cancellationToken)
	{
		// The character file is restored before the member's body is re-bound and the item is
		// materialized; a single body-items read right after the rejoin can see an empty
		// bag. Wait for the stored marker itself, then compare the two entries on equal footing.
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
		JsonElement? reading = null;
		while (DateTime.UtcNow < deadline)
		{
			var item = await context.MemberRecipeAsync("body-items", cancellationToken).ConfigureAwait(false);
			reading = item;
			if (item is { } present && MarkerCopies(present) >= 1)
			{
				return present;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		throw new AssertionException("the member's stored marker never reached the rejoin: " + Raw(reading));
	}

	/// <summary>
	/// The host's leave ends the member's session, so the member does not "follow" a restore entered
	/// from the menu; it has to join the restored run as the player does. The stored marker is read
	/// only after that join: the archive character is what the entry has to hand over.
	/// </summary>
	private static async Task<JsonElement> RejoinAndReadMarkerAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var rejoined = await context.Session.EnsureMemberAsync(cancellationToken).ConfigureAwait(false);
		context.Note("member rejoined the restored run: " + rejoined);
		var members = await context.Session.ReadMembersAsync(cancellationToken).ConfigureAwait(false);
		if (members.Length > 0)
		{
			context.UseMember(members[0]);
		}

		return await WaitForMarkerAsync(context, cancellationToken).ConfigureAwait(false);
	}

	private static string MarkerInstanceId(JsonElement? stored)
	{
		var markers = stored!.Value.GetProperty("items").EnumerateArray()
			.Where(item => Text(item, "label") == MemberMarkerLabel && Text(item, "swatch") == "5").ToArray();
		Require(markers.Length == 1, "the archive must carry exactly one member marker: " + stored);
		var id = Text(markers[0], "instanceId");
		Require(id.Length > 0 && id != "0", "the archived member marker has no instance ID: " + markers[0]);
		return id;
	}

	private static async Task CheckMemberMarkerIdentityAsync(CaseContext context, string id, string entry, CancellationToken cancellationToken)
	{
		var body = await context.MemberRecipeAsync("body-marker", cancellationToken,
			("label", MemberMarkerLabel), ("swatch", "5")).ConfigureAwait(false);
		context.Read(entry + " member marker identity", body);
		Require(Boolean(body, "ok") && Text(body, "count") == "1" && Text(body, "instanceId") == id,
			"the member's marker did not adopt the archived instance ID " + id + ": " + body);

		var member = context.MemberId.ToString(CultureInfo.InvariantCulture);
		var kernel = await context.RecipeAsync("container-read", cancellationToken, ("mode", "host"), ("guest", member)).ConfigureAwait(false);
		Require(Boolean(kernel, "ok") && kernel!.Value.TryGetProperty("carried", out _), "the host's carried table was unavailable");
		var owner = kernel!.Value.GetProperty("carried").EnumerateArray()
			.Where(row => Text(row, "id") == id).Select(row => Text(row, "owner")).SingleOrDefault();
		context.Note($"{entry}: archived marker {id} is carried by member {owner} in the host kernel");
		Require(owner == member, "the host kernel did not seat the archived marker under the rejoined member: " + id);
	}

	private static async Task<JsonElement?> FindItemAsync(CaseContext context, CancellationToken cancellationToken)
	{
		foreach (var type in new[] { "bandage", "lantern", "trashbag", "dogfood", "waterbottle" })
		{
			var reading = await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "find")).ConfigureAwait(false);
			if (Boolean(reading, "found") && Text(reading, "slot").Length > 0)
			{
				return reading;
			}
		}

		return await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", "bandage"), ("mode", "create")).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> FindOrCreateMemberItemAsync(CaseContext context, string type, CancellationToken cancellationToken)
	{
		var found = await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "find")).ConfigureAwait(false);
		if (Boolean(found, "found"))
		{
			return found;
		}

		return await context.MemberRecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "create")).ConfigureAwait(false);
	}

	private static async Task<JsonElement?> WaitForNestedPairAsync(CaseContext context, CancellationToken cancellationToken)
	{
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
		JsonElement? last = null;
		while (DateTime.UtcNow < deadline)
		{
			last = await context.MemberRecipeAsync("container-read", cancellationToken, ("mode", "local"), ("guest", "")).ConfigureAwait(false);
			if (NestedPair(last) is not null)
			{
				return last;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
		}

		return last;
	}

	private static (string Parent, string Child)? NestedPair(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } root
			|| !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		foreach (var item in items.EnumerateArray())
		{
			if (!item.TryGetProperty("id", out var parent) || parent.ValueKind != JsonValueKind.String
				|| !item.TryGetProperty("children", out var children) || children.ValueKind != JsonValueKind.Array)
			{
				continue;
			}

			foreach (var child in children.EnumerateArray())
			{
				if (child.TryGetProperty("id", out var childId) && childId.ValueKind == JsonValueKind.String)
				{
					return (parent.GetString() ?? string.Empty, childId.GetString() ?? string.Empty);
				}
			}
		}

		return null;
	}

	private static bool SameNestedPair(JsonElement? reading, (string Parent, string Child)? expected) =>
		expected is not null && NestedPair(reading) is { } actual
		&& actual.Parent == expected.Value.Parent && actual.Child == expected.Value.Child;

	private static bool HasNestedKernelPair(JsonElement? reading, (string Parent, string Child)? expected)
	{
		if (expected is null || reading is not { ValueKind: JsonValueKind.Object } root)
		{
			return false;
		}

		var pair = expected.Value;
		var tableMatch = root.TryGetProperty("table", out var table) && table.ValueKind == JsonValueKind.Array
			&& table.EnumerateArray().Any(row => Text(row, "id") == pair.Parent
				&& row.TryGetProperty("contents", out var contents)
				&& contents.ValueKind == JsonValueKind.Array
				&& contents.EnumerateArray().Any(child => child.ValueKind == JsonValueKind.String && child.GetString() == pair.Child));
		var kernelMatch = root.TryGetProperty("contained", out var contained) && contained.ValueKind == JsonValueKind.Array
			&& contained.EnumerateArray().Any(row => Text(row, "id") == pair.Child && Text(row, "parent") == pair.Parent);
		return tableMatch && kernelMatch;
	}

	/// <summary>The host's own starting item, read from the host's own body.</summary>
	private static async Task<JsonElement?> FindHostItemAsync(CaseContext context, CancellationToken cancellationToken)
	{
		foreach (var type in new[] { "bandage", "lantern", "trashbag", "dogfood", "waterbottle" })
		{
			var reading = await context.RecipeAsync("item-provide", cancellationToken, ("type", type), ("mode", "find")).ConfigureAwait(false);
			if (Boolean(reading, "found") && Text(reading, "slot").Length > 0)
			{
				return reading;
			}
		}

		return await context.RecipeAsync("item-provide", cancellationToken, ("type", "bandage"), ("mode", "create")).ConfigureAwait(false);
	}

	private static string? NewestLive(string saveRoot)
	{
		var lives = Directory.EnumerateFiles(saveRoot, "live.cuoz", SearchOption.AllDirectories).ToArray();
		return lives.Length == 0
			? null
			: lives.OrderByDescending(path => new FileInfo(path).LastWriteTimeUtc).First();
	}

	/// <summary>The stored character's item list as a stable string: type/label/swatch, depth-first order.</summary>
	private static string StoredItems(JsonElement? reading)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
		{
			return string.Empty;
		}

		return string.Join("|", items.EnumerateArray().Select(item =>
		{
			var id = item.TryGetProperty("id", out var idValue) && idValue.ValueKind == JsonValueKind.String ? idValue.GetString() : string.Empty;
			var label = item.TryGetProperty("label", out var labelValue) && labelValue.ValueKind == JsonValueKind.String ? labelValue.GetString() : string.Empty;
			var swatch = item.TryGetProperty("swatch", out var swatchValue) && swatchValue.ValueKind == JsonValueKind.Number ? swatchValue.GetInt32() : -1;
			return id + "/" + label + "/" + swatch;
		}));
	}

	private static bool SameStoredItems(JsonElement? left, JsonElement? right) => string.Equals(StoredItems(left), StoredItems(right), StringComparison.Ordinal);

	/// <summary>How many items in this body carry a given marker: label and swatch in the details string.</summary>
	private static int DetailsCopies(JsonElement? reading, string label, int swatch) =>
		Text(reading, "details").Split('|', StringSplitOptions.RemoveEmptyEntries)
			.Count(entry =>
			{
				var parts = entry.Split(':', 4);
				return parts.Length == 4
					&& string.Equals(parts[2], label, StringComparison.Ordinal)
					&& int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
					&& value == swatch;
			});

	/// <summary>How many items in this body carry this case's member marker.</summary>
	private static int MarkerCopies(JsonElement? reading) => DetailsCopies(reading, MemberMarkerLabel, 5);

	private static bool HasItem(JsonElement? reading, string label, int swatch)
	{
		if (reading is not { ValueKind: JsonValueKind.Object } element || !element.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
		{
			return false;
		}

		foreach (var item in items.EnumerateArray())
		{
			if (item.ValueKind != JsonValueKind.Object)
			{
				continue;
			}

			var itemLabel = item.TryGetProperty("label", out var labelValue) && labelValue.ValueKind == JsonValueKind.String ? labelValue.GetString() : null;
			var itemSwatch = item.TryGetProperty("swatch", out var swatchValue) && swatchValue.ValueKind == JsonValueKind.Number ? swatchValue.GetInt32() : -1;
			if (string.Equals(itemLabel, label, StringComparison.Ordinal) && itemSwatch == swatch)
			{
				return true;
			}
		}

		return false;
	}

	private static JsonElement TextElement(string text) => JsonDocument.Parse("\"" + Escape(text) + "\"").RootElement.Clone();

	private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

	private static string Text(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element && element.TryGetProperty(property, out var value)
			? value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString()
			: string.Empty;

	private static bool Boolean(JsonElement? reading, string property) =>
		reading is { ValueKind: JsonValueKind.Object } element
		&& element.TryGetProperty(property, out var value)
		&& value.ValueKind == JsonValueKind.True;

	private static string Raw(JsonElement? reading) => reading?.ToString() ?? "(null)";

	private static void Require(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidOperationException(message);
		}
	}
}
