using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class CargoTeamReadinessTests
{
	private readonly FakeSessionControl _session = new();
	private readonly FakeCharacterDataControl _characters = new();
	private WorldGenerationMsg _generation = new() { RunEpoch = 7, LayerIndex = 9 };
	private bool _hostHasCargo;

	[Fact]
	public void AStoredImplantIsNotEnoughUntilTheCurrentEntryReportsIt()
	{
		var guest = _session.AddMember(2, "guest");
		var gate = CreateBoundGate();
		PodMember[] members = [Alive(1, "host"), Alive(2, "guest")];
		_characters.SaveCharacterData(2, WithCargo());
		Assert.Equal("host, guest", gate.WaitingFor(members));
		_hostHasCargo = true;
		Accept(2, WithCargo());
		Assert.Equal("host", gate.WaitingFor(members));
		_characters.SaveHostCharacterData(WithCargo());
		Assert.Null(gate.WaitingFor(members));

		guest.InWorld = false;
		_session.FireRemoteSceneChanged(2, false);
		Accept(2, WithCargo());
		Assert.Null(gate.WaitingFor([members[0], members[1] with { InWorld = false }]));
		guest.InWorld = true;
		_session.FireRemoteSceneChanged(2, true);
		Assert.Equal("guest", gate.WaitingFor(members));
		Accept(2, WithCargo());
		Assert.Null(gate.WaitingFor(members));

		gate.Reset();
		Assert.Equal("guest", gate.WaitingFor(members));
	}

	[Fact]
	public void OldLayerOrRunCannotMakeANewArrivalReady()
	{
		_session.AddMember(2, "guest");
		var gate = CreateBoundGate();
		PodMember[] members = [Alive(2, "guest"), Alive(3, "dead") with { Alive = false }];
		var old = WithCargo();
		Accept(2, old);
		Assert.Null(gate.WaitingFor(members));
		_generation = new WorldGenerationMsg { RunEpoch = 8, LayerIndex = 9 };
		Accept(2, old);
		Assert.Equal("guest", gate.WaitingFor(members));
		Accept(2, WithCargo());
		Assert.Null(gate.WaitingFor(members));
		_characters.SaveCharacterData(2, old);
		Assert.Equal("guest", gate.WaitingFor(members));
		Accept(2, WithCargo());
		Accept(2, new CharacterDataMsg { Generation = _generation, HasCargo = false });
		Assert.Equal("guest", gate.WaitingFor(members));
	}

	private CargoTeamReadiness CreateBoundGate()
	{
		var gate = new CargoTeamReadiness(_session, () => _generation, _characters, () => _hostHasCargo);
		gate.Bind();
		return gate;
	}

	private void Accept(ulong owner, CharacterDataMsg snapshot)
	{
		_characters.SaveCharacterData(owner, snapshot);
		_characters.FireCharacterDataReceived(owner, snapshot);
	}

	private CharacterDataMsg WithCargo() => new() { Generation = _generation, HasCargo = true };

	private static PodMember Alive(ulong id, string name) => new(id, name, InWorld: true, Alive: true, Position: null);
}
