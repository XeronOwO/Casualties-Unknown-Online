// recipe: melee-fatigue
// args: stamina=n
// One native unarmed swing. Use an isolated test run with clear reach.
((System.Func<string>)(() => {
	var b = PlayerCamera.main.body;
	if (!b || !b.conscious || !b.standing || b.attackCooldown > 0f) return "{\"ok\":false}";
	var before = b.stamina;
	try {
		b.stamina = {{n:stamina}};
		var power = b.slots[0].armPowerMult;
		var strength = b.actualStaminaStrength;
		HarmonyLib.AccessTools.Method(typeof(Body), "DoUnarmedAttack").Invoke(b, null);
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, power, strength, b.attackCooldown, b.consciousness, b.overEncumberance, b.stimulantMultiplier
		});
	} finally {
		b.stamina = before;
	}
}))()
