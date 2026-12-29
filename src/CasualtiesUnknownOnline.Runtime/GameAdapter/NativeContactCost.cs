namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Hits per full condition, or negative pulses per battery charge for a powered tool.</summary>
internal static class NativeContactCost
{
	internal static int Uses(string id) => id switch
	{
		"primitivediggingtool" => 600,
		"makeshiftdiggingtool" or "trowel" => 400,
		"shovel" or "pickaxe" => 550,
		"woodshovel" or "makeshiftwrench" or "wooddiggingtool" => 300,
		"pitchfork" or "machete" or "sickle" => 380,
		"woodpitchfork" => 220,
		"minilaserdrill" => -700,
		"plasmacutter" => -1000,
		"heavydrill" => -420,
		"titaniumpickaxe" or "titaniummachete" => 3000,
		"sledgehammer" or "wrench" => 800,
		"woodpickaxe" => 140,
		"crudecleaver" => 250,
		"woodsickle" => 200,
		"rake" => 420,
		"claws" => 700,
		"titaniummultitool" => 2000,
		"woodtrowel" => 260,
		"flimsyknife" => 100,
		_ => 0,
	};
}
