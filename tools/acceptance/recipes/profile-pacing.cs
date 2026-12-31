// recipe: profile-pacing
// args: mode=s fps=n
// serves: play-session-profiler
// returns: ok, target, vsync. Use slow, cap or background to set the update rate. Clear restores Unity's original values.
CasualtiesUnknownOnline.Acceptance.ProfilePacingFixture.Set({{s:mode}}, (int){{n:fps}})
