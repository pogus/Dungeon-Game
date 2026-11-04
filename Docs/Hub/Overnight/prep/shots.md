# Camera poses that reproduce the 27 user shots (user_feedback/NN.png)
Found by landmarks, then checked by rendering a temporary camera (destroyed after) and comparing side by side.
Check renders: `prep/shots_check/<pass>_NN.jpg` (outline on, 60 deg vertical FOV, 360 px high, same aspect as the shot).
The user shots are Scene-view screenshots (cropped), so FOV is approximate: use **vertical FOV 60**, near 0.1, and the shot's aspect.
Compute grass (`Grass System - Holder`) does not show in temp-camera renders; the user shots do show it.
Shots 01-15 were taken before package H, 16-27 after it. Items H archived (01 lanterns, 03 yard set, 06 pavilion, 07/11 props) are gone, so those renders show the place, not the subject.

Render recipe (what I used, read-only, scene untouched):
```csharp
HubShots.OutlineOff = false;                        // keep outline on = matches the user's view, and does not toggle the renderer asset
HubShots.OutputDir = "Docs/Hub/Overnight/shots/<PKG>";
HubShots.Shoot("NN_after", pos, lookAt, 60f, width, height);   // camera = LookAt(lookAt, Vector3.up)
```
Euler = (pitch, yaw, 0) of that LookAt, for a camera set by transform.eulerAngles. Quality: good = landmarks line up; approx = right place and
direction, framing differs by a few metres; representative = the exact instance cannot be told from the picture, pose shows the same object type.

| shot | camera position | look-at point | euler (x,y,z) | check render | match |
|---|---|---|---|---|---|
| 01 | (149.30, 65.00, 344.60) | (157.00, 59.50, 357.50) | (20.1, 30.8, 0) | c4_01.jpg | good (temple base wall; the 4 lantern crates + offerings are archived in _Archive_H) |
| 02 | (100.00, 74.00, 330.00) | (104.00, 61.00, 350.00) | (32.5, 11.3, 0) | c3_02.jpg | approx: original framed ~5 m closer to the ring |
| 03 | (112.47, 62.27, 229.36) | (115.03, 60.67, 234.02) | (16.8, 28.8, 0) | c1_03.jpg | representative: pre-H yard table set beside a cottage (now indoors); House_7 used |
| 04 | (121.09, 62.47, 232.07) | (120.08, 60.67, 236.67) | (21.0, 347.6, 0) | c1_04.jpg | representative: ForestCottage interior from the doorway (House_7) |
| 05 | (116.89, 61.37, 228.80) | (119.58, 61.27, 231.95) | (1.4, 40.5, 0) | c3_05.jpg | good framing on House_7 front-left corner (barrel now inside; exact cottage unknown) |
| 06 | (127.00, 65.00, 326.00) | (133.00, 63.00, 342.00) | (6.7, 20.6, 0) | c3_06.jpg | approx: subject Pavilion_Equipment (130.4,63.1,336) archived |
| 07 | (163.00, 64.00, 300.00) | (170.00, 55.00, 309.00) | (38.3, 37.9, 0) | c3_07.jpg | approx: jetty rebuilt since (Jetty_V3) |
| 08 | (158.00, 61.50, 285.00) | (149.00, 56.50, 303.00) | (14.0, 333.4, 0) | c3_08.jpg | approx: bridge B1_timber from its east bank |
| 09 | (118.00, 62.20, 245.00) | (118.00, 60.80, 252.00) | (11.3, 0.0, 0) | c1_09.jpg | representative: grey ruin (ruin_59); exact ruin not identifiable |
| 10 | (116.00, 63.50, 391.00) | (120.20, 62.50, 396.50) | (8.2, 37.4, 0) | c1_10.jpg | representative: two-pillar grey shrine (shrine_49; 38/39/43/58 are the same type) |
| 11 | (27.50, 64.50, 359.00) | (24.00, 59.50, 349.00) | (25.3, 199.3, 0) | c4_11.jpg | approx: House_13 shore spot, bridge B2 behind; original stands ~3 m further east |
| 12 | (58.00, 64.00, 384.00) | (66.00, 61.00, 392.00) | (14.9, 45.0, 0) | c1_12.jpg | representative: grey ruin plinths by a path (ruin_33 area) |
| 13 | (176.00, 67.00, 322.00) | (176.00, 62.00, 341.00) | (14.7, 0.0, 0) | c1_13.jpg | good (Quest_Pavilion + House_14) |
| 14 | (130.00, 73.00, 322.00) | (138.00, 62.00, 352.00) | (19.5, 14.9, 0) | c2_14.jpg | good (forecourt from SW; pavilion since archived) |
| 15 | (180.50, 63.30, 344.00) | (186.00, 61.00, 358.00) | (8.7, 21.4, 0) | c3_15.jpg | good (grey wedge slabs = Landmarks, temple wall left) |
| 16 | (172.50, 57.30, 301.50) | (169.50, 55.80, 310.00) | (9.4, 340.6, 0) | c2_16.jpg | good (fishing deck, floating Dock_lantern) |
| 17 | (129.80, 61.90, 203.60) | (126.00, 60.10, 205.40) | (23.2, 295.3, 0) | c3_17.jpg | good (House_9 tree-house yard) |
| 18 | (123.38, 62.37, 233.30) | (118.02, 60.87, 236.72) | (13.3, 302.6, 0) | c1_18.jpg | representative: cloned cottage interior (House_7) |
| 19 | (200.60, 62.60, 235.00) | (200.80, 60.00, 237.80) | (42.8, 4.1, 0) | c3_19.jpg | approx: House_33 yard (House_9 has the identical set); original ~1.5 m closer |
| 20 | (124.80, 61.94, 236.33) | (123.24, 61.94, 235.99) | (0.0, 257.7, 0) | c1_20.jpg | representative: House_7 window; all 21 cottage windows are identical |
| 21 | (172.00, 71.00, 328.00) | (178.00, 61.50, 344.00) | (29.1, 20.6, 0) | c1_21.jpg | good |
| 22 | (145.84, 61.43, 320.26) | (143.85, 62.03, 320.47) | (-16.7, 275.8, 0) | c1_22.jpg | representative: herbalist door + vase (House_18; 25/28 identical) |
| 23 | (187.60, 62.00, 335.40) | (190.20, 60.00, 331.50) | (23.1, 146.3, 0) | c3_23.jpg | weak: House_15 crate + pot; the original sees more river, pose not confirmed |
| 24 | (131.00, 74.00, 326.00) | (135.00, 61.00, 350.00) | (28.1, 9.5, 0) | c2_24.jpg | good |
| 25 | (22.90, 60.90, 351.20) | (22.80, 59.70, 348.60) | (24.8, 182.2, 0) | c3_25.jpg | good (House_13 net-mending spot) |
| 26 | (73.50, 62.80, 353.50) | (75.00, 59.90, 356.30) | (42.4, 28.2, 0) | c2_26.jpg | good (workshop House_23 yard: workbench + spade) |
| 27 | (128.00, 68.00, 340.00) | (136.00, 60.50, 348.00) | (33.5, 45.0, 0) | c4_27.jpg | approx: original slightly more top-down and closer |

House-relative poses (03, 04, 05, 18 on House_7; 22 on House_18) as local offsets, if another instance is preferred:
03 cam (-9,2.2,-4) look (-5.5,0.6,0) | 04 cam (0,2.4,-3.2) look (0,0.6,1.5) | 05 cam (-4.8,1.3,-5.5) look (-1.5,1.2,-3) |
18 cam (2.5,2.3,-2.5) look (-2,0.8,2) | 22 cam (-3.2,0.4,-4.4) look (-1.6,1.0,-3.2) — use `house.TransformPoint(local)`.
