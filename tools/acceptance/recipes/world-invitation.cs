// recipe: world-invitation
// args: mode=s
// serves: new-member-continue
// returns: ok, remaining
((System.Func<string>)(() => {
	var remaining = CasualtiesUnknownOnline.Acceptance.WorldInvitationFixture.Apply({{s:mode}});
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, remaining });
}))()
