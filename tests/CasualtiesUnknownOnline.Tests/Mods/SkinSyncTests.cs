extern alias GameRef;

using Body = GameRef::Body;
using Limb = GameRef::Limb;
using FacialExpression = GameRef::FacialExpression;
using WoundView = GameRef::WoundView;
using BleedParticle = GameRef::BleedParticle;
using Image = GameRef::UnityEngine.UI.Image;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.BulkTransfer.Core;
using SkinSyncMod;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class SkinSyncTests
{
	[Theory]
	[InlineData(0, 0)]
	[InlineData(9, 9)]
	[InlineData(5, 3)]
	public void ThumbnailRetainsThePixelGridAtCanvasEdges(int x, int y)
	{
		var source = new byte[400];
		Assert.Same(SkinPicture.Empty, SkinPicture.Crop(source, 10));
		var pixel = 4 * (y * 10 + x);
		source[pixel] = 73;
		source[pixel + 3] = 255;
		var crop = SkinPicture.Crop(source, 10);
		Assert.Equal(3, crop.Edge);
		Assert.Equal(36, crop.Pixels.Length);
		Assert.Equal(73, crop.Pixels.Single(value => value == 73));
		Assert.Equal(255, crop.Pixels.Single(value => value == 255));
	}

	[Fact]
	public void OptionalManifestAndNativeHooksMatchTheReferencedGame()
	{
		var registry = new ModRegistry(NullLogger<ModRegistry>.Instance);
		var found = Assert.Single(registry.Discover([typeof(SkinMod).Assembly]));
		Assert.Equal("skin_sync", found.Manifest.Id);
		Assert.Equal(NetworkMode.Cosmetic, found.Manifest.NetworkMode);
		Assert.Equal(ModPermission.AccessNativeApi | ModPermission.SendNetworkMessage, found.Manifest.Permissions);
		Assert.DoesNotContain(typeof(SkinMod).Assembly.GetReferencedAssemblies(),
			assembly => assembly.Name!.Contains("Together", StringComparison.OrdinalIgnoreCase));

		var hooks = new (Type Type, string Method)[]
		{
			(typeof(Body), "Awake"), (typeof(Body), nameof(Body.DoFurTuft)),
			(typeof(Limb), "Awake"), (typeof(FacialExpression), "Start"),
			(typeof(WoundView), "Start"), (typeof(WoundView), nameof(WoundView.UpdateView)),
			(typeof(WoundView), nameof(WoundView.AddImageToLimb)), (typeof(BleedParticle), "Update"),
		};
		foreach (var (type, method) in hooks)
		{
			var target = Assert.Single(type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
				BindingFlags.Instance | BindingFlags.DeclaredOnly), candidate => candidate.Name == method);
			if (method == nameof(WoundView.AddImageToLimb))
			{
				Assert.Equal(typeof(Limb), target.GetParameters()[0].ParameterType);
				Assert.Equal(typeof(Image), target.ReturnType);
			}
		}
	}

	private sealed class RoomPair
	{
		internal readonly SkinRoom A;
		internal readonly SkinRoom B;
		internal readonly Dictionary<string, byte[]> Assets = [];
		internal readonly Dictionary<ulong, (string Key, SkinSyncSettings Settings)> Shown = [];
		internal readonly List<byte[]> Sent = [];
		internal Func<byte[], bool> Drop = _ => false;
		private double _now;
		internal int Copies;

		internal RoomPair()
		{
			A = new SkinRoom((_, frame) =>
			{
				Sent.Add(frame);
				if (!Drop(frame))
				{
					B!.Receive(1, frame);
				}
			}, _ => false, (_, _, _) => { }, (_, _) => { });
			B = new SkinRoom((_, frame) => A.Receive(2, frame), Assets.ContainsKey,
				(id, key, options) =>
				{
					if (key == null)
					{
						Shown.Remove(id);
					}
					else
					{
						Shown[id] = (key, options!);
					}
				}, (key, data) =>
				{
					Copies++;
					Assets.Add(key, data);
					B!.Decoded(key, true);
				});
		}

		internal void Join()
		{
			A.Join(2);
			B.Join(1);
		}

		internal void Tick(int steps)
		{
			for (var i = 0; i < steps; ++i)
			{
				_now += 0.12;
				A.Tick(_now);
				B.Tick(_now);
			}
		}
	}

	private static byte[] Options(bool tail = true)
	{
		var settings = new SkinSyncSettings();
		settings.Tail.Enabled = tail;
		return SkinOptionsCodec.Encode(settings);
	}

	[Fact]
	public void LateJoinRecoversAMissingSliceAndSharesOneTextureWithIndependentWearerOptions()
	{
		var room = new RoomPair();
		var bytes = new byte[BulkTransferPolicy.DefaultChunkBytes * 10 + 13];
		new Random(1).NextBytes(bytes);
		room.A.Publish(bytes, Options());
		room.Tick(10);
		Assert.Empty(room.Sent);
		var lost = false;
		room.Drop = f => f[1] == 3 && f[10] == 1 && !lost && (lost = true);
		room.Join();
		room.Tick(100);
		Assert.True(lost);
		Assert.Equal(bytes, Assert.Single(room.Assets).Value);
		Assert.True(room.Shown[1].Settings.Tail.Enabled);
		Assert.Equal(2, room.Sent.Count(f => f[1] == 3 && f[10] == 1));
		Assert.Single(room.Sent, f => f[1] == 3 && f[10] == 0);
		room.B.Join(3);
		room.B.Receive(3, room.Sent.First());
		room.A.Publish(bytes, Options(false));
		room.Tick(10);
		Assert.False(room.Shown[1].Settings.Tail.Enabled);
		Assert.True(room.Shown[3].Settings.Tail.Enabled);
		Assert.Equal(1, room.Copies);
		room.B.Leave(1);
		Assert.True(room.B.Uses(BulkSender.Hash(bytes)));
		room.B.Clear();
		Assert.False(room.B.Uses(BulkSender.Hash(bytes)));
		Assert.Empty(room.Shown);
	}

	[Fact]
	public void StaleDataAfterSwitchRestoreAndDepartureCannotReapplyASkin()
	{
		var room = new RoomPair();
		room.Join();
		room.A.Publish(new byte[70000], Options());
		room.Drop = f => f[1] == 3;
		room.Tick(6);
		var old = room.Sent.ToArray();
		Assert.Equal(1, room.B.Receivers);
		room.Drop = _ => false;
		room.A.Publish([4, 5, 6], Options());
		room.Tick(10);
		foreach (var frame in old.Reverse())
		{
			room.B.Receive(1, frame);
		}
		Assert.Equal(BulkSender.Hash([4, 5, 6]), room.Shown[1].Key);
		Assert.Equal(0, room.B.Receivers);
		room.Drop = _ => true;
		room.A.Publish([], []);
		room.Tick(3);
		Assert.Single(room.Shown);
		room.Drop = _ => false;
		room.Tick(200);
		Assert.Empty(room.Shown);
		room.B.Leave(1);
		foreach (var frame in room.Sent)
		{
			room.B.Receive(1, frame);
		}
		Assert.Equal(0, room.B.Pending);
		Assert.Empty(room.Shown);
		room.Join();
		room.Tick(5);
		Assert.Empty(room.Shown);
	}

	[Fact]
	public void InvalidOrOverBudgetTransfersNeverReachTheDecoder()
	{
		var room = new RoomPair();
		room.Join();
		Assert.Throws<InvalidDataException>(() => room.A.Publish(new byte[SkinBundle.ByteLimit + 1], Options()));
		room.A.Publish([1, 2], Options());
		room.Drop = frame =>
		{
			if (frame[1] == 3)
			{
				frame[^1] ^= 1;
			}
			return false;
		};
		room.Tick(20);
		Assert.Equal(1, room.B.Rejected);
		Assert.Empty(room.Assets);
		room.B.Receive(1, room.Sent.First()[..11]);
		room.B.Receive(1, new byte[SkinBundle.FileLimit]);
		Assert.Equal(0, room.B.Receivers);
		Assert.Empty(room.Shown);
	}

	[Fact]
	public void ReceiveWindowIsBoundedAndLateDecodeAfterLeaveDoesNotDisplay()
	{
		var shown = 0;
		var target = new SkinRoom((_, _) => { }, _ => false, (_, key, _) => shown += key == null ? 0 : 1, (_, _) => { });
		for (ulong id = 1; id <= 12; id++)
		{
			var peer = new SkinRoom((_, data) => target.Receive(id, data), _ => false, (_, _, _) => { }, (_, _) => { });
			peer.Publish([(byte)id], Options());
			target.Join(id);
			peer.Join(20);
			peer.Tick(0);
		}
		for (var i = 0; i < 20; ++i)
		{
			target.Tick(i * 0.12);
		}
		Assert.Equal(4, target.Receivers);
		target.Clear();
		target.Decoded(BulkSender.Hash([1]), true);
		Assert.Equal(0, target.Receivers);
		Assert.Equal(0, shown);
	}

	[Fact]
	public void LocalLibraryStripsNamesMetadataAndUnrelatedFilesAndDecodesInMemory()
	{
		var root = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var dir = Path.Combine(root, "private-folder");
		Directory.CreateDirectory(Path.Combine(dir, "Body"));
		Directory.CreateDirectory(Path.Combine(dir, "Menu"));
		Directory.CreateDirectory(Path.Combine(dir, "WoundView"));
		try
		{
			using var png = typeof(SkinRoom).Assembly.GetManifestResourceStream("skin.png")!;
			using var output = new MemoryStream();
			png.CopyTo(output);
			var image = output.ToArray();
			byte[] annotated = [.. image[..33], 0, 0, 0, 6, .. "tEXtsecret"u8, 0, 0, 0, 0, .. image[33..], .. "private"u8];
			File.WriteAllBytes(Path.Combine(dir, "Body", "head.png"), annotated);
			File.WriteAllBytes(Path.Combine(dir, "Menu", "torso.png"), image);
			File.WriteAllBytes(Path.Combine(dir, "WoundView", "unrelated.png"), image);
			File.WriteAllText(Path.Combine(dir, "notes.txt"), "secret");
			File.WriteAllText(Path.Combine(dir, "baseSizes.json"), "{\"entries\":{\"head\":[2,4],\"secret\":[1,1]},\"author\":\"private\"}");
			var paths = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
			var folder = Assert.Single(SkinLibrary.Scan(root)).Value;
			var bytes = SkinLibrary.Read(folder, new HashSet<string> { "head", "torso" });
			var decoded = SkinBundle.Decode(bytes);
			Assert.Equal(2, decoded.Count);
			Assert.Equal(SkinAssets.Image(image), decoded["head.png"]);
			Assert.DoesNotContain("private", Encoding.UTF8.GetString(bytes));
			Assert.DoesNotContain("secret", Encoding.UTF8.GetString(bytes));
			Assert.Equal(paths, Directory.GetFiles(root, "*", SearchOption.AllDirectories));
			Assert.Throws<InvalidDataException>(() => SkinBundle.Decode(SkinBundle.Encode(new() { ["../body.png"] = image })));
			Assert.Throws<InvalidDataException>(() => SkinBundle.Decode([.. bytes, 0]));
		}
		finally
		{
			Directory.Delete(root, true);
		}
	}

	[Fact]
	public void ColourAndOverlayResourcesHaveBoundedInputs()
	{
		Assert.False(ZoneBudget.Emits(0));
		Assert.False(ZoneBudget.Emits(float.NaN));
		Assert.Equal(0, ZoneBudget.Rate(-1));
		Assert.Equal(20, ZoneBudget.Rate(500));
		Assert.Throws<InvalidDataException>(() => SkinOptionsCodec.Decode([.. Options(), 1]));
		Assert.Throws<InvalidDataException>(() => SkinMetadata.Normalize("accessories.json", "[{\"sprite\":\"../x\"}]"u8.ToArray()));
		Assert.Throws<InvalidDataException>(() => SkinMetadata.Normalize("blood.json", "{\"particleSize\":1e18}"u8.ToArray()));
	}

	[Fact]
	public void BothLocalesDefineTheSameSkinControls()
	{
		static Dictionary<string, string> Catalog(string name)
		{
			using var stream = typeof(SkinRoom).Assembly.GetManifestResourceStream(name + ".json")!;
			return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
		}
		var en = Catalog("en");
		var zh = Catalog("zh");
		Assert.Equal(en.Keys.Order(), zh.Keys.Order());
		Assert.Contains("skin_sync.title", en.Keys);
		Assert.All(zh, pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value)));
	}
}
