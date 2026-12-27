using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.PinyinSearch.Core;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Patching;
using Microsoft.Extensions.Logging.Abstractions;
using Mono.Cecil;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.PinyinSearch;

/// <summary>
/// What the satellite mod's packaging and its Tier-2 declaration claim, as facts
/// about the SHIPPED assemblies (ticket stage 2/3 acceptance):
/// <list type="number">
/// <item>the game-bound plug-in assembly references NO CUO framework assembly, so
/// a CUO-less install cannot fail to load the half that extends the crafting
/// search box;</item>
/// <item>in the Core assembly only the two CUO-facing types name an Abstractions
/// type, so even with CUO installed the crafting path resolves nothing out of
/// it — the property the "works with CUO uninstalled" claim rests on;</item>
/// <item>the declaration CUO reports (<c>[CuoMod]</c> <c>NativeBinding</c> and the
/// local network mode) is present, because a mod that patches the game owes it
/// (the tiers section of <c>docs/en/reference/modification-policy.md</c>);</item>
/// <item>the game-side contract the crafting patch binds still resolves — both
/// Harmony targets and the private field the item-filter guard reads. This is the
/// game-update churn the mod took over from CUO, so it is checked where the mod
/// lives.</item>
/// </list>
/// </summary>
[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public class PinyinSearchContractTests
{
	private const string PluginAssemblyFile = "CasualtiesUnknownOnline.PinyinSearch.dll";
	private const string CoreAssemblyFile = "CasualtiesUnknownOnline.PinyinSearch.Core.dll";
	private const string CuoNamespace = "CasualtiesUnknownOnline.Abstractions";

	/// <summary>The CUO framework assemblies — the ones a CUO-less install does not have.</summary>
	private static readonly string[] FrameworkAssemblies =
	[
		"CasualtiesUnknownOnline.Abstractions",
		"CasualtiesUnknownOnline.Runtime",
		"CasualtiesUnknownOnline.GameAdapter",
		"CasualtiesUnknownOnline.Protocol",
		"CasualtiesUnknownOnline.GameState",
	];

	[Fact]
	public void PluginAssembly_ReferencesNoCuoFrameworkAssembly()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(PluginAssemblyFile));

		var references = assembly.MainModule.AssemblyReferences.Select(reference => reference.Name).ToList();
		var cuoReferences = FrameworkAssemblies.Where(references.Contains).ToList();

		Assert.True(
			cuoReferences.Count == 0,
			$"the game-bound plug-in assembly must not reference CUO: {string.Join(", ", cuoReferences)}");
	}

	[Fact]
	public void CoreAssembly_OnlyTheCuoFacingTypesNameAnAbstractionsType()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(CoreAssemblyFile));

		var touching = CuoTouchingTypeNames(assembly).OrderBy(name => name, StringComparer.Ordinal).ToList();

		Assert.Equal(
			[
				"CasualtiesUnknownOnline.PinyinSearch.Core.PinyinSearchMod",
				"CasualtiesUnknownOnline.PinyinSearch.Core.PinyinSearchStage",
			],
			touching);
	}

	[Fact]
	public void ModEntryPoint_IsAcceptedByCuoDiscovery()
	{
		var discovered = new ModRegistry(NullLogger<ModRegistry>.Instance)
			.Discover([typeof(PinyinSearchMod).Assembly]);

		var mod = Assert.Single(discovered);
		Assert.Equal("cuo.pinyinsearch", mod.Manifest.Id);
		Assert.Equal("0.1.0", mod.Manifest.Version);
		Assert.Equal(NetworkMode.ClientOnly, mod.Manifest.NetworkMode);
		Assert.Equal(ModPermission.None, mod.Manifest.Permissions);
		Assert.Equal("PlayerCamera.RefreshRecipeList", mod.Manifest.NativeBinding);
		Assert.Equal(typeof(PinyinSearchMod), mod.Type);
	}

	[Fact]
	public void ModDeclaration_DeclaresTheNativeBindingAndALocalNetworkMode()
	{
		var declaration = typeof(PinyinSearchMod).GetCustomAttribute<CuoModAttribute>();

		Assert.NotNull(declaration);
		Assert.Equal(NetworkMode.ClientOnly, declaration!.NetworkMode);
		Assert.Contains("PlayerCamera.RefreshRecipeList", declaration.NativeBinding, StringComparison.Ordinal);
		Assert.DoesNotContain("simpleName", declaration.NativeBinding, StringComparison.Ordinal);
	}

	[Fact]
	public void CraftingPatchTargets_StillResolveInTheGameAssembly()
	{
		var camera = GameAssemblyHost.ResolveType("PlayerCamera");
		const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

		Assert.NotNull(camera);
		Assert.NotNull(camera!.GetMethod("RefreshRecipeList", Any));
		Assert.True(
			camera.GetField("recipeItemFilter", Any) is not null || camera.GetProperty("recipeItemFilter", Any) is not null,
			"PlayerCamera.recipeItemFilter is gone — the item-filter guard can no longer be evaluated");
	}

	/// <summary>
	/// The comparison hook, pinned as the patch shape: the plugin binds the
	/// native refresh and the `string.Contains(string, StringComparison)`
	/// overload, and it patches neither `Recipe.simpleName` nor the refresh's IL.
	/// Both failed on the live client for opposite reasons — a name hook can only
	/// REMOVE rows, and the comparison call lives in a compiler-generated lambda,
	/// outside `RefreshRecipeList`'s own IL (batch 20261108: literal query 3
	/// rows, `cui` 0). The install call scans the ASSEMBLY, because a
	/// `PatchAll(Type)` covered no nested patch at all.
	/// </summary>
	[Fact]
	public void CraftingPatch_BindsTheComparisonAndNotTheNameGetter()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(PluginAssemblyFile));
		var patches = assembly.MainModule.Types.Single(type => type.Name == "PinyinSearchPatches");
		var nested = patches.NestedTypes.Select(type => type.Name).ToList();
		var refresh = patches.NestedTypes.Single(type => type.Name == "RefreshRecipeListPatch");
		var methods = refresh.Methods.Select(method => method.Name).ToList();

		Assert.Contains("Prefix", methods);
		Assert.Contains("StringContainsPatch", nested);
		Assert.DoesNotContain("RecipeSimpleNamePatch", nested);
		Assert.DoesNotContain("Transpiler", methods);
		Assert.DoesNotContain(assembly.MainModule.Types.Select(type => type.Name), name => name == "PinyinContains");
	}

	[Fact]
	public void NameMatcher_DoesNotCallTheContainsOverloadPatchedByTheCraftingRefresh()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(CoreAssemblyFile));
		var matcher = assembly.MainModule.Types.Single(type => type.Name == "NameSearchMatcher");
		var matches = matcher.Methods.Single(method => method.Name == "Matches");
		var stringCalls = matches.Body.Instructions
			.Select(instruction => instruction.Operand)
			.OfType<MethodReference>()
			.Where(method => method.DeclaringType.FullName == "System.String")
			.Select(method => method.Name)
			.ToList();

		Assert.DoesNotContain("Contains", stringCalls);
		Assert.Contains("IndexOf", stringCalls);
	}

	[Fact]
	public void CraftingRefreshFinalizer_ReceivesAndReturnsManagedExceptions()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(PluginAssemblyFile));
		var patches = assembly.MainModule.Types.Single(type => type.Name == "PinyinSearchPatches");
		var refresh = patches.NestedTypes.Single(type => type.Name == "RefreshRecipeListPatch");
		var finalizer = refresh.Methods.Single(method => method.Name == "Finalizer");

		Assert.Equal("System.Exception", finalizer.ReturnType.FullName);
		Assert.Contains(finalizer.Parameters, parameter => parameter.ParameterType.FullName == "System.Exception");
	}

	[Fact]
	public void CraftingRefreshFinalizer_ClearsItsScopeAndReturnsTheOriginalException()
	{
		var plugin = Assembly.LoadFrom(OutputPath(PluginAssemblyFile));
		var scope = plugin.GetType("CasualtiesUnknownOnline.PinyinSearch.Patches.RecipeSearchScope", throwOnError: true)!;
		var query = scope.GetField("_query", BindingFlags.Static | BindingFlags.NonPublic)!;
		query.SetValue(null, "test-query");

		var patches = plugin.GetType("CasualtiesUnknownOnline.PinyinSearch.Patches.PinyinSearchPatches", throwOnError: true)!;
		var refresh = patches.GetNestedType("RefreshRecipeListPatch", BindingFlags.NonPublic)!;
		var finalizer = refresh.GetMethod("Finalizer", BindingFlags.Static | BindingFlags.NonPublic)!;
		var originalException = new InvalidOperationException("diagnostic test");

		var result = finalizer.Invoke(null, [originalException, 0L]);

		Assert.Same(originalException, result);
		Assert.Null(query.GetValue(null));
	}

	[Fact]
	public void CraftingRefreshFinalizer_LogsEveryManagedExceptionAndSlowRefreshWithoutQueryText()
	{
		using var assembly = AssemblyDefinition.ReadAssembly(OutputPath(PluginAssemblyFile));
		var plugin = Assembly.LoadFrom(OutputPath(PluginAssemblyFile));
		var scope = plugin.GetType("CasualtiesUnknownOnline.PinyinSearch.Patches.RecipeSearchScope", throwOnError: true)!;
		var query = scope.GetField("_query", BindingFlags.Static | BindingFlags.NonPublic)!;
		var comparisonCount = scope.GetField("_comparisonCount", BindingFlags.Static | BindingFlags.NonPublic)!;
		var gate = Assembly.LoadFrom(OutputPath(CoreAssemblyFile))
			.GetType("CasualtiesUnknownOnline.PinyinSearch.Core.PinyinSearchGate", throwOnError: true)!;
		var logProperty = gate.GetProperty("Log", BindingFlags.Static | BindingFlags.NonPublic)!;
		var finalizer = plugin.GetType("CasualtiesUnknownOnline.PinyinSearch.Patches.PinyinSearchPatches", throwOnError: true)!
			.GetNestedType("RefreshRecipeListPatch", BindingFlags.NonPublic)!
			.GetMethod("Finalizer", BindingFlags.Static | BindingFlags.NonPublic)!;
		var logger = new ManualLogSource("pinyin-finalizer-test");
		var messages = new List<(LogLevel Level, string Text)>();
		EventHandler<LogEventArgs> onLog = (_, args) => messages.Add((args.Level, args.Data.ToString() ?? string.Empty));
		logger.LogEvent += onLog;
		var priorLog = logProperty.GetValue(null);
		logProperty.SetMethod!.Invoke(null, [logger]);

		try
		{
			query.SetValue(null, "xws");
			comparisonCount.SetValue(null, 89);
			Exception originalException;
			try
			{
				throw new InvalidOperationException("diagnostic test");
			}
			catch (Exception exception)
			{
				originalException = exception;
			}

			var state = Stopwatch.GetTimestamp() - (Stopwatch.Frequency * 2);
			var returned = finalizer.Invoke(null, [originalException, state]);

			query.SetValue(null, "xws");
			comparisonCount.SetValue(null, 89);
			finalizer.Invoke(null, [null, state]);
			query.SetValue(null, "xws");
			comparisonCount.SetValue(null, 89);
			finalizer.Invoke(null, [null, state]);

			Assert.Same(originalException, returned);
			var exceptionMessage = Assert.Single(messages.Where(message => message.Level == LogLevel.Error)).Text;
			Assert.Contains(nameof(InvalidOperationException), exceptionMessage, StringComparison.Ordinal);
			Assert.Contains(nameof(CraftingRefreshFinalizer_LogsEveryManagedExceptionAndSlowRefreshWithoutQueryText), exceptionMessage, StringComparison.Ordinal);
			var slowMessages = messages.Where(message => message.Level == LogLevel.Warning).ToList();
			Assert.Equal(3, slowMessages.Count);
			Assert.All(slowMessages, message =>
			{
				Assert.Contains("query length: 3", message.Text, StringComparison.Ordinal);
				Assert.Contains("string comparisons: 89", message.Text, StringComparison.Ordinal);
				Assert.DoesNotContain("xws", message.Text, StringComparison.Ordinal);
			});
			Assert.Null(query.GetValue(null));
		}
		finally
		{
			logProperty.SetMethod!.Invoke(null, [priorLog]);
			logger.LogEvent -= onLog;
			logger.Dispose();
		}
	}

	private static string OutputPath(string fileName) =>
		Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);

	/// <summary>
	/// The types whose metadata names a CUO.Abstractions type — interfaces, field
	/// and method signatures, and the members a method body calls. A type that
	/// names none of them cannot require the Abstractions assembly to load, which
	/// is what keeps the crafting path CUO-independent with CUO uninstalled.
	/// </summary>
	private static IEnumerable<string> CuoTouchingTypeNames(AssemblyDefinition assembly) =>
		assembly.MainModule.Types.SelectMany(Flatten).Where(NamesCuo).Select(type => type.FullName);

	private static IEnumerable<TypeDefinition> Flatten(TypeDefinition type) =>
		type.NestedTypes.SelectMany(Flatten).Prepend(type);

	private static bool NamesCuo(TypeDefinition type) =>
		type.Interfaces.Any(@interface => IsCuo(@interface.InterfaceType))
		|| type.Fields.Any(field => IsCuo(field.FieldType))
		|| type.Methods.Any(NamesCuo);

	private static bool NamesCuo(MethodDefinition method) =>
		IsCuo(method.ReturnType)
		|| method.Parameters.Any(parameter => IsCuo(parameter.ParameterType))
		|| (method.HasBody && method.Body.Instructions.Any(instruction => ReferencesCuo(instruction.Operand)));

	private static bool ReferencesCuo(object? operand) => operand switch
	{
		TypeReference reference => IsCuo(reference),
		MemberReference reference => IsCuo(reference.DeclaringType),
		_ => false,
	};

	private static bool IsCuo(TypeReference? reference) =>
		reference is not null
		&& (string.Equals(reference.Namespace, CuoNamespace, StringComparison.Ordinal) || IsCuo(reference.DeclaringType));
}
