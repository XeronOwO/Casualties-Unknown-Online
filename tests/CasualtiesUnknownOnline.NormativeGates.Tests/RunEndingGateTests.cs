using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Tooling.NormativeGates;

/// <summary>
/// The host commits the surface route roster before each member starts their own native branch.
/// Normal-route descent still uses the shared story barrier when another member has the Merc route.
/// </summary>
public class RunEndingGateTests
{
	private const string RunStateFile = "src/CasualtiesUnknownOnline.GameState/Domains/World/RunState.cs";
	private const string ProjectionFile = "src/CasualtiesUnknownOnline.Runtime/Session/World/WorldRunProjection.cs";
	private const string MercPatchFile = "src/CasualtiesUnknownOnline.GameAdapter/Patches/MercEndingPatch.cs";
	private const string BreachPatchFile = "src/CasualtiesUnknownOnline.GameAdapter/Patches/SurfaceBreachCutscenePatch.cs";
	private const string RemoteRendererFile = "src/CasualtiesUnknownOnline.GameAdapter/Character/RemotePlayerRenderer.cs";
	private const string InteractionVisibilityFile = "src/CasualtiesUnknownOnline.GameAdapter/PlayerInteractionVisibility.cs";

	[Fact]
	public void TheRunState_CarriesTheEndingAndPersonalRouteIdentities()
	{
		var runState = RepositoryPaths.ReadText(RunStateFile);
		Assert.Contains("RunEnding Ending", runState);
		Assert.Contains("MercenaryEndingPlayers", runState);
	}

	[Fact]
	public void TheHostProjection_CommitsTheEndingIndependentlyOfLayerAdvance()
	{
		var body = RequireMethodBody(ProjectionFile, "WorldRunProjection", "DecideEnding");
		Assert.Contains("TryDecideRunEnding", body);
	}

	[Fact]
	public void EachNormalRouteStillWaitsAtTheSharedSurfaceBarrier()
	{
		var playback = RequireMethodBody("src/CasualtiesUnknownOnline.GameAdapter/Run/RunEndingPlayback.cs", "RunEndingPlayback", "HandleDescent");
		Assert.Contains("LocalRoute() == RunEnding.SurfaceBreach", playback);
		Assert.Contains("story.HoldDescent", playback);
	}

	[Fact]
	public void MercObserversAreRemovedFromRemotePresentationAndInteraction()
	{
		var renderer = RepositoryPaths.ReadText(RemoteRendererFile);
		var visibility = RepositoryPaths.ReadText(InteractionVisibilityFile);
		Assert.Contains("HasLeftPlay(remote.SteamId)", renderer);
		Assert.Contains("HasDeparted(observerSteamId)", visibility);
		Assert.Contains("HasDeparted(targetSteamId)", visibility);
	}

	[Fact]
	public void TheAdapter_PatchesBothNativeEndingMethods()
	{
		Assert.Contains("MercEnding", RepositoryPaths.ReadText(MercPatchFile));
		Assert.Contains("SurfaceBreachCutscene", RepositoryPaths.ReadText(BreachPatchFile));
	}

	private static string RequireMethodBody(string file, string typeName, string methodName)
	{
		var tree = CSharpSyntaxTree.ParseText(RepositoryPaths.ReadText(file), new CSharpParseOptions(LanguageVersion.Preview));
		var type = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
			.FirstOrDefault(declaration => string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal));
		Assert.True(type is not null, $"{file} no longer declares `{typeName}` — this gate's scan surface is stale, not clean");
		var method = type!.Members.OfType<MethodDeclarationSyntax>()
			.FirstOrDefault(candidate => string.Equals(candidate.Identifier.ValueText, methodName, StringComparison.Ordinal));
		Assert.True(method is not null, $"{file}: `{typeName}` no longer declares `{methodName}` — this gate's scan surface is stale, not clean");
		return method!.Body is not null ? method.Body.ToString() : method.ExpressionBody?.ToString() ?? string.Empty;
	}
}
