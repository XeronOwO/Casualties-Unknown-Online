extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Xunit;
using LayerModifier = GameRef::LayerModifier;
using NativeWorld = GameRef::WorldGeneration;
using RunSettings = GameRef::RunSettings;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public sealed class RunChallengeTests : IDisposable
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
	private static readonly Type Challenges = Adapter("Run.RunChallenges");
	private readonly MutableOptionsMonitor<LocalizationOptions> _language = new(new LocalizationOptions { Language = "zh" });
	private readonly Dictionary<string, object>? _before = NativeWorld.runSettings;

	public RunChallengeTests()
	{
		Call(Challenges, "Register", new LocalizationService(_language));
	}

	public void Dispose()
	{
		NativeWorld.runSettings = _before;
		Call(Challenges, "Unregister");
	}

	[Fact]
	public void NativePresetsAreExplicitIdempotentAndReversible()
	{
		Call(Challenges, "Register", new LocalizationService(_language));
		var rows = RunSettings.settingTypes.Where(r => r.name.StartsWith("cuo", StringComparison.Ordinal)).ToArray();
		Assert.Equal(7, rows.Select(row => row.name).Distinct().Count());
		Assert.Equal(7, rows.Length);
		Assert.All(rows, row => Assert.IsType<GameRef::RunSettingBool>(row));
		Assert.Equal("cuochallenges", Assert.Single(rows, r => !string.IsNullOrEmpty(r.divider)).divider);
		var menu = (GameRef::PreRunScript)RuntimeHelpers.GetUninitializedObject(typeof(GameRef::PreRunScript));
		menu.runSettings = [];
		menu.runSettingObjects = [];
		foreach (var name in new[] { "desolate", "unchipped", "desolate", "endless", "desolate", "relaxed", "normal", "paradise" })
		{
			menu.ApplyPreset(name);
			var preset = RunSettings.GetPreset(name);
			foreach (var row in rows)
			{
				Assert.Equal(name == "desolate", preset.presetValues[row.name]);
				Assert.Equal(name == "desolate", menu.runSettings[row.name]);
				menu.runSettings[row.name] = name != "desolate";
			}
		}

		foreach (var table in new[] { LocalizationCatalog.English, LocalizationCatalog.Chinese })
		{
			var labels = new Dictionary<string, string>();
			Call(Challenges, "FillLabels", labels, (Func<string, string>)(key => table[key]));
			Assert.Equal(15, labels.Count);
			Assert.False(string.IsNullOrEmpty(labels["rundivcuochallenges"]));
			Assert.All(rows, row => Assert.True(labels["runset" + row.name + "dsc"].Length > labels["runset" + row.name].Length));
		}
		Call(Challenges, "Unregister");
		Assert.DoesNotContain(RunSettings.settingTypes, rows.Contains);
		Assert.All(RunSettings.presets, p => Assert.DoesNotContain(rows, row => p.presetValues.ContainsKey(row.name)));
	}

	[Theory]
	[InlineData("EN", "Native description")]
	[InlineData("zh-CN", "原有说明")]
	[InlineData("Fog Pack.27", "<b>Travel</b>\n<color=#789ABC>Example</color>")]
	public void HoverUsesTheResolvedDescriptionAndCurrentCuoLanguage(string filename, string original)
	{
		var previous = GameRef::Locale.currentLangName;
		try
		{
			GameRef::Locale.currentLangName = filename;
			foreach (var language in new[] { "zh", "en", "zh" })
			{
				_language.Set(new LocalizationOptions { Language = language });
				var table = language == "zh" ? LocalizationCatalog.Chinese : LocalizationCatalog.English;
				var expected = original + "\n<color=#FF5050>" + table["challenge.desolate"] + "</color>";
				for (var i = 0; i < 2; i++)
				{
					Assert.Equal(expected, Call(Challenges, "Description", "presetdesolatedsc", original));
					foreach (var name in new[] { "normal", "relaxed", "paradise", "unchipped", "endless" })
					{
						Assert.Equal(original, Call(Challenges, "Description", "preset" + name + "dsc", original));
					}
				}
			}
		}
		finally
		{
			GameRef::Locale.currentLangName = previous;
		}
	}

	[Fact]
	public void NativeMenuLanguageAlsoRecognizesNamedCommunityPacks()
	{
		var previous = GameRef::Locale.currentLang;
		var previousName = GameRef::Locale.currentLangName;
		try
		{
			foreach (var (code, name, table) in new[]
			{
				("zh-CN", "", LocalizationCatalog.Chinese),
				("translation", "<color=green>中文</color>", LocalizationCatalog.Chinese),
				("EN", "English", LocalizationCatalog.English),
			})
			{
				GameRef::Locale.currentLangName = code;
				GameRef::Locale.currentLang = new() { name = name };
				Call(Challenges, "Localize");
				Assert.Equal(table["challenge.title"], GameRef::Locale.currentLang.other["rundivcuochallenges"]);
			}
		}
		finally
		{
			GameRef::Locale.currentLang = previous;
			GameRef::Locale.currentLangName = previousName;
		}
	}

	[Fact]
	public void OnlyFogIsRestoredToTheRestrictedPoolAndNoGlobalFlagChanges()
	{
		var draw = Adapter("WorldGen.LayerModifierApplyPatch");
		var pool = LayerModifier.availableModifiers;
		Func<LayerModifier, bool> filter = modifier => !modifier.hideOnFirstLayer;
		var stock = pool.Where(filter).ToArray();
		var fog = Assert.Single(pool.OfType<GameRef::FoggyModifier>());
		Assert.DoesNotContain(fog, stock);
		NativeWorld.runSettings = new(RunSettings.GetPreset("normal").presetValues);
		foreach (var enabled in new[] { false, true, false })
		{
			NativeWorld.runSettings["cuomorefoglayers"] = enabled;
			var result = (IEnumerable<LayerModifier>)Call(draw, "EarlyPool", pool, filter)!;
			Assert.Equal(enabled ? stock.Prepend(fog) : stock, result);
			Assert.True(fog.hideOnFirstLayer);
		}
	}

	[Fact]
	public void ManualChoicesRoundTripToNativeInjectionAndTheHostsSawPolicy()
	{
		var limb = (GameRef::Limb)RuntimeHelpers.GetUninitializedObject(typeof(GameRef::Limb));
		limb.body = (GameRef::Body)RuntimeHelpers.GetUninitializedObject(typeof(GameRef::Body));
		var liquid = GameRef::Liquids.Registry["antivenom"];
		var menu = new Dictionary<string, object>(RunSettings.GetPreset("normal").presetValues);
		foreach (var enabled in new[] { true, false, true })
		{
			menu["cuoweakantivenom"] = enabled;
			menu["cuohardamputation"] = !enabled;
			var run = WorldRunStateMapper.ToRunState(1, new WorldStartParams { RunSettings = menu, RandomState = [1] });
			NativeWorld.runSettings = WorldRunStateMapper.ToWorldStartParams(run).RunSettings;
			Assert.Equal(!enabled, AmputationRules.From(run).Challenging);
			Assert.Equal(AmputationRules.From(run), Call(Challenges, "get_Amputation"));
			limb.body.venomTotal = 120f;
			liquid.onHealthUse(50f, limb);
			Assert.Equal(enabled ? 80f : 60f, limb.body.venomTotal);
			liquid.onHealthUse(25f, limb);
			Assert.Equal(enabled ? 60f : 30f, limb.body.venomTotal);
		}
	}

	[Theory]
	[InlineData(null, true)]
	[InlineData(false, true)]
	[InlineData(true, false)]
	public void TheCameraAppliesOneRuleToAllCannonDirections(bool? hidden, bool visible)
	{
		NativeWorld.runSettings = hidden.HasValue ? new() { ["cuohidecannoncue"] = hidden.Value } : null;
		var camera = Adapter("Patches.TrapSoundCannonPatch+Direction");
		foreach (var seconds in new[] { 5f, 0.5f, 0f, -1f })
		{
			object[] args = [seconds];
			Call(camera, "Prefix", args);
			Assert.Equal(visible || seconds <= 0f ? seconds : 0f, args[0]);
		}
	}

	[Fact]
	public void CannonTooltipDescribesBothSourcesAndPreservesSound()
	{
		foreach (var (table, sound, imagined) in new[]
		{
			(LocalizationCatalog.English, "hear", "hallucinat"),
			(LocalizationCatalog.Chinese, "听到", "幻听"),
		})
		{
			var labels = new Dictionary<string, string>();
			Call(Challenges, "FillLabels", labels, (Func<string, string>)(key => table[key]));
			var tip = labels["runsetcuohidecannoncuedsc"];
			Assert.Contains(sound, tip);
			Assert.Contains(imagined, tip);
			Assert.DoesNotContain("unchanged", tip);
			Assert.DoesNotContain("不受影响", tip);
		}
	}

	[Fact]
	public void ChargeAndInjuryShareTheNativeCameraAndOnlyDuplicatesSkipTheWholeWarning()
	{
		var cannon = Transpile(typeof(GameRef::SoundCannon), "Update", "TrapSoundCannonPatch");
		var injury = Original(typeof(GameRef::Body), "HandlePeriodicChecks");
		var relay = Original(Adapter("World.SoundCannonCue"), "Replay");
		var warn = AccessTools.Method(typeof(GameRef::PlayerCamera), "WarnSoundCannon");
		foreach (var path in new[] { cannon, injury, relay })
		{
			Assert.Contains(path, op => Equals(op.operand, "sonarcharge"));
			Assert.Single(path, op => op.Calls(warn));
		}
		var charge = Assert.Single(cannon, op => op.operand is MethodInfo { Name: "PlayCharge" });
		Assert.Equal(OpCodes.Ldarg_0, cannon[cannon.IndexOf(charge) - 1].opcode);
		var branch = cannon[cannon.IndexOf(charge) + 1];
		Assert.Equal(OpCodes.Brfalse, branch.opcode);
		Assert.Contains((Label)branch.operand, cannon[cannon.FindIndex(op => op.Calls(warn)) + 1].labels);
		Assert.Contains(cannon, op => Equals(op.operand, "sonarouchblocked"));
		Assert.Contains(cannon, op => Equals(op.operand, "sonarmegaouchfixed"));
	}

	[Fact]
	public void LastStandKeepsItsRoll()
	{
		var stand = Transpile(typeof(GameRef::Body), "TryLastStand", "HostVitalsSuppressionPatches+BodyTryLastStandPatch");
		var check = Assert.Single(stand, op => op.operand is MethodInfo { Name: "GuaranteeDepth" });
		Assert.Contains(stand.Take(stand.IndexOf(check)), op => op.operand is MethodInfo { Name: "Evaluate" });
		Assert.True(stand[stand.IndexOf(check) + 1].LoadsConstant(8));
		foreach (var enabled in new[] { false, true })
		{
			NativeWorld.runSettings = new() { ["cuonolaststandguarantee"] = enabled };
			foreach (var depth in new[] { 0, 7, 8, 10, 15 })
			{
				var at = (int)((MethodInfo)check.operand).Invoke(null, [depth])!;
				Assert.Equal(!enabled && depth >= 8, at >= 8);
			}
		}
	}

	[Fact]
	public void AllFiveSawCoefficientsFollowOnlyTheAmputationToggle()
	{
		var saw = typeof(GameRef::AmputationMinigame);
		var patch = Adapter("Patches.AmputationMinigameSoundPatch");
		var code = Transpile(saw, "PhysicsUpdate", "AmputationMinigameSoundPatch+ProgressPatch")
			.Concat(Transpile(saw, "Update", "AmputationMinigameSoundPatch+UpdateSoundPatch"));
		var calls = code.Select(op => op.operand).OfType<MethodInfo>().Where(method => method.DeclaringType == patch).ToArray();
		Assert.Equal(["Progress", "Bleed", "TraumaRelief", "Pain", "Bleed"], calls.Select(method => method.Name));
		foreach (var enabled in new[] { false, true })
		{
			NativeWorld.runSettings = new() { ["cuohardamputation"] = enabled };
			float[] expected = enabled ? [0.00005f, 0.5f, 20f, 0.5f, 0.5f] : [0.00007f, 0.3f, 30f, 0.4f, 0.3f];
			Assert.Equal(expected, calls.Select(method => (float)method.Invoke(null, null)!));
		}
	}

	[Theory]
	[InlineData("jumppad", 251, 249)]
	[InlineData("gunmine", 251, 249)]
	[InlineData("landmine", 251, 249)]
	[InlineData("sawblade", 251, 249)]
	[InlineData("barbedwirefence", 20, 4)]
	[InlineData("beartrap", 2000, 2000)]
	[InlineData("landmine", -999, -999)]
	[InlineData("drybush", 250, 250)]
	[InlineData("unrelated", 251, 251)]
	public void OnlyTargetTrapSpritesCrossTheirCover(string id, int order, int expected) =>
		Assert.Equal(expected, Call(Adapter("Patches.BuildingEntityStartPatch"), "CoveredOrder", id, order));

	private static Type Adapter(string name) => GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter." + name, true)!;
	private static object? Call(Type owner, string method, params object[] args) => owner.GetMethod(method, Static)!.Invoke(null, args);

	private static List<CodeInstruction> Original(Type type, string method)
	{
		var generator = new DynamicMethod(method, typeof(void), Type.EmptyTypes).GetILGenerator();
		return PatchProcessor.GetOriginalInstructions(AccessTools.Method(type, method), generator);
	}

	private static List<CodeInstruction> Transpile(Type type, string method, string patch)
	{
		var target = AccessTools.Method(type, method);
		var generator = new DynamicMethod(method, target.ReturnType, [type, .. target.GetParameters().Select(p => p.ParameterType)]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(target, generator);
		var rewrite = Adapter("Patches." + patch).GetMethod("Transpiler", Static)!;
		return ((IEnumerable<CodeInstruction>)rewrite.Invoke(null, rewrite.GetParameters().Length == 2 ? [original, generator] : [original])!).ToList();
	}
}
