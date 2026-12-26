using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class SpectatorAccessTests
{
	private static readonly HostRuleSet Defaults = HostRuleSet.FromOptions(new HostRulesOptions(), new RespawnOptions());

	[Theory]
	[InlineData(false, false, false, false)]
	[InlineData(true, false, false, false)]
	[InlineData(true, true, true, false)]
	[InlineData(true, true, false, true)]
	public void HostControlsEachOrdinaryEntry(bool alive, bool conscious, bool sleeping, bool ending)
	{
		SpectatorAccess Read(HostRuleSet? rules, bool free = false) =>
			SpectatorAccess.Resolve(rules, false, alive, conscious, sleeping, ending, free);

		Assert.Equal(default, Read(null));
		Assert.Equal(default, Read(Defaults with { AllowSpectating = false, AllowSpectatorFreeCamera = true }));
		Assert.Equal(new SpectatorAccess(true, false, true), Read(Defaults));
		Assert.Equal(new SpectatorAccess(true, false, false), Read(Defaults with { SpectatorMirrorEffects = false }));
		var open = Defaults with { AllowSpectatorFreeCamera = true };
		Assert.Equal(new SpectatorAccess(true, true, false), Read(open, free: true));
		Assert.Equal(new SpectatorAccess(true, true, true), Read(open));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void ExplicitModeOverridesAccessUntilReleasedButNeverRestoresEffectsInFreeView(bool up)
	{
		var rules = Defaults with { AllowSpectating = false };
		Assert.Equal(new SpectatorAccess(true, true, true), SpectatorAccess.Resolve(rules, true, up, up, false, false, false));
		Assert.Equal(new SpectatorAccess(true, true, false), SpectatorAccess.Resolve(rules, true, up, up, false, false, true));
		Assert.Equal(default, SpectatorAccess.Resolve(rules, false, up, up, false, false, false));
		Assert.Equal(default, SpectatorAccess.Resolve(Defaults, false, true, true, false, false, false));
	}
}
