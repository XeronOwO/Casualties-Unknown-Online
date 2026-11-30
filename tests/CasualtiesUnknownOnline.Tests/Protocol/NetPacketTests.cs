using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Protocol;

/// <summary>
/// The frame layer: [msgId:1][protobuf payload]. These tests are deliberately
/// transport-free — they lock the wire format contract (the first layer the
/// FakeTransport pipeline builds on) without touching any seam.
/// </summary>
public class NetPacketTests
{
	[Fact]
	public void Encode_WritesMsgIdThenPayload()
	{
		var frame = NetPacket.Encode(NetMsg.Handshake, new HandshakeMsg { Protocol = ProtocolVersion.Current });

		Assert.Equal((byte)NetMsg.Handshake, frame[0]);
		Assert.True(frame.Length > 1, "payload must follow the msgId byte");
	}

	[Fact]
	public void EncodeDecode_RoundTripsMessage()
	{
		var msg = new HandshakeMsg { Protocol = ProtocolVersion.Current };

		var decoded = NetPacket.DecodePayload<HandshakeMsg>(NetPacket.Encode(NetMsg.Handshake, msg));

		Assert.Equal(ProtocolVersion.Current, decoded.Protocol);
	}

	[Fact]
	public void Encode_WithoutPayload_IsSingleByteFrame()
	{
		var frame = NetPacket.Encode(NetMsg.HandshakeAckAck);

		Assert.Equal([(byte)NetMsg.HandshakeAckAck], frame);
	}

	[Fact]
	public void Handshake_PlayerColor_RoundTrips()
	{
		var msg = new HandshakeMsg
		{
			Protocol = ProtocolVersion.Current,
			HasColor = true,
			Color = new NetColorRgbaMsg(0.1f, 0.2f, 0.3f, 1f),
		};

		var decoded = NetPacket.DecodePayload<HandshakeMsg>(NetPacket.Encode(NetMsg.Handshake, msg));

		Assert.True(decoded.HasColor);
		Assert.Equal(0.1f, decoded.Color.R);
		Assert.Equal(0.2f, decoded.Color.G);
		Assert.Equal(0.3f, decoded.Color.B);
		Assert.Equal(1f, decoded.Color.A);
	}

	[Fact]
	public void HandshakeAck_PlayerColor_RoundTrips()
	{
		var msg = new HandshakeAckMsg
		{
			Protocol = ProtocolVersion.Current,
			HasColor = true,
			Color = new NetColorRgbaMsg(0.4f, 0.5f, 0.6f, 1f),
		};

		var decoded = NetPacket.DecodePayload<HandshakeAckMsg>(NetPacket.Encode(NetMsg.HandshakeAck, msg));

		Assert.True(decoded.HasColor);
		Assert.Equal(0.4f, decoded.Color.R);
		Assert.Equal(0.5f, decoded.Color.G);
		Assert.Equal(0.6f, decoded.Color.B);
		Assert.Equal(1f, decoded.Color.A);
	}

	[Fact]
	public void PlayerJoin_PlayerColor_RoundTrips()
	{
		var msg = new PlayerJoinMsg
		{
			GuestSteamId = 77ul,
			HasColor = true,
			Color = new NetColorRgbaMsg(0.7f, 0.8f, 0.9f, 1f),
		};

		var decoded = NetPacket.DecodePayload<PlayerJoinMsg>(NetPacket.Encode(NetMsg.PlayerJoin, msg));

		Assert.True(decoded.HasColor);
		Assert.Equal(0.7f, decoded.Color.R);
		Assert.Equal(0.8f, decoded.Color.G);
		Assert.Equal(0.9f, decoded.Color.B);
		Assert.Equal(1f, decoded.Color.A);
	}

	[Fact]
	public void PlayerColorUpdate_RoundTrips()
	{
		var msg = new PlayerColorUpdateMsg
		{
			SteamId = 42ul,
			HasColor = true,
			Color = new NetColorRgbaMsg(0.2f, 0.6f, 0.8f, 1f),
		};

		var decoded = NetPacket.DecodePayload<PlayerColorUpdateMsg>(NetPacket.Encode(NetMsg.PlayerColorUpdate, msg));

		Assert.Equal(42ul, decoded.SteamId);
		Assert.True(decoded.HasColor);
		Assert.Equal(0.2f, decoded.Color.R);
		Assert.Equal(0.6f, decoded.Color.G);
		Assert.Equal(0.8f, decoded.Color.B);
		Assert.Equal(1f, decoded.Color.A);
	}

	[Fact]
	public void DecodePayload_ZeroValueOmission_RoundTripsToDefault()
	{
		// protobuf-net omits zero values on the wire — a zero field
		// deserializes back to its default. Round-trip of zero must be stable.
		var decoded = NetPacket.DecodePayload<HandshakeMsg>(NetPacket.Encode(NetMsg.Handshake, new HandshakeMsg()));

		Assert.Equal(0, decoded.Protocol);
		Assert.NotNull(decoded.Scene);
	}

	[Fact]
	public void CharacterData_PositionField_RoundTrips()
	{
		// The reconnect restore's leave-spot field (ProtoMember 7): a null
		// position (old-version sender) stays null, a real one round-trips
		// exactly — the restore's position apply depends on it.
		var msg = new CharacterDataMsg { Position = new NetVector2Msg(12.5f, -34.25f) };

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		Assert.NotNull(decoded.Position);
		Assert.Equal(12.5f, decoded.Position.X);
		Assert.Equal(-34.25f, decoded.Position.Y);

		var without = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, new CharacterDataMsg()));
		Assert.Null(without.Position); // the null claim must survive the wire (message field — omitted, decodes to null)
	}

	[Fact]
	public void CharacterData_CargoReadingPreservesPresence()
	{
		foreach (var hasCargo in new bool?[] { true, false, null })
		{
			var decoded = NetPacket.DecodePayload<CharacterDataMsg>(
				NetPacket.Encode(NetMsg.CharacterData, new CharacterDataMsg { HasCargo = hasCargo }));
			Assert.Equal(hasCargo, decoded.HasCargo);
		}
	}

	[Fact]
	public void CharacterData_NativeFields_RoundTripAndDegradeForAnOldSender()
	{
		// S3.4b: the character's native fields (ProtoMember 9) ride the same
		// snapshot the 1 Hz report and the reconnect hand-over use, so a guest's
		// values reach the host's stored character and back. A sender that predates
		// the field leaves a null sub-message, which the restore NAMES rather than
		// reading as zeros.
		var msg = new CharacterDataMsg
		{
			NativeFields = new CharacterNativeFieldsMsg
			{
				LastHappiness = [0.25f, 0.5f, 0.75f],
				CaloriesConsumed = 4100,
				CharacterInfo = [171, 24, 8123, 3],
			},
		};

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		var fields = Assert.IsType<CharacterNativeFieldsMsg>(decoded.NativeFields);
		Assert.Equal([0.25f, 0.5f, 0.75f], fields.LastHappiness);
		Assert.Equal(4100, fields.CaloriesConsumed);
		Assert.Equal([171, 24, 8123, 3], fields.CharacterInfo);

		var without = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, new CharacterDataMsg()));
		Assert.Null(without.NativeFields);
	}

	[Fact]
	public void CraftReport_ZeroValueEnums_RoundTripTransparently()
	{
		// The craft wire discipline: Kind=Craft and Disposition=Destroyed are
		// zero (omitted on the wire by protobuf) — the omission must decode
		// back to the SAME semantic defaults (the default enum value is the
		// semantic default).
		var msg = new CraftReportMsg
		{
			Kind = CraftOperationKind.Craft,
			Entries =
			[
				new CraftEntryMsg
				{
					Disposition = CraftEntryDisposition.Destroyed,
					Item = new CharacterItemMsg { InstanceId = 42, ItemId = "cloth", Condition = 0.5f },
				},
				new CraftEntryMsg
				{
					Disposition = CraftEntryDisposition.Changed,
					Item = new CharacterItemMsg { InstanceId = 43, ItemId = "knife", Condition = 0.6f },
				},
			],
			Products = [new CharacterItemMsg { InstanceId = 44, ItemId = "bandage", Condition = 1f, SlotIndex = 3 }],
		};

		var decoded = NetPacket.DecodePayload<CraftReportMsg>(NetPacket.Encode(NetMsg.CraftReport, msg));

		Assert.Equal(CraftOperationKind.Craft, decoded.Kind);
		Assert.Equal(2, decoded.Entries.Count);
		Assert.Equal(CraftEntryDisposition.Destroyed, decoded.Entries[0].Disposition);
		Assert.Equal(42ul, decoded.Entries[0].Item.InstanceId);
		Assert.Equal(CraftEntryDisposition.Changed, decoded.Entries[1].Disposition);
		Assert.Equal(0.6f, decoded.Entries[1].Item.Condition);
		Assert.Single(decoded.Products);
		Assert.Equal(44ul, decoded.Products[0].InstanceId);
		Assert.Equal(3, decoded.Products[0].SlotIndex);
	}

	[Fact]
	public void RecipeUnlock_IndexZero_RoundTrips()
	{
		// RecipeIndex 0 is a VALID index (blueprints roll Range(0, Count)) —
		// protobuf omits it on the wire, and the omission decodes back to 0.
		var decoded = NetPacket.DecodePayload<RecipeUnlockMsg>(NetPacket.Encode(NetMsg.RecipeUnlock, new RecipeUnlockMsg { RecipeIndex = 0 }));

		Assert.Equal(0, decoded.RecipeIndex);
	}

	[Fact]
	public void DynamiteExplosion_Position_RoundTrips()
	{
		var decoded = NetPacket.DecodePayload<DynamiteExplosionMsg>(NetPacket.Encode(NetMsg.DynamiteExplosion, new DynamiteExplosionMsg
		{
			ItemInstanceId = 777ul,
			Position = new NetVector2Msg(12.5f, -34.25f),
		}));

		Assert.Equal(777ul, decoded.ItemInstanceId);
		Assert.Equal(12.5f, decoded.Position.X);
		Assert.Equal(-34.25f, decoded.Position.Y);
	}

	[Fact]
	public void RadiationLineState_RoundTripsActiveAndTimeGone()
	{
		var msg = new RadiationLineStateMsg { Active = true, TimeGone = 123.5f, Rate = 1.5f, LayerTimeSpent = 3808.75f, MaxTimePerLayer = 10800f };

		var decoded = NetPacket.DecodePayload<RadiationLineStateMsg>(
			NetPacket.Encode(NetMsg.RadiationLineState, msg));

		Assert.True(decoded.Active);
		Assert.Equal(123.5f, decoded.TimeGone);
		// The layer clock and its limit travel with the state so the member's copy is the host's: a decoded 0
		// would put the member back on its own count, which is how it lowered the line alone (2026-11-06).
		Assert.Equal(1.5f, decoded.Rate);
		Assert.Equal(3808.75f, decoded.LayerTimeSpent);
		Assert.Equal(10800f, decoded.MaxTimePerLayer);
	}

	[Fact]
	public void RunFacts_RoundTripsTheClocksAndTheGenerationStamp()
	{
		// Every member is meaningful by itself: the stamp decides whether the layer timer
		// may be applied, the clock is a run total a fresh process does not have, and a
		// value that decoded back as 0 would restart a run's clock on the receiver.
		var decoded = NetPacket.DecodePayload<RunFactsMsg>(NetPacket.Encode(NetMsg.RunFacts, new RunFactsMsg
		{
			RunEpoch = 7UL,
			LayerIndex = 3,
			RunClockBase = 2450.5f,
			LayerTimeSpent = 366.5f,
			MaxTimePerLayer = 600f,
		}));

		Assert.Equal(7UL, decoded.RunEpoch);
		Assert.Equal(3, decoded.LayerIndex);
		Assert.Equal(2450.5f, decoded.RunClockBase);
		Assert.Equal(366.5f, decoded.LayerTimeSpent);
		Assert.Equal(600f, decoded.MaxTimePerLayer);
	}

	[Fact]
	public void RunFacts_DefaultFields_DecodeAsZero()
	{
		// A WIRE-SHAPE assertion, not a writer guarantee: protobuf-net omits default values,
		// so zeros always come back as zeros and this case cannot fail for a protobuf reason.
		// It is kept because it pins the shape the receiver reads — "absent" is not a state of
		// THIS message (the sender refuses to send a clock it never read, and an unreadable
		// capture travels as no message at all), so a zero here is a real zero.
		var decoded = NetPacket.DecodePayload<RunFactsMsg>(
			NetPacket.Encode(NetMsg.RunFacts, new RunFactsMsg { RunEpoch = 1UL }));

		Assert.Equal(0f, decoded.RunClockBase);
		Assert.Equal(0f, decoded.LayerTimeSpent);
		Assert.Equal(0f, decoded.MaxTimePerLayer);
	}

	[Fact]
	public void LayerAdvanceRequest_RoundTripsTheGenerationStamp()
	{
		// The stamp is the whole arbitration key: a request whose generation decoded as
		// "no stamp" or as another layer would be refused by the host, so a member's
		// choice would never become the session's next step.
		var decoded = NetPacket.DecodePayload<LayerAdvanceRequestMsg>(
			NetPacket.Encode(NetMsg.LayerAdvanceRequest, new LayerAdvanceRequestMsg
			{
				Generation = new WorldGenerationMsg { RunEpoch = 9UL, LayerIndex = 4 },
			}));

		Assert.NotNull(decoded.Generation);
		Assert.Equal(9UL, decoded.Generation!.RunEpoch);
		Assert.Equal(4, decoded.Generation.LayerIndex);
	}

	[Fact]
	public void LayerAdvanceRequest_WithoutAStamp_DecodesAsNull()
	{
		// A peer with no committed run baseline sends no stamp at all, and that is the
		// state the host refuses — the shape must survive as "absent", not as zeros.
		var decoded = NetPacket.DecodePayload<LayerAdvanceRequestMsg>(
			NetPacket.Encode(NetMsg.LayerAdvanceRequest, new LayerAdvanceRequestMsg()));

		Assert.Null(decoded.Generation);
	}

	[Fact]
	public void LayerDescent_RoundTripsTheTwiceFlagAndTheGenerationStamp()
	{
		// The member generates the layer the stamp names and advances the number of layers the native step
		// did: a lost twice flag would leave a pod descent one layer short, and a lost stamp would be refused.
		var decoded = NetPacket.DecodePayload<LayerDescentMsg>(
			NetPacket.Encode(NetMsg.LayerDescent, new LayerDescentMsg
			{
				Twice = true,
				Generation = new WorldGenerationMsg { RunEpoch = 11UL, LayerIndex = 5 },
			}));

		Assert.True(decoded.Twice);
		Assert.NotNull(decoded.Generation);
		Assert.Equal(11UL, decoded.Generation!.RunEpoch);
		Assert.Equal(5, decoded.Generation.LayerIndex);
	}

	[Fact]
	public void LayerDescent_WithoutAStamp_DecodesAsNull()
	{
		// A host with no committed run baseline must not announce a descent (it has no layer to name), and
		// the absent stamp is what the member refuses — the shape must survive as "absent", not as zeros.
		var decoded = NetPacket.DecodePayload<LayerDescentMsg>(
			NetPacket.Encode(NetMsg.LayerDescent, new LayerDescentMsg { Twice = false }));

		Assert.False(decoded.Twice);
		Assert.Null(decoded.Generation);
	}

	[Fact]
	public void WorldJoin_RunEpoch_RoundTrips()
	{
		// The identity a member validates its checkpoint sets against: a value that
		// decoded back as 0 would leave the member with nothing to refuse a straggler
		// set against, and one that decoded as another run would refuse the live set.
		// The promise bit is what makes the receiver hold its generation until the
		// announced baseline set restores; decoded back as false it would regenerate
		// from its own stale baseline instead.
		var decoded = NetPacket.DecodePayload<WorldJoinMsg>(NetPacket.Encode(NetMsg.WorldJoin, new WorldJoinMsg
		{
			IsTutorial = false,
			RunEpoch = 4UL,
			RunBaselineFollows = true,
		}));

		Assert.Equal(4UL, decoded.RunEpoch);
		Assert.True(decoded.RunBaselineFollows);
	}

	[Fact]
	public void BlockDamageSnapshot_AnswersReportTrue_RoundTrips()
	{
		// The answer flag is what lets the receiver clear its outstanding
		// contribution: a true that decodes back to false leaves the reporter
		// re-reporting a cell this host already accounted for.
		var decoded = NetPacket.DecodePayload<BlockDamageSnapshotMsg>(NetPacket.Encode(NetMsg.BlockDamageSnapshot, new BlockDamageSnapshotMsg
		{
			Entries = [new BlockDamageEntryMsg { X = 5, Y = 7, Damage = 20f }],
			AnswersReport = true,
		}));

		Assert.True(decoded.AnswersReport, "AnswersReport=true must round-trip");
		Assert.Equal(20f, Assert.Single(decoded.Entries).Damage);
	}

	[Fact]
	public void BlockDamageSnapshot_OriginZeroDamage_RoundTrips()
	{
		// X/Y are ints and Damage is a float — protobuf's zero omission decodes
		// an omitted 0 back to the SAME 0, so a cell at the origin with zero
		// accumulated damage is the round-trip's boundary case.
		var msg = new BlockDamageSnapshotMsg
		{
			Entries =
			[
				new BlockDamageEntryMsg { X = 0, Y = 0, Damage = 0f },
				new BlockDamageEntryMsg { X = 12, Y = -34, Damage = 73.5f },
			],
		};

		var decoded = NetPacket.DecodePayload<BlockDamageSnapshotMsg>(NetPacket.Encode(NetMsg.BlockDamageSnapshot, msg));

		Assert.False(decoded.AnswersReport, "the periodic / world-entry snapshot is state, and its false default is what a third party's outstanding entry relies on");
		Assert.Equal(2, decoded.Entries.Count);
		Assert.Equal(0, decoded.Entries[0].X);
		Assert.Equal(0, decoded.Entries[0].Y);
		Assert.Equal(0f, decoded.Entries[0].Damage);
		Assert.Equal(12, decoded.Entries[1].X);
		Assert.Equal(-34, decoded.Entries[1].Y);
		Assert.Equal(73.5f, decoded.Entries[1].Damage);
	}

	[Fact]
	public void BlockDamaged_MetalBonusTrue_RoundTrips()
	{
		// The ×10 metallic-block multiplier depends on this flag crossing the
		// wire — a false omission decodes back to false, a true must survive.
		var decoded = NetPacket.DecodePayload<BlockDamagedMsg>(NetPacket.Encode(NetMsg.BlockDamaged, new BlockDamagedMsg
		{
			X = 3,
			Y = -4,
			Damage = 10f,
			MetalBonus = true,
		}));

		Assert.True(decoded.MetalBonus, "MetalBonus=true must round-trip");
	}

	[Fact]
	public void BlockDamaged_CellAndContribution_RoundTrip()
	{
		// The cell is the report's identity and the contribution is what the
		// per-sender accounting resolves: a dropped cell or a dropped contribution
		// (0 is also the "no contribution" marker, so its default hides a wiring
		// mistake) makes the receiver account the hit wrongly.
		var decoded = NetPacket.DecodePayload<BlockDamagedMsg>(NetPacket.Encode(NetMsg.BlockDamaged, new BlockDamagedMsg
		{
			X = -12,
			Y = 34,
			Damage = 0f,
			Contribution = 21.5f,
			Generation = new WorldGenerationMsg { RunEpoch = 7, LayerIndex = 2 },
		}));

		Assert.True(decoded.X == -12 && decoded.Y == 34,
			$"the block cell must round-trip, got ({decoded.X},{decoded.Y})");
		Assert.Equal(21.5f, decoded.Contribution);
		Assert.False(decoded.MetalBonus, "a contribution is already in accumulated units — no multiplier rides along");
		Assert.True(decoded.Generation is { RunEpoch: 7, LayerIndex: 2 }, "the generation stamp must survive the wire");
	}

	[Fact]
	public void WorldTime_NormalZero_RoundTrips()
	{
		// WorldTimeSpeed.Normal is 0 and omitted by protobuf-net — the omission
		// must decode back to the SAME semantic default (Normal).
		var decoded = NetPacket.DecodePayload<WorldTimeMsg>(NetPacket.Encode(NetMsg.WorldTime, new WorldTimeMsg { Speed = WorldTimeSpeed.Normal }));

		Assert.Equal(WorldTimeSpeed.Normal, decoded.Speed);
	}

	[Fact]
	public void WorldTimeRequest_Fast_RoundTrips()
	{
		var decoded = NetPacket.DecodePayload<WorldTimeRequestMsg>(NetPacket.Encode(NetMsg.WorldTimeRequest, new WorldTimeRequestMsg { Speed = WorldTimeSpeed.Fast }));

		Assert.Equal(WorldTimeSpeed.Fast, decoded.Speed);
	}

	[Fact]
	public void EntitySpawned_CrystalEnemyTint_RoundTrips()
	{
		// The live creation command carries the exact trigger-side post-SetColor
		// color + light intensity (CrystalMimic.cs:32/46) AND the recovery-
		// ownership flag (the enemy domain owns animal recovery); a receiver
		// must see the same values after the wire round-trip — a lost tint
		// would make the fresh copy colorless, a lost flag would re-enter the
		// world-entity recovery tables and resurrect a moved animal.
		var msg = new EntitySpawnedMsg
		{
			Id = "crystalenemy",
			Position = new NetVector2Msg(10f, 20f),
			HasEnemyTint = true,
			EnemyTintColor = new NetColorRgbaMsg(0.25f, 0.5f, 0.75f, 1f),
			EnemyLightIntensity = 0.8f,
			IsAnimal = true,
		};

		var decoded = NetPacket.DecodePayload<EntitySpawnedMsg>(NetPacket.Encode(NetMsg.EntitySpawned, msg));

		Assert.True(decoded.HasEnemyTint);
		Assert.Equal(0.25f, decoded.EnemyTintColor.R);
		Assert.Equal(0.5f, decoded.EnemyTintColor.G);
		Assert.Equal(0.75f, decoded.EnemyTintColor.B);
		Assert.Equal(1f, decoded.EnemyTintColor.A);
		Assert.Equal(0.8f, decoded.EnemyLightIntensity);
		Assert.True(decoded.IsAnimal);
	}

	[Fact]
	public void EntitySpawned_CreationToken_RoundTrips()
	{
		// The creation-instance token is the recovery identity: two identical
		// prefabs created in one cell stay distinct, and a re-report or a
		// snapshot must carry the SAME token end to end — a lost token would
		// collapse them back into one creation.
		var msg = new EntitySpawnedMsg
		{
			Id = "turret",
			Position = new NetVector2Msg(5.2f, 7.2f),
			CreatorSteamId = 76561198000000001ul,
			CreationSequence = 42,
		};

		var decoded = NetPacket.DecodePayload<EntitySpawnedMsg>(NetPacket.Encode(NetMsg.EntitySpawned, msg));

		Assert.Equal(76561198000000001ul, decoded.CreatorSteamId);
		Assert.Equal(42u, decoded.CreationSequence);
		Assert.True(decoded.HasCreationToken);
	}

	[Fact]
	public void RuntimeEntitySnapshot_EntriesAndAnimalKeys_RoundTrip()
	{
		// The snapshot carries the materializable creations AND the animal keys
		// the host accepted for acknowledgement only — a lost animal key would
		// leave the creating guest re-reporting every 60 s, a key mistaken for
		// an entry would materialize a second animal next to the enemy
		// domain's copy.
		var msg = new RuntimeEntitySnapshotMsg
		{
			Entries =
			[
				new EntitySpawnedMsg
				{
					Id = "keypad",
					Position = new NetVector2Msg(1.5f, -2.5f),
					KeypadCode = "4321",
					CreatorSteamId = 2001,
					CreationSequence = 7,
				},
			],
			AcceptedAnimalKeys =
			[
				new RuntimeEntityKeyMsg
				{
					Id = "crystalenemy",
					CellX = 4,
					CellY = -5,
					CreatorSteamId = 2001,
					CreationSequence = 9,
				},
			],
		};

		var decoded = NetPacket.DecodePayload<RuntimeEntitySnapshotMsg>(NetPacket.Encode(NetMsg.RuntimeEntitySnapshot, msg));

		var entry = Assert.Single(decoded.Entries);
		Assert.Equal("keypad", entry.Id);
		Assert.Equal(1.5f, entry.Position.X);
		Assert.Equal(-2.5f, entry.Position.Y);
		Assert.Equal("4321", entry.KeypadCode);
		Assert.Equal(2001ul, entry.CreatorSteamId);
		Assert.Equal(7u, entry.CreationSequence);

		var animalKey = Assert.Single(decoded.AcceptedAnimalKeys);
		Assert.Equal("crystalenemy", animalKey.Id);
		Assert.Equal(4, animalKey.CellX);
		Assert.Equal(-5, animalKey.CellY);
		Assert.Equal(2001ul, animalKey.CreatorSteamId);
		Assert.Equal(9u, animalKey.CreationSequence);
	}

	[Fact]
	public void RuntimeEntityRejected_CreationKeyAndReason_RoundTrip()
	{
		// The rejection carries the CREATION key — never a position: the round
		// trip takes time and the reporter's copy may have moved or been used
		// before it arrives. A lost key would leave the pending re-report alive
		// and the local copy in place, which is exactly the unowned creation this
		// message exists to end.
		var msg = new RuntimeEntityRejectedMsg
		{
			Key = new RuntimeEntityKeyMsg
			{
				Id = "modcrate",
				CellX = -12,
				CellY = 34,
				CreatorSteamId = 76561198000000042ul,
				CreationSequence = 17,
			},
			Reason = RuntimeEntityRejectReason.PrefabUnavailable,
		};

		var decoded = NetPacket.DecodePayload<RuntimeEntityRejectedMsg>(NetPacket.Encode(NetMsg.RuntimeEntityRejected, msg));

		Assert.Equal("modcrate", decoded.Key.Id);
		Assert.Equal(-12, decoded.Key.CellX);
		Assert.Equal(34, decoded.Key.CellY);
		Assert.Equal(76561198000000042ul, decoded.Key.CreatorSteamId);
		Assert.Equal(17u, decoded.Key.CreationSequence);
		Assert.Equal(RuntimeEntityRejectReason.PrefabUnavailable, decoded.Reason);
	}

	[Fact]
	public void EnemySpawnEntry_CrystalEnemyTint_RoundTrips()
	{
		// The late-joiner backfill entry mirrors the live EntitySpawned tint; a
		// fresh member materializes the copy and must paint it with the exact
		// host-captured color, not a per-side-random re-roll.
		var msg = new EnemySnapshotMsg
		{
			RuntimeSpawns =
			[
				new EnemySpawnEntryMsg
				{
					Id = new NetworkEntityIdMsg { Epoch = 1, Counter = 2, Generation = 0 },
					PrefabId = "crystalenemy",
					HasTint = true,
					TintColor = new NetColorRgbaMsg(0.1f, 0.2f, 0.3f, 1f),
					LightIntensity = 0.65f,
				},
			],
		};

		var decoded = NetPacket.DecodePayload<EnemySnapshotMsg>(NetPacket.Encode(NetMsg.EnemySnapshot, msg));

		var entry = Assert.Single(decoded.RuntimeSpawns);
		Assert.True(entry.HasTint);
		Assert.Equal(0.1f, entry.TintColor.R);
		Assert.Equal(0.2f, entry.TintColor.G);
		Assert.Equal(0.3f, entry.TintColor.B);
		Assert.Equal(1f, entry.TintColor.A);
		Assert.Equal(0.65f, entry.LightIntensity);
	}

	[Fact]
	public void EnemySpawnEntry_CreationKey_RoundTrips()
	{
		// The backfill identity must survive the wire byte-for-byte: the
		// late-joiner stamps its materialized copy with it, and a surviving live
		// re-report binds by that key (no positional fallback exists any more).
		var msg = new EnemySnapshotMsg
		{
			RuntimeSpawns =
			[
				new EnemySpawnEntryMsg
				{
					Id = new NetworkEntityIdMsg { Epoch = 1, Counter = 2, Generation = 0 },
					PrefabId = "cavetick",
					CreationKey = new RuntimeEntityKeyMsg
					{
						Id = "cavetick",
						CellX = -13,
						CellY = 466,
						CreatorSteamId = 2001,
						CreationSequence = 7,
					},
				},
			],
		};

		var decoded = NetPacket.DecodePayload<EnemySnapshotMsg>(NetPacket.Encode(NetMsg.EnemySnapshot, msg));

		var entry = Assert.Single(decoded.RuntimeSpawns);
		Assert.NotNull(entry.CreationKey);
		Assert.Equal("cavetick", entry.CreationKey.Id);
		Assert.Equal(-13, entry.CreationKey.CellX);
		Assert.Equal(466, entry.CreationKey.CellY);
		Assert.Equal(2001ul, entry.CreationKey.CreatorSteamId);
		Assert.Equal(7u, entry.CreationKey.CreationSequence);
	}

	[Fact]
	public void TrapLayoutEntry_CreationKey_RoundTrips()
	{
		// A runtime-created trap's layout entry carries the host-scanned creation
		// identity so the guest's materialized copy holds it; a generation-time
		// trap carries null.
		var msg = new TrapLayoutSnapshotMsg
		{
			Entries =
			[
				new TrapLayoutEntryMsg
				{
					Kind = EntityEventKind.BearTrapClamped,
					X = 3.5f,
					Y = -9.25f,
					PrefabName = "beartrap",
					CreationKey = new RuntimeEntityKeyMsg
					{
						Id = "beartrap",
						CellX = 3,
						CellY = -10,
						CreatorSteamId = 2002,
						CreationSequence = 11,
					},
				},
				new TrapLayoutEntryMsg { Kind = EntityEventKind.MinePressed, X = 1f, Y = 2f, PrefabName = "mine" },
			],
		};

		var decoded = NetPacket.DecodePayload<TrapLayoutSnapshotMsg>(NetPacket.Encode(NetMsg.TrapLayoutSnapshot, msg));

		Assert.Equal(2, decoded.Entries.Count);
		var runtime = decoded.Entries[0];
		Assert.NotNull(runtime.CreationKey);
		Assert.Equal("beartrap", runtime.CreationKey.Id);
		Assert.Equal(3, runtime.CreationKey.CellX);
		Assert.Equal(-10, runtime.CreationKey.CellY);
		Assert.Equal(2002ul, runtime.CreationKey.CreatorSteamId);
		Assert.Equal(11u, runtime.CreationKey.CreationSequence);
		Assert.Null(decoded.Entries[1].CreationKey);
	}

	[Fact]
	public void CharacterHealth_FaceLatchPresentation_RoundTrips()
	{
		// The 1 Hz character snapshot carries the owner's body-level
		// FacialExpression latches (disfigured/eye loss), the random
		// disfigurement head index and the long-run heal presentation timers
		// so a remote clone can render the same face sprites as its owner.
		var msg = new CharacterDataMsg
		{
			Health = new CharacterHealthMsg
			{
				Disfigured = true,
				EyeGone = true,
				BothEyesGone = true,
				DisfiguredIndex = 2,
				DisfiguredTimeFullSkin = 123.5f,
				EyeTimeHealed = 456.25f,
				HeadMouth = HeadMouthState.Open,
				EatTime = 0.75f,
			},
		};

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		Assert.True(decoded.Health!.Disfigured);
		Assert.True(decoded.Health.EyeGone);
		Assert.True(decoded.Health.BothEyesGone);
		Assert.Equal(2, decoded.Health.DisfiguredIndex);
		Assert.Equal(123.5f, decoded.Health.DisfiguredTimeFullSkin);
		Assert.Equal(456.25f, decoded.Health.EyeTimeHealed);
		Assert.Equal(HeadMouthState.Open, decoded.Health.HeadMouth);
		Assert.Equal(0.75f, decoded.Health.EatTime);
	}

	[Fact]
	public void CharacterHealth_LegSpeedMult_RoundTrips()
	{
		// The 1 Hz character snapshot carries the owner's computed leg-speed
		// multiplier so the remote render proxy can reproduce the
		// weakness/slouch CrouchAmount input (severe sleepiness postures).
		var msg = new CharacterDataMsg
		{
			Health = new CharacterHealthMsg
			{
				LegSpeedMult = 0.31f,
			},
		};

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		Assert.Equal(0.31f, decoded.Health!.LegSpeedMult);
	}

	[Fact]
	public void CharacterHealth_TotalBleedSpeed_RoundTrips()
	{
		// The host-owned total bleeding speed rides the 1 Hz snapshot as the third owned value; a
		// silent field drop would leave the host clone's value out of every restore and reconnect.
		var msg = new CharacterDataMsg
		{
			Health = new CharacterHealthMsg { BloodVolume = 55f, TotalBleedSpeed = 0.42f },
		};

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		Assert.Equal(55f, decoded.Health!.BloodVolume);
		Assert.Equal(0.42f, decoded.Health.TotalBleedSpeed);
	}

	[Fact]
	public void PlayerVitalsRow_RoundTripsAllThreeOwnedValuesAndTheRefusalAnswer()
	{
		var msg = new PlayerVitalsMsg
		{
			SteamId = 77,
			BloodVolume = 42f,
			TotalBleedSpeed = 0.25f,
			RefusedField = "health.BloodViscosity",
			Limbs = [new PlayerLimbBleedMsg { Index = 2, BleedAmount = 3.5f }],
		};

		var decoded = NetPacket.DecodePayload<PlayerVitalsMsg>(NetPacket.Encode(NetMsg.PlayerVitals, msg));

		Assert.Equal(77UL, decoded.SteamId);
		Assert.Equal(42f, decoded.BloodVolume);
		Assert.Equal(0.25f, decoded.TotalBleedSpeed);
		Assert.Equal("health.BloodViscosity", decoded.RefusedField);
		Assert.Single(decoded.Limbs);
		Assert.Equal(2, decoded.Limbs[0].Index);
		Assert.Equal(3.5f, decoded.Limbs[0].BleedAmount);
	}

	[Fact]
	public void CharacterData_EveryFieldFamily_RoundTrips()
	{
		// Moved here from the retired character-data disk suite (S4.1): that store was the only
		// place a FULL CharacterDataMsg went through the protobuf codec, so deleting it would
		// have left skills, limb component states, nested container contents, liquid stacks and
		// the hand slot with no round-trip coverage at all. The wire is the same codec and the
		// same DTO, and HandSlot is the field with a documented 0-is-valid +1 encoding
		// (CharacterDataMsg.cs, CharacterDataCapture), i.e. exactly the kind that regresses
		// silently.
		var msg = new CharacterDataMsg
		{
			OwnerSteamId = 42UL,
			HandSlot = 3,
			Position = new NetVector2Msg(12.5f, 34.75f),
			Respawn = true,
			Generation = new WorldGenerationMsg { RunEpoch = 9, LayerIndex = 4 },
			Skills = new CharacterSkillsMsg
			{
				Strength = 7,
				Resistance = 3,
				Intelligence = 5,
				ExpStrength = 12.5f,
				ExpResistance = 4.25f,
				ExpIntelligence = 9.75f,
			},
			Health = new CharacterHealthMsg
			{
				BloodVolume = 5.1f,
				Hunger = 61.5f,
				Shock = 20f,
				SepticShock = 3f,
				EyePanicTime = 0.5f,
				HorrifiedLevel = 2f,
				Alive = true,
				Conscious = true,
				Disfigured = true,
				EyeGone = true,
				BothEyesGone = true,
				DisfiguredIndex = 2,
				DisfiguredTimeFullSkin = 123.5f,
				EyeTimeHealed = 456.25f,
			},
			Limbs =
			[
				new CharacterLimbMsg
				{
					Index = 0,
					SkinHealth = 80f,
					MuscleHealth = 70f,
					Broken = true,
					Infected = true,
					BleedAmount = 1.5f,
					Pain = 12f,
					Shrapnel = 2,
					HasProsthetic = true,
					ProstheticItemId = "peglimb",
					ProstheticMaxHoles = 10,
					ProstheticDestroyItem = "woodscraps",
					ProstheticAppearancePath = "Sprites/peglimboverlay",
					Components =
					[
						new ComponentStateMsg
						{
							TypeName = "SplintLimb",
							Fields = [new ComponentFieldMsg { Name = "condition", Kind = 1, FloatValue = 0.5f }],
						},
					],
				},
			],
			Items =
			[
				new CharacterItemMsg
				{
					InstanceId = 4242UL,
					ItemId = "backpack",
					Condition = 0.75f,
					Favourited = true,
					SlotIndex = 2,
					Contents =
					[
						new CharacterItemMsg { InstanceId = 4243UL, ItemId = "dogfood", Condition = 1f },
					],
					Liquids = [new LiquidStackMsg { LiquidId = "water", Amount = 0.6f }],
				},
			],
		};

		var decoded = NetPacket.DecodePayload<CharacterDataMsg>(NetPacket.Encode(NetMsg.CharacterData, msg));

		Assert.Equal(42UL, decoded.OwnerSteamId);
		Assert.Equal(3, decoded.HandSlot);
		Assert.Equal(12.5f, decoded.Position!.X);
		Assert.Equal(34.75f, decoded.Position.Y);
		Assert.True(decoded.Respawn, "the respawn flag must survive the round-trip");
		Assert.Equal(9UL, decoded.Generation!.RunEpoch);
		Assert.Equal(4, decoded.Generation.LayerIndex);
		Assert.Equal(7, decoded.Skills!.Strength);
		Assert.Equal(9.75f, decoded.Skills.ExpIntelligence);
		Assert.Equal(61.5f, decoded.Health!.Hunger);
		Assert.True(decoded.Health.Disfigured, "the disfigured latch must survive the round-trip");
		Assert.True(decoded.Health.EyeGone, "the eyeGone latch must survive the round-trip");
		Assert.True(decoded.Health.BothEyesGone, "the bothEyesGone latch must survive the round-trip");
		Assert.Equal(2, decoded.Health.DisfiguredIndex);
		Assert.Equal(123.5f, decoded.Health.DisfiguredTimeFullSkin);
		Assert.Equal(456.25f, decoded.Health.EyeTimeHealed);
		var limb = Assert.Single(decoded.Limbs);
		Assert.True(limb.HasProsthetic);
		Assert.Equal("peglimb", limb.ProstheticItemId);
		Assert.Equal(10, limb.ProstheticMaxHoles);
		Assert.Equal("woodscraps", limb.ProstheticDestroyItem);
		Assert.Equal("Sprites/peglimboverlay", limb.ProstheticAppearancePath);
		Assert.True(limb.Broken, "the limb bool must survive the round-trip");
		Assert.Equal(12f, limb.Pain);
		Assert.Equal(2, limb.Shrapnel);
		var component = Assert.Single(limb.Components);
		Assert.Equal("SplintLimb", component.TypeName);
		var field = Assert.Single(component.Fields);
		Assert.Equal("condition", field.Name);
		Assert.Equal(0.5f, field.FloatValue);
		var item = Assert.Single(decoded.Items);
		Assert.Equal(4242UL, item.InstanceId);
		Assert.Equal("backpack", item.ItemId);
		Assert.True(item.Favourited);
		Assert.Equal(2, item.SlotIndex);
		var nested = Assert.Single(item.Contents);
		Assert.Equal(4243UL, nested.InstanceId);
		Assert.Equal("dogfood", nested.ItemId);
		var liquid = Assert.Single(item.Liquids);
		Assert.Equal("water", liquid.LiquidId);
		Assert.Equal(0.6f, liquid.Amount);
	}
}
