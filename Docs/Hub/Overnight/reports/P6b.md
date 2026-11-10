# P6b: awakening polish (2026-11-10, Opus)

## Changed
- **Stone look**: the 6 heads, 4 towers and 24 ring pillars are on `P6_Stone_Awaken` (shader `Reliquary/Hub/StoneAwaken`). It is a lighter
  weathered stone (base 0.84/0.78/0.64, albedo lift 0.32) in the same triplanar family as the temple stone. There is also a cyan rim
  (strength 0.7, power 3.2) that ramps from 14 to 24 s through the global `_P6Awake`, set purely from t.
- **Heads**: rebuilt as carved faces in the Atlantis-tablet style (brow ridge, nose block, lip slit, cheeks, diamond eyes in their own eye mesh):
  GuardianMask 264 v (crest and ears), RuneTablet 264 v (long head, headband), CrownedHead 276 v (three crown spikes). All are under 300 v.
- **Portal overlap**: the original portal stone is hidden at 24.9 s (was 28.2), before the P4 frame rises at 25 s. Two dust puffs cover the cut.
  Checked with renders at 24.5/25.3/26.5/28 s (`P6b_portal_s*.png`): there is no longer any overlap or z-fighting.
- **Camera**: the eye camera starts on the P1 west landing at 1.7 m (clear of the pedestals) and slowly pushes in. New "intro" pose on the dais.
- **RenderFullCycle** (`AwakeningRender`): 42 s (6 s crystals plus 36 s awakening), aerial blend over the last 8 s, deterministic, no Play.
- Editor `Save()` for generated meshes now copies through the Mesh API (CopySerialized left the GPU copy stale, so renders showed old heads).

## Tests
- P6 Tests: REVERSE EXACT (dormant A0551F5A81B562D0 = after reverse), 6/6 walks PASS. Timeline, colliders and part list are unchanged.
- Console 0 errors. Scene saved dormant (t 0, sockets empty). One RenderFullCycle frame after the save leaves `isDirty` false.

## Renders
- `P6b_contact.png`: full cycle at v 0.5, 1.5, 2.5, 4.5, 6, 12, 20, 26, 30, 34, 38, 41.9 s (single frames `P6b_fc_v*.png`).
- `P6b_keys_contact.png` plus `P6b_t*_{eye|wide}.png`: the standard key frames. `P6b_head0..2.png`: head close-ups.

## Imperfect
- The stone is a little paler and greyer than the temple's brown stone. The heads read as clear faces, but the shade still differs.
- The intro frames (v 0-2.5) show the dais from a low angle. The crystals are small in frame, and at v 0.5 the first crystal is barely visible.
- Over the first ~20 s the eye path barely changes the framing (a slow push-in). The aerial blend at the end is the only big camera move.
- Heads close to the camera (left/right edge at t 1.0 eye) are cropped by the frame.
- No Play test and no network test. The full 1260-frame sequence was not rendered, only 12 sample frames (to keep CPU low).