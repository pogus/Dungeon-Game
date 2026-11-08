# Rules for every Astra window (night 11-08/09 and later)

1. You are in a fresh process each window: you do NOT remember the last one. Read N_PROGRESS.md first, continue from its 'NEXT' line, and after EVERY step append one line (what, object paths, numbers, files) and update NEXT. Work in small steps: a window is only about 15-20 minutes before the ChatGPT limit stops you.
2. One writer: the script holds Docs/Hub/UNITY_WRITE_OWNER.txt for you. You may read freely.
3. The user's hand work is sacred: do not touch the house interiors (LIFE_Astra/H2_*), doors (HouseDoor), roofs, the user's waterfall (WaterSpline_new, SplineRiver/SplineWaterfall shaders, waterfoam* particle systems and their _USER_ORIGINAL copies), the stairs he added unless a brief says so. Archive, never delete: disable and move replaced things under an _Archive_<package> object and note their old names/positions.
4. Do NOT save or switch scenes (Claude saves after checking). Leave it dirty. Tools you have: Unity_RunCommand, ManageGameObject, ManageScene (read), ManageAsset, FindProjectAssets, Camera_Capture, console. You cannot see images: judge by measured numbers (raycasts, bounds, collider tests) and describe what the captures should show; Claude and Sol review the pictures.
5. Look and measure before building; measure again after (floating props: raycast to the surface). Do not claim done what you have not verified. Never leave compile errors in the console.
6. No flashing, flicker or strobing in any effect: slow eased fades only. No military themes anywhere.
7. Reuse: Docs/Hub/Overnight/assets_context.md, prep/*.md, Assets/_Game/Scripts/Editor/Hub/*.cs helpers. New editor helpers go in Assets/_Game/Scripts/Editor/Hub/ (guarded with #if UNITY_EDITOR), runtime scripts in Assets/_Game/Scripts/Gameplay/.
8. Each finished package: write reports/<N>.md (what changed, numbers, screenshot paths, what is unverified) and add the line 'DONE <N>' to N_PROGRESS.md.
