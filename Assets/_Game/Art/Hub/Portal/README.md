# P4 temple portal (TEMPLE_Expedition/P4_Portal)

A large square portal that sits at the original ExpeditionPortal's pose and is driven entirely by one value,
`PortalFX.Activation` (0..1). At 0 nothing renders and the original portal is untouched. While the value is above 0,
the 22 original renderers listed in `hideWhenActive`, plus the original PortalLight, are hidden with
`forceRenderingOff` / `enabled`, and they come back at 0.

## Structure
- `Visuals/Frame`: Frame_Stone (20 boxes, stepped reveals), Frame_Runes (7 + 7 column glyphs and 9 header glyphs,
  23 different glyphs from a seeded permutation), Frame_Gems (8 bipyramids with 16 tris each). The frame rises from 17 m below.
- `Visuals/Core`: one quad with the `Reliquary/Portal/Core` shader, which draws a square-ish slow swirl, a calm centre and darker lanes under the rings.
- `Visuals/RuneRing_Inner/Mid/Outer`: 10/14/18 extruded glyphs, 42 different ones. Spin speeds are 10, -7 and 4 deg/s.
- `Visuals/LightShafts` (3 crossed additive cards), `Visuals/Motes` (48 GPU billboards, the cap is 64), `Visuals/GlowLight`.
- There are no colliders here. DoorWall and the other colliders of the original portal are never touched.

## Driving it (P6)
- `SetActivation(t)`: scrub from a timeline. Windows: frame 0-.30, frame runes .22-.55, gems .30-.45, core .35-.75,
  rings .50-.80, with the spin easing in over .55-1, shafts .60-.95, motes .65-1, light .35-.9.
- `SetState(t, spinSeconds, fxSeconds)`: fully deterministic, for video renders and late joiners.
- `Advance(dt)`: steps the clocks when `autoTick` is off. `AnimateTo(target, seconds)`: a linear ramp.
- The context menu on PortalFX has Preview / Activation 0, 0.5 and 1, Animate up/down, and Idle spin.
- Set `hideOriginalWhenActive = false` if P6 wants to hide the original portal itself.

## Rebuild / undo
- Rebuild: `Tools/Reliquary/Temple/P4 Build Portal` (`Assets/_Game/Scripts/Editor/Hub/PortalP4.cs`). This regenerates the meshes in
  `Meshes/`, the materials in `Materials/` and the children of P4_Portal.
- Undo: delete `TEMPLE_Expedition/P4_Portal`. The original portal has not been changed.
- Stone uses the shader copy `Reliquary/Hub/StoneMoving` (`_TexOffset`), so the texture stays fixed to the stone while it rises.
