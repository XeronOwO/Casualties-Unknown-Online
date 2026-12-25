# Colour vision options for the game view

- Status: Done
- Priority: Medium
- Date: 2026-12-25

## Player experience

Some players have trouble distinguishing hazards from the background. A flashing red spike
light and the small white dots on a jump pad are two examples. The underlying difficulty
varies by player and scene. Offer an optional palette for the entire game view without
revealing hazards or changing how much time players have to react.

Players compare colour swatches in Online → Preferences and choose the palette they find
easiest to read. The original colours are the default. Each player can change or restore
the colours immediately. The choice persists on that client and leaves teammates' views alone.

The balance constraint rules out brighter backgrounds, larger dots, outlines, longer flashes,
extra contrast, or treating a colour differently because it belongs to a trap. The same input
colour anywhere in the scene must give the same output. Never read trap or vision state.
In particular, no filter that preserves the neutral axis can distinguish two identical greys.
This tradeoff takes precedence over making a specific white dot stand out.

## Evidence and approach

On build 27388784, SpikeStabberScript.cs:35–45 drives both a flashing red light and a pulsing
side variant. JumpPadScript.cs uses its first child's sprite with native cooldown blinking.
The stock jumppadLight has four opaque white texels and renderer alpha 128/255. The turret and
both ceiling gun light sprites use red, while PlayerCamera.cs:3269–3279 tints a directional
warning. Other examples include coil sparks, moving geysers and pressure plate sprite changes.
Apply one post-process to the game camera, including ordinary scenery, without enumerating objects
or modifying those sources. Keep menus legible. An uncoloured point on a grey background may
remain just as difficult.

## Implementation notes

The local picker offers Original, Red to violet and Green to teal. The preview and the world
share a single map in linear light. Each output is a convex mix of channels preserving
Y = 0.2126 R + 0.7152 G + 0.0722 B. For any two pixels, the largest absolute channel
difference cannot increase under the map. Perceived differences may change in either direction.
Use the game's URP full-screen feature after its effects and before overlay UI. The ordinary
user LUT would run before biome grading in the game's LDR pipeline. A new material instance
uses only a linear lookup with unit exposure. Disable and release it when returning to Original.

The first hardware test failed. A two-stop table was sufficient mathematically but finite
bilinear weights moved 0.01 grey to (0.01143, 0.01172, 0.01086). The corrected pass uses
33 stops per axis and floating-point texels. The check now includes near-black samples
and tightens the linear tolerance from 0.001 to 0.0001.

## Colour checks

The game operates in linear space. Use the W3C definition of sRGB relative luminance
in linear light. Follow Xbox Accessibility Guideline 103 on the limits of internal
simulation. The results below describe colour pairs without a player trial.

For the first two preview swatches (red and green) and the next two (blue and green),
apply each palette, then the Machado, Oliveira and Fernandes matrix (2009, DOI
`10.1109/TVCG.2009.113`) in linear RGB using Colorspacious. Clip to gamut and
measure CIELAB distance (ΔE76). The severity
settings are probes. No diagnosis or threshold for noticing a trap follows from them.

| Simulated vision | Preview pair | Severity | Original | Violet | Teal |
|---|---|---:|---:|---:|---:|
| Protan | First | 60 | 16.49 | 42.03 | 17.07 |
| Protan | First | 100 | 9.89 | 41.87 | 12.58 |
| Deutan | First | 60 | 13.61 | 33.00 | 21.23 |
| Deutan | First | 100 | 7.57 | 27.08 | 21.66 |
| Tritan | Second | 60 | 31.58 | 23.43 | 17.39 |
| Tritan | Second | 100 | 9.83 | 9.73 | 15.79 |

Violet separates the first pair in both red–green simulations. Teal helps the second
pair at 100 and reduces separation at 60. Keep Original available and let the player
judge the preview and actual scene. Simulation tools are development-only.

As a second probe, compare the spike's source red with a neutral of equal luminance.
At severity 100, Original, Violet and Teal give distances of 49.35, 52.07 and 52.19
for protan but 64.41, 26.25 and 62.63 for deutan. This is a synthetic background.
Lighting and surroundings matter. In the jump pad textures the four white texels
sit over nearly neutral greys with channel spreads of 4 to 9 on the 0–255 scale.
Recolouring alone has little scope to help with that pair.

## Verification and scope check, 2026-12-25

- The 49 focused tests passed. Palette tests cover the off and unknown choices, client-specific
  save and reopen, 256 greys, 32,768 RGB inputs per scheme, extrema of channel differences
  and the two example pairs.
- The solution built with zero warnings and errors. All 8,259 functional tests passed.
  After updating the two production file counts, all 924 normative checks passed.
  Format verification passed after normalising line endings and a type qualification.
  The formatted build kept the same method bodies, signatures and type and member
  references as the three assemblies used in the live run.
- Game 27388784 with CUO `0.1.0+5700b696f5d82298e7a52ba5cb461ffe3f35e3a8-dirty`.
  Both clients matched all 58 Standard + Acceptance files. The sandbox also had its four
  existing PinyinSearch files. Each client verified 369 patch targets.
  SHA-256 for the plugin was `1367C988AC38166EE571AAC7A386729B77F59962EE8EC67F419C4C5B02522FDD`,
  Game Adapter `E477AA5FADCC89547B9550A1D9CF78231C50B017638777AE93DC25B15415A537`
  and Runtime `97A24EB9F06A559003D381195D3B903AAA99A09D1098125E0660B54E8E4F1B19`.
- Local evidence under `.acceptance/trap-cues-20261225-1047z/` includes the original
  `pair/report/report.md` failure and the corrected `checked/report/report.md`.
  The `world-palette` case passed at 11:15 UTC in a fresh IP session, with zero warnings
  or errors on either client during the case. The Chinese host selected Violet and the
  English guest selected Teal through the live dropdown. Each saved the choice, rendered
  one pass and returned to zero passes on Original. Switching one left the other alone.
  All 22 installed configuration files kept their original hashes.
- The actual materials rendered 16 test inputs each. The worst absolute luminance error
  was 0.000052 (rounded up) in linear RGB. Black and white were exact. The 0.01 grey
  returned within 0.000010 on every channel. Screenshots show the normal scene, tinted
  world and restored view with the overlay readable throughout. The local comparison
  in `retained/world-colours.png` uses unscaled crops from different frames at the
  same site. Lighting varies over time, so measure luminance on the controlled inputs.
- The same per-pixel rule covers the spike, jump pad, other cues and ordinary objects.
  It has no input for location, adjacent pixels, timing, visibility or trap identity.
  The original size, duration, occlusion and decision to act remain with the game and
  the player. A white cue against neutral surroundings gains no separate aid. This run
  verifies rendering and controls. It cannot predict whether a player will notice
  either cue or that every player will find the game equally difficult.

## Run sheet

- [x] Inventory actual signals and the game camera. Define how the filter preserves difficulty.
- [x] Implement the local preference, preview and reversible whole-view transform.
- [x] Check neutral colours, luminance, contrast bounds, representative confusions, GPU output and controls.
- [x] Check the full range of cues, local controls and balance constraints.
