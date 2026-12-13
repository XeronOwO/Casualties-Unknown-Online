using System;
using System.Reflection;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// L0 reflection contract for the native remote-backpack surface: the Runtime
/// boundary's remote-inventory presentation port exposes the open method and the
/// GameAdapter implements that port, so a UI action can rely on the adapter to
/// open the game's native radial inventory focused on a remote render clone. The
/// view closes itself when it goes stale (<c>RemoteBackpackView.ClearIfStale</c>,
/// pumped by the coordinator's Update) or on the game's own close, so the port
/// carries no close entry point.
/// </summary>
[Trait("Category", "Integration")]
public class RemoteBackpackContractTests
{
	[Fact]
	public void IRemoteInventoryPresentation_ExposesNativeBackpackSurface()
	{
		var open = typeof(IRemoteInventoryPresentation).GetMethod("OpenRemoteBackpack");
		Assert.NotNull(open);
		Assert.Equal(typeof(bool), open!.ReturnType);
		var openParameters = open.GetParameters();
		Assert.Equal(2, openParameters.Length);
		Assert.Equal(typeof(ulong), openParameters[0].ParameterType);
		Assert.Equal(typeof(string), openParameters[1].ParameterType);
	}

	[Fact]
	public void GameAdapter_ImplementsNativeBackpackSurface()
	{
		var adapter = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.GameAdapter",
			throwOnError: true)!;
		Assert.True(typeof(IRemoteInventoryPresentation).IsAssignableFrom(adapter));
	}

	[Fact]
	public void GameAdapter_ExposesRemoteProxyIdentityMarker()
	{
		var marker = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId",
			throwOnError: true)!;
		var id = marker.GetField("Id", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
		Assert.NotNull(id);
		Assert.Equal(typeof(ulong), id!.FieldType);

		var owner = marker.GetField("OwnerSteamId", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
		Assert.NotNull(owner);
		Assert.Equal(typeof(ulong), owner!.FieldType);
	}

	[Fact]
	public void PatchBridge_ExposesTheReleaseWindowSurface()
	{
		var bridge = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.IPatchBridge",
			throwOnError: true)!;
		var remoteBridge = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.IRemoteBackpackPatchBridge",
			throwOnError: true)!;
		Assert.True(Array.Exists(bridge.GetInterfaces(), i => i == remoteBridge));

		var local = remoteBridge.GetProperty("LocalSteamId");
		Assert.NotNull(local);
		Assert.Equal(typeof(ulong), local!.PropertyType);

		var unresolved = remoteBridge.GetMethod("ReportRemoteDragUnresolved");
		Assert.NotNull(unresolved);
		Assert.Equal(typeof(void), unresolved!.ReturnType);
		Assert.Equal("Item", Assert.Single(unresolved.GetParameters()).ParameterType.Name);

		var ontoProxy = remoteBridge.GetMethod("ReportLocalReleaseOntoProxy");
		Assert.NotNull(ontoProxy);

		// It either classifies the release as a give-direction intent or keeps the refusal line. It answers
		// whether the intent actually went out: the caller clears the drag either way (the native body must not
		// run on a display proxy at all), and the release bracket keeps the drag-opened backpack only for a give
		// that happened — a refused give closes the view it opened.
		Assert.Equal(typeof(bool), ontoProxy!.ReturnType);
		var ontoProxyParameters = ontoProxy.GetParameters();
		Assert.Equal(2, ontoProxyParameters.Length);
		Assert.Equal("Item", ontoProxyParameters[0].ParameterType.Name);
		var target = ontoProxyParameters[1].ParameterType;
		Assert.Equal("DragGiveTarget", target.Name);
		Assert.Equal(typeof(ulong), target.GetProperty("OwnerSteamId")?.PropertyType);
		Assert.Equal(typeof(ulong), target.GetProperty("ContainerId")?.PropertyType);
		Assert.Equal(typeof(int), target.GetProperty("TargetSlotIndex")?.PropertyType);
		Assert.Equal(typeof(ulong), target.GetProperty("OccupantId")?.PropertyType);
		Assert.Equal(typeof(DragCueAction?), target.GetProperty("Refusal")?.PropertyType);

		var notCarried = remoteBridge.GetMethod("ReportRemoteGestureNotCarried");
		Assert.NotNull(notCarried);
		Assert.Equal(typeof(void), notCarried!.ReturnType);
		Assert.Equal(typeof(string), Assert.Single(notCarried.GetParameters()).ParameterType);

		var emit = remoteBridge.GetMethod("EmitRemoteDragIntents");
		Assert.NotNull(emit);
		Assert.Equal(typeof(void), emit!.ReturnType);
		Assert.Equal("RemoteDragOutcome", Assert.Single(emit.GetParameters()).ParameterType.Name);
	}
}
