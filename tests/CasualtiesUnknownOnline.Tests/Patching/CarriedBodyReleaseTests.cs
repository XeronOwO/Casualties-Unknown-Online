using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

/// <summary>
/// Regression tests for the piggyback/carry release path. The previous fixes
/// restored the local Body's rigidbodies, but the carried-driver component is
/// destroyed with Unity's deferred <c>Object.Destroy</c>. If release does not
/// also make the driver inactive immediately, the render-proxy patches can run
/// once more in the same frame and re-freeze the just-restored body/limbs —
/// the reported "after Drop the character cannot move" symptom.
/// </summary>
[Trait("Category", "Integration")]
public class CarriedBodyReleaseTests
{
	private static readonly Type Driver = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.CarriedBodyDriver",
		throwOnError: true)!;

	private static readonly Type Placement = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.CarriedBodyPlacement",
		throwOnError: true)!;

	private static readonly Type ReleasePolicy = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Character.CarriedBodyReleasePolicy",
		throwOnError: true)!;

	private static bool IsActivelyCarried(bool driverPresent, ulong carrierSteamId)
	{
		var method = Driver.GetMethod("IsActivelyCarried", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyDriver.IsActivelyCarried not found.");
		return (bool)method.Invoke(null, [driverPresent, carrierSteamId])!;
	}

	[Fact]
	public void ActiveDriver_WithNonZeroCarrier_IsCarried() =>
		Assert.True(IsActivelyCarried(true, 1001UL), "a live driver with a carrier must still be a carried body.");

	[Fact]
	public void ReleasedDriver_WithZeroCarrier_IsInactiveImmediately() =>
		// This is the regression: even if Unity has not yet destroyed the
		// component (Object.Destroy is deferred to end-of-frame), the release must
		// be visible to the freeze guards immediately.
		Assert.False(IsActivelyCarried(true, 0UL), "a released but not-yet-destroyed driver must not keep the body frozen.");

	[Fact]
	public void MissingDriver_IsNotCarried() =>
		Assert.False(IsActivelyCarried(false, 1001UL));

	[Theory]
	[InlineData(true, true, false)]
	[InlineData(false, true, true)]
	[InlineData(false, false, true)]
	[InlineData(true, false, true)]
	public void KnownDeadOrUnconsciousCarrier_ReleasesTheRelation(bool alive, bool conscious, bool expected)
	{
		var method = ReleasePolicy.GetMethod("ShouldRelease", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyReleasePolicy.ShouldRelease not found.");
		Assert.Equal(expected, method.Invoke(null, [alive, conscious]));
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	public void CarrierOwnerReleasesOnRagdollEvenWhileConscious(bool standing, bool expected)
	{
		var method = ReleasePolicy.GetMethod("ShouldReleaseLocal", BindingFlags.Static | BindingFlags.NonPublic)
			?? throw new InvalidOperationException("CarriedBodyReleasePolicy.ShouldReleaseLocal not found.");
		Assert.Equal(expected, method.Invoke(null, [true, true, standing]));
	}

	[Fact]
	public void UnknownCarrierSnapshot_DoesNotReleaseTheRelation()
	{
		var method = ReleasePolicy.GetMethod("ShouldRelease", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyReleasePolicy.ShouldRelease not found.");
		Assert.False((bool)method.Invoke(null, [null, null])!);
	}

	[Fact]
	public void ReleaseRestoreEntryPoint_ExistsOnCarriedBodyPlacement()
	{
		var method = Placement.GetMethod("RestoreLocalBody", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyPlacement.RestoreLocalBody not found.");
		var parameters = method.GetParameters();
		// The restore reads the body's OWN state (standing / alive / conscious)
		// instead of taking a recorded mode: the relation can change mode
		// mid-carry, so a mode argument could go stale and leave the movement
		// gate or the limb physics behind.
		Assert.Single(parameters);
		Assert.Equal("Body", parameters[0].ParameterType.Name);
	}

	[Fact]
	public void LocalRiderFollowEntryPoint_ExistsOnCarriedBodyPlacement()
	{
		// The local rider has its own follow: ApplyRidePose holds the proxy pose
		// gates and belongs to the remote rider clone, while the local rider's
		// pose stays the body's own.
		var method = Placement.GetMethod("ApplyLocalRiderPose", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyPlacement.ApplyLocalRiderPose not found.");
		Assert.Equal("Body", method.GetParameters()[0].ParameterType.Name);
		Assert.True(method.GetParameters().Length >= 6, "the local rider follow must accept body, anchor, facing, crouch, velocity and look target.");
	}

	[Fact]
	public void RidePoseEntryPoint_IsTheSingleSharedReplacementPath()
	{
		var method = Placement.GetMethod("ApplyRidePose", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new InvalidOperationException("CarriedBodyPlacement.ApplyRidePose not found.");
		Assert.Equal("Body", method.GetParameters()[0].ParameterType.Name);
		Assert.True(method.GetParameters().Length >= 6, "the shared ride-pose rule must accept body, anchor, facing, crouch, velocity and look target.");
	}

	[Fact]
	public void RiderReleaseKeepsItsLastBackOffsetInsteadOfSnappingToCarrierRoot()
	{
		var root = FindRepositoryRoot();
		var path = Path.Combine(root, "src", "CasualtiesUnknownOnline.GameAdapter", "PlayerInteractionApply.cs");
		var source = File.ReadAllText(path);

		// The local rider already follows the carrier with a back offset. A
		// release must hand physics back at that position, not overwrite it with
		// the carrier's root and overlap both bodies before noclip is disabled.
		Assert.DoesNotContain("var releasePosition = carrier is not null", source);
		Assert.DoesNotContain("body.transform.position = pos;", source);
	}

	[Fact]
	public void CarryFollowRequestsOneHostAuthoritativeReleaseForAnUnsafeCarrier()
	{
		var root = FindRepositoryRoot();
		var path = Path.Combine(root, "src", "CasualtiesUnknownOnline.GameAdapter", "PlayerInteractionApply.cs");
		var source = File.ReadAllText(path);

		Assert.Contains("_carrySafety.TryRequest(localBody);", source);
		var safetyPath = Path.Combine(root, "src", "CasualtiesUnknownOnline.GameAdapter", "CarrySafetyReleaseRequestor.cs");
		var safety = File.ReadAllText(safetyPath);
		Assert.Contains("domains.PlayerInteraction.SendCarryStopRequest(carriedSteamId);", safety);
		Assert.Contains("_requestedFor == carriedSteamId", safety);
		Assert.Contains("domains.CharacterDataSync.CloneData.TryGetValue(carrier, out var carrierData)", safety);
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("could not locate repository root (CasualtiesUnknownOnline.slnx)");
	}
}
