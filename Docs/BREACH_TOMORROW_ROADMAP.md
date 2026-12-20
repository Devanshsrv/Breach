# BREACH: CONTAINMENT — Gameplay Roadmap (Day 2)

Audit date: 2026-11-29 · Scene: `Assets/Scenes/BREACH_Environment.unity` · Unity 2022.3.62f1 · URP 14.0.12

All names and positions below come from the saved scene. Units are metres. Floor walking height is **y = 0.2**. +Z is "forward" from the spawn.

---

## ✅ Arena, dash, tracers (2026-11-30)

- **Bigger final arena** (`Phase4Builder.BuildArenaAnnex`): the containment chamber's lower east wall (z 70–82) is opened into a new 12 × 12 m annex (x 34–46, 4 m ceiling under the chamber's upper wall tier). The front clutter (toppled pod, two consoles, knocked container) moved to the annex walls and the east twin generator that stood in the opening is switched off: ~18 × 10 m of open floor from the chamber's right lane through the annex. The boss now wakes in the annex (40, 76.4); anchors and 5 spawn points use it; extra alarm/calm lights and a shells pickup there. NavMesh/occlusion re-baked, all 12 finale enemies reachable.
- **Dash** (`ThumbstickDash` on the XR rig): double-flick the right (movement) stick in a direction → 2.6 m burst over 0.14 s relative to the view, distance-based so hitches can't shorten it, walls stop it, 0.9 s cooldown, whoosh + pulse. Verified: 2.60 m forward, blocked at the corridor wall, cooldown enforced.
- **Bullet tracers** (`BulletTracers`): pooled additive streaks from muzzle to impact. Rifle warm yellow 1.6 cm / 0.09 s; shotgun 8 thin orange pellet streaks / 0.07 s.

---

## ✅ Post-completion fixes — audio, deaths, recoil, ranges, UI depth (2026-11-30)

Built by `Assets/BREACH/Editor/Phase6Builder.cs`.
- **Audio (root cause):** all sounds are generated in code; `AudioSettings.Reset` — and any audio re-initialisation (Quest output change) — wipes their samples. The previous watchdog reset audio when the Quest menu muted the app, killing all sound for the session. Now `BreachSfx` rebuilds any clip that has lost its data on access, and `AudioWatchdog` never resets: it repairs sources on `OnAudioConfigurationChanged`, on focus regain and every 2 s (swaps in rebuilt clips, restarts loops). Verified: forced `AudioSettings.Reset` → repaired the same frame, output level stays ≈ 0.015.
- **Deaths:** the killing shot no longer queues a hit reaction (it beat the death transition, leaving bodies standing). On death the AI resets triggers, cross-fades straight to Die, and animates even off-screen; a safety topple runs if the body is still upright. After 3 s the body sinks into the floor (1.4 s) with an ember burst (`BREACH_EnemyDeathFx.prefab`) and is removed.
- **Rifle recoil:** `RifleRecoil` grab transformer runs after the two-hand transformer and kicks the held rifle about the grip (pitch + random yaw + push-back), moving the real muzzle. 5-shot burst: 27.5° climb one-handed vs 5.5° two-handed; two-handed also recovers ~2× faster.
- **Ranges:** rifle hitscan 80 → 250 m, no falloff. Shotgun 18 per pellet (8 pellets) to 4 m, falling to 1.5 at 14 m, max 22 m.
- **UI depth:** every head-placed, wrist and boss panel uses the always-on-top UI material; event messages also pull in front of any wall/prop on the gaze line (min 0.45 m) and shrink to keep the same apparent size. Pickup toasts are on top too.

---

## ✅ Play-test fixes — HUD, controls, walkway, shotgun guide (2026-11-30)

Built by `Assets/BREACH/Editor/Phase5Builder.cs` (+ Phase 3 rebuild for the electrical room).
- **Room task HUD** (`RoomTaskHud`, `RoomArea`, `GAMEPLAY/ROOMS`): persistent panel top-left of the view (30 cm at 0.8 m, follows the head, drawn over geometry). 28 named rooms; each shows its task, advancing with the puzzle outcomes; containment reads live from `BossEncounter` (kills k/5, exposed, capsule, core, exit); rooms without a task show the mission objective. Room hints and hazard/lever warnings no longer pop up — they flash the HUD.
- **Pickups:** `PickupToast` shows "+1 MAGAZINE" etc. floating up from the item instead of the head-height panel. Event messages now follow your gaze (25° down / 30° up max).
- **Pipe gallery / electrical room:** the two low pipe sections lying across the electrical doorway are hidden. The live zone now covers only the flooded middle (x 24.1–29, z 11.3–19.3); an insulated rubber walkway (yellow-edged) runs along the north and west walls between both doors (closest approach 0.35 m, verified no damage). The shells reward moved onto the live floor, so the breaker still matters.
- **Controls** (`GameControls`, Input System, left controller): **X** toggles infinite health (HUD footer shows TEST MODE); **Y** held 1.5 s restarts the scene, or one press on the death/mission-complete panels (both now say so).
- **Shotgun:** `ShotgunLoadGuide` on the prefab — while a shell is held and the tube isn't full, a glowing ghost shell + pulsing ring mark the loading port and a guide line runs from the shell to it.

---

## ✅ Polish pass — UI, audio, lighting (2026-11-30)

- **UI:** all 50 world-space canvases audited by script (facing, embedded, occluded): 0 problems left. Puzzle labels built by `Phase3Builder.Label` were mirrored (canvas faced the viewer) — fixed by turning them 180°. Wall signs now use `Phase2Builder.WallSign`, which snaps them flush onto the wall behind; six were moved off door frames, pipes, a wall lamp and the hall generator. Phase 1 "CREW QUARTERS" sign at the combat room doorway turned to face the combat room; "EVAC ROUTE OPEN" turned to face into the chamber; override switches/key numbered 1-2-3 left to right; armory key plate no longer sunk into the wall.
- **Audio:** `ProjectSettings/AudioManager` *Enable Output Suspension* turned **off** (mobile power saving that can leave Unity audio silent after focus loss). New `AudioWatchdog` (auto-created at scene load): quiet 2D facility ambience, logs the listener's real output level every 2 s as `BREACH_AUDIO` in logcat, and re-initialises audio if sounds are playing but the output is zero for 6 s. Measured on the Quest 3: output RMS ≈ 0.015–0.023 with the ambience, no resets needed.
- **Lighting:** a leftover directional light ("L", intensity 1.3; without shadows it lit every interior evenly) is disabled; flat ambient 0.2 → 0.08. `Assets/BREACH/Editor/LightingPass.cs` adds 10 dim fill lamps where the sun was the only light (infirmary — also switched off by the ambush —, optional corridor, combat room, storage, generator-hall emergency, security office, lab east, a battery lamp on the crew generator). Crew quarters are now actually dark (red emergency pulse) until the generator runs.

---

## ✅ Phase 4 — Containment finale and the Breach Blaster (2026-11-30)

Built by `Assets/BREACH/Editor/Phase4Builder.cs` (`BuildAll()`: boss controller + prefab, Blaster on the XR rig, `GAMEPLAY/PHASE4`). Verified in the Editor with scripted hands and controller poses, not on a headset.

**Flow (`BossEncounter`):** after both security switches, walking 1 m into the containment chamber → lights stutter out, red alarm, SUBJECT ZERO breaks its stasis field and roars → fight. Waves (never endless): W1 2 Crawlers at 5 s · W2 Monster + Crawler at boss ≤ 70 % or 45 s · W3 Crawler + Monster + Crawler at ≤ 40 % or 90 s; 2 reserve Crawler pairs only if every add is dead and the Blaster is still short. **5 kills arm the Blaster** (gauntlet glow + wrist bar + messages). Boss's next slam opening becomes EXPOSED (or it overloads into it after 16 s) → Blaster hit kills it → adds collapse, lights calm, 5 s breather → capsule shield goes unstable → **second Blaster shot** shatters the capsule → core grabbable → core taken: evac door + storage shortcut unlock, extraction signs, existing extraction completes the mission.

**SUBJECT ZERO** (`BossController`, `BREACH_SubjectZero.prefab`, monster model ×2.15, dark violet skin with cyan rim light, glowing chest core, shoulder crystals). 1400 HP, body armour ×0.4, chest core ×1.5 (×3 while winded/staggered/exposed). Weapons can't take it below 10 % (`EnemyHealth.minHealth`). Attacks: **Slam** (1.5 s wind-up, red ring grows on the floor, 30 damage inside 3.6 m; tracks you for the first 60 % then commits) → 2.6 s winded window; **Volley** (1.1 s chest charge, 1 / 3 / 3-fast slow orbs, 15 each, dodgeable, can be shot down); **reposition** to a far anchor every third cycle; **stagger** after 240 damage. 1.3–2.3 s gaps between attacks. Exposed = 10 s kneel, white-hot core, halo, light, bar says FIRE THE BLASTER; missed → it recovers and re-exposes after its next slam.

**Breach Blaster** (`BreachBlaster` on the XR Origin, `BlasterBolt`): no held weapon. Gather = both hands empty, ≤ 30 cm apart (42 cm to keep), ≥ 10 cm in front of the head, between 0.9 m below and 0.15 m above eye level, 0.15 s settle → ~1 s charge (orb between the hands, light, rising tone, haptics). Fire = thrust both hands forward (≥ 0.85 m/s, ≥ 32 cm out) **or** hold them extended 0.5 s **or** trigger (fallback, reads the existing XRI Activate actions). 3 s cooldown; hands must drop/part before the next charge. Aim = arms + head direction; aim assist locks a registered target within 20° yaw / 35° pitch and the bolt homes onto it, passes other targets and props < 3.5 m, blows through regular enemies (400 dmg). Disabled while either hand holds anything.

**Changed existing code:** `EnemyHealth` (`minHealth`, `Kill()`), `DamageZone` (`multiplier` property), `BreachSfx` (+9 sounds). Scene: three chamber props moved to the back corners to open an arena; the shattered tank glass is on Ignore Raycast so shots pass through it; the core is kinematic until the capsule breaks. NavMesh `NavMesh-BREACH-Phase2 5.asset`, occlusion re-baked.

---

## ✅ Phase 3 — Exploration, puzzles and hazards (2026-11-30)

Built by `Assets/BREACH/Editor/Phase3Builder.cs` (`BuildAll()`; rebuilds `GAMEPLAY/PHASE3` each run and re-applies its edits to existing lights with absolute values). Verified in the Editor with scripted hands, not on a headset. The main mission is unchanged; every Phase 3 puzzle sits on a side branch, so none of them can softlock the run.

| Puzzle | Where | How | Result |
|---|---|---|---|
| P1 Auxiliary power | Generator hall, west wall | Carry the spare fuse from Equipment Storage (crate by the door, amber light) to fuse box F-2 (6.3, 1.4, 12.35); then pull the breaker lever (6.3, 1.35, 16.45) through its arc. The lever is dead (red, rattles, hint) until the fuse is in | Hall goes from dim emergency to full light; electrical room live current and all pipe gallery steam vents shut off |
| P2 Armory override | Security office | Three toggles on a pedestal by the monitoring desk (34.75, 54.72). Match the OVERRIDE KEY lamps beside the armory door (UP-DOWN-UP; switches start DOWN-UP-DOWN) | Armory door opens, alarm lights turn white. Cache: 2 mags, 2 shell boxes, 1 med kit |
| P3 Ventilation purge | Research lab, west wall (−25.6, 1.3, 32.6) | Grab the valve wheel and turn it ~300° (4 progress lamps), standing in the toxic gas | Gas stops and fades, two extract fans spin up |
| P4 Crew backup generator | Crew quarters, east wall (−15.05, 52.55) | Room is dark (red emergency pulse). Yank the starter cord twice (≥ 32 cm each) | Lights on, supply locker on the south wall swings open (mag, shells, med kit), a Crawler sleeping in the dark wakes 2 s later |

| Hazard | Where | Behaviour | Neutralised by |
|---|---|---|---|
| H1 Live current | Electrical room (zone x 23–29, z 11.3–21) | Flooded floor, 4 arcs, 4 spark emitters, flickering blue light, crackle. 10 damage / 0.5 s while inside. Warning signs at both doors and a hint 1.6 m before the zone | P1 |
| H2 Steam vents | Pipe gallery z 24, 30.4, 35 | 5.2 s cycle: amber lamps blink + hiss + wisps for 1.3 s, then a 1.5 s burst (8 / 0.45 s). Staggered 1.75 s so there is a rhythm to cross | P1 (or time the crossing) |
| H3 Toxic gas | Whole research lab | Green haze, leak jet, green light. 4 damage / s | P3 |

**Other additions:** 8 more pickups (armory 5, electrical room shells, gallery mag between vents, research med kit) + 3 in the crew locker. Story props: checkpoint barricade with blood, failed evacuation in the evac corridor (EVACUATION SUSPENDED sign, drag marks), blood traces in the lab and infirmary, INCIDENT 03:12 note at the research lab, FACILITY LOCKDOWN screen in the security office, a ceiling panel that drops ahead of you in the medical corridor (harmless), flickering gallery/crew corridor lights, pulsing evac alarm. Hint messages the first time you walk into each puzzle room.

**New scripts:** `Interaction/` PullLever, ToggleSwitch, SwitchPanelPuzzle, ValveWheel, PullCord, PuzzleOutcome (one call → doors, hazards, lights, machines, encounters, lamps, message), InteractionUtil · `Hazards/` HazardZone (Constant / Cycle), ElectricArc · `World/` HintZone, FallingProp, FlickerLight, Spinner, LoopingSfx, SwingDoor. **Changed:** `ItemSocket` now seats an item released inside its radius two frames after the hand's deferred detach (the fuse could drop straight through before); `BreachSfx` has 11 new procedural sounds; `Phase2Builder` helpers are `internal` (Pickup/Sign return their object). The lab generator in front of the security office doorway is disabled. NavMesh re-baked (`NavMesh-BREACH-Phase2 3.asset`), occlusion re-baked.

---

## ✅ Phase 2 — Weapons and enemies (2026-11-30)

Built by `Assets/BREACH/Editor/Phase2Builder.cs` (each step idempotent; scene content under `GAMEPLAY/PHASE2`). Verified in the Editor with scripted hands, not on a headset.

**Shotgun** (`BREACH_Shotgun.prefab`, model `Weapons_FREE/shotgun_001` at 0.55 scale; `ShotgunController.cs`). Same grab stack as the rifle (XRGrabInteractable + XRGeneralGrabTransformer + WeaponGrabRules): first hand = pistol grip/trigger, second hand = pump. Pump: pull the fore-end back ≥ ~6 cm, push forward ≥ ~5.5 cm → chambers a shell; can't fire with the pump back or nothing chambered. 8 pellets, 5.5° cone, 15 → 3 damage per pellet from 4 m to 18 m (one-shots a standard monster at 3 m; ~10 damage at 16 m). Tube 6, starts with 4 and none chambered. Shells: chest holder on the right side of the chest (`SHELL_HOLDER`, `ShellPouch.cs`); push a shell into the loading port under the receiver. Picking the shotgun up the first time adds 8 shells to the holder. Holster: left shoulder (`LeftShoulderSlot (shotgun)`); `WeaponSlot.cs` keeps rifle/shotgun out of each other's slot. Found in the Security Office on a lit table (39.3, 49.2) with a +6 shell box; signs in the lab and office.

**Enemies** (all use `EnemyAI` + `EnemyHealth`, prefabs copied from `BREACH_Monster`, skins from the monster pack, attack clip via override controllers):

| | HP | Speed | Attack | Notes |
|---|---|---|---|---|
| Monster (existing) | 100 | 1.9 | 15 / 1.9 s | unchanged |
| Crawler (yellow, 0.62 scale) | 45 | 3.6 | 9 / 1.1 s, range 1.4 | 3 rifle hits, 1 close shotgun shot |
| Brute (purple, 1.45 scale) | 320, body armour ×0.6 | 1.25 | 30 / 3.2 s, range 2.6, 1.15 s wind-up | head weak point ×2.5 (glows, flares during wind-up); only flinches from ≥ 30 damage; stepping back during the wind-up avoids the hit |
| Ambusher (pale, 1.05) | 90 | 2.4 | 14 / 1.6 s | dormant until its trigger |

**Encounters** (`GAMEPLAY/PHASE2/ENCOUNTERS`): E1 hub monster · E2 Crawler in the service access (sees you through the door from the east corridor) · E3 combat room: existing monster + Crawler, reward crate · E4 Brute in the generator hall (storage supplies behind it) · E5 on power restored: monster + Crawler burst out of the decon room · E6 Ambusher in cold storage when you enter the infirmary (lights die, red alarm) · E7 on core collected: monster in the hub + Crawler in the security office. 10 enemies, 5 active at start, the rest inactive until their trigger (`EncounterActivator.cs`).

**Supplies** (`AmmoPickup.cs`, touch + grip): 6 rifle magazines, 4 shell boxes (+6), 4 med kits (+40), placed after encounters (lab, security, storage, crew quarters, research lab, decon).

**Changes to existing code:** EnemyAI gained archetype tuning fields, `ForceAlert`, wind-up telegraph, one hit-sound per pellet burst, and commits to its swing direction (no tracking during the wind-up). EnemyHealth gained an armour multiplier + `TakeDamageDirect`. MissionDoor disables a carving NavMeshObstacle on unlock. MissionManager.ShowMessage has a duration overload. New sounds in BreachSfx.

**Navigation:** locked doors carve the NavMesh until unlocked; door panels have NavMeshModifier (ignore) so the baked mesh runs through doorways. The bake must run with NavMeshObstacles disabled (the builder does this) and is saved as a new asset (`NavMesh-BREACH-Phase2 1.asset`; the older `NavMesh-BREACH*.asset` files are unused). A Control Point B server rack (blocking the decon doorway) is disabled and a security-room chair moved.

---

## ✅ Phase 1 — World expansion (2026-11-30)

Floor area 103 → 197 grid cells (4 × 4 m). Everything new is under `BREACH_ENVIRONMENT/EXPANSION`, built by the editor script `Assets/BREACH/Editor/Phase1Expansion.cs` (menu-less; it rebuilds the whole `EXPANSION` group each run, and opens doorways by **disabling** single existing wall pieces, never deleting them). `LevelKit.cs` is the reusable room builder (cells → floor, ceiling, perimeter walls, door frames). New reference markers: `NAVIGATION_REFERENCE/EXPANSION_REFERENCES` (rooms plus `FUTURE_PUZZLE_*`, `FUTURE_ENCOUNTER_*`, `FUTURE_REWARD_ARMORY`).

| Area | Cells (x, z centres) | Connects to | Notes |
|---|---|---|---|
| Hub upgrade | existing x −4..4, z 28..36 | — | Ceiling raised to 8 m, 4 tall pillars, screen, wing signs |
| Maintenance: service access | x 12, z 24..28 | progression corridor (door at 12,30) | Amber |
| Maintenance: generator hall | x 8..20, z 8..20 | service access, electrical, storage | Breaker panels = future puzzle |
| Maintenance: electrical room | x 24..28, z 12..20 | hall, pipe gallery | Electrical panels = future puzzle |
| Maintenance: equipment storage | x 8..16, z 0..4 | hall; **shortcut door to entry (6,4)** | Lever beside the door, storage side |
| Pipe gallery | x 32, z 20..36 | electrical, security checkpoint | |
| Security checkpoint | x 32..40, z 40..44 | gallery, security office | Blue + red alarm |
| Security office | x 32..40, z 48..56 | checkpoint, **lab (door at 30,52)**, armory, evac corridor | Monitoring consoles = future puzzle |
| Armory | x 44, z 48..52 | security office | **Locked** (future keycard / reward) |
| Evac corridor | x 36, z 60..68 | security office; **containment (door at 34,68)** | Door opens only with the lever inside containment |
| Decon checkpoint (containment approach) | x 32, z 60..64 | security control room (door at 30,64) | Behind the power door; security room lights retinted red |
| Medical corridor | x −8..−4, z 20 | main corridor (door at −2,20), infirmary | White/teal |
| Infirmary | x −20..−12, z 16..24 | medical corridor, research lab, cold storage | |
| Specimen cold storage | x −24, z 16..20 | infirmary | |
| Research lab | x −24..−16, z 28..36 | infirmary, crew corridor; sealed blast door to the old blocked route | |
| Crew corridor + crew quarters (optional) | x −20, z 40..44; x −24..−16, z 48..60 | research lab, connector → **combat room west wall (−10,56)** | Warm light; loop back to the optional route |

**Loops:** main corridor → medical → research → crew quarters → combat room → optional corridor → hub. Lab ↔ security office ↔ gallery ↔ maintenance ↔ progression corridor. After the core: containment → evac corridor → security → gallery → maintenance → storage shortcut → entry/extraction.

**Rendering:** occlusion culling baked (`OcclusionCullingData.asset`, smallest occluder 3 m); NavMesh re-baked over the new area (same asset). New lights 28 (68 enabled in total, no shadows). Hydroponic/plant materials converted from a legacy tree shader to URP Lit (alpha clip).

**For Phase 2:** shotgun, new enemies (encounter markers are placed), puzzles at the breaker/electrical/monitoring props, armory keycard, hazards, boss, Breach Blaster. Re-bake the NavMesh and occlusion culling after any layout change (disable the XR Origin during the NavMesh bake).

---

## ✅ Step 0 — DONE (2026-11-30)

The project setup is complete and the active platform is **Android**. A backup of the original settings is in `Docs/settings_backup_before_xr_*`.

| Area | Now |
|---|---|
| Packages | Input System **1.19.0**, XR Plug-in Management **4.7.0**, OpenXR **1.17.1**, XR Interaction Toolkit **3.5.0** (3.x API, not 2.x), AI Navigation **1.1.7** (+ XR Core Utils 2.5.2 as a dependency) |
| XR Plug-in Management | OpenXR loader for **Android** and **Standalone** (Standalone lets you play in-editor over Quest Link). Initialize XR on Startup is on. Config: `Assets/XR/` |
| OpenXR (Android) | Meta Quest Support (target devices: Quest, 2, Pro, **3**, 3S), Oculus Touch + **Meta Quest Touch Plus** profiles, Single Pass Instanced, Depth 16-bit, Latency Optimization = Prioritize Input Polling |
| OpenXR (Standalone) | Oculus Touch + Meta Quest Touch Plus profiles |
| Input handling | **Both** (old + new). Editor was restarted, so the new backend is active |
| Android player | Min API **32**, Target Automatic, **ARM64** only, **IL2CPP**, **Vulkan** only, **ASTC**, Landscape Left, package `com.breachteam.breachcontainment` (change it if you want a different ID) |
| Rendering | New `Assets/Settings/URP-Quest.asset` (+ `URP-Quest-Renderer`): HDR off, MSAA 4x, additional lights per-pixel ×4, no shadows, no depth/opaque texture, no SSAO. Quality level 0 ("Performant") now uses it and is the **Android default**; the editor previews at that level too. The original Performant/Balanced/HighFidelity assets are unchanged |
| Physics | Fixed Timestep **0.013889** (72 Hz) |
| Build Settings | `BREACH_Environment` index 0 (enabled). `SampleScene` is kept but disabled |
| Samples imported | `Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets` (contains `Prefabs/XR Origin (XR Rig).prefab` and the input actions) and `XR Interaction Simulator` (lets you test without a headset) |
| OpenXR validation | Android: 0 errors. 1 warning about SSAO; it comes from the project-wide default pipeline (HighFidelity), **not** the Quest path. Standalone: 0 issues |

**Still to do in later steps:** bake a NavMesh (step 10, package now installed), add gameplay layers (Player/Enemy/Weapon/Interactable), and do a first test build to the headset. Install the Android SDK/NDK/OpenJDK via Unity Hub if a build complains about them.

---

## ✅ Sprint 3 — Puzzles, objective, extraction, optional reward (2026-11-30)

Verified in the Unity Editor with scripted hand grabs (not on a headset). Scripts: `Assets/BREACH/Scripts/Mission/`. Scene objects: `GAMEPLAY/MISSION/…`.

**Mission flow (MissionManager, strictly in order, each step fires once):**

| # | Step | Where | What happens |
|---|---|---|---|
| 1 | Restore power | Lab: cell on the table at (20.3, 1.4, 52.2), socket on the pedestal at (24.55, 1.2, 48.7) | Grab `PowerCell`, release it within 25 cm of the socket (cyan glow); it snaps in and is locked. Power door at z 58 opens, its lamps and the containment "power" lamp go green, glow turns green |
| 2 | Containment access | Security room: `SecuritySwitch_A` (19, 1.1, 62) and `_B` (29, 1.1, 62) on the control panels | Touch a lever and squeeze grip (or trigger). Each latches once (knob + wall lamp green). Both → containment door at z 66 opens, "security" lamp green |
| 3 | Retrieve core | `ContainmentCore` (orange) on `CoreCradle` at (24, 1.2, 71) in front of the shield generator | First grab counts as collected; the player can carry it or drop it |
| 4 | Extract | `ExtractionZone` at the facility entrance (0, 0.2, 3), marker `EXTRACTION_REFERENCE` | Green pad + pillar appear. Head inside the 3.6 × 3.6 m area → MISSION COMPLETE panel, enemies stand down, player becomes invulnerable |

**Optional reward:** `SupplyCrate` on the reward-room table (0, 1.26, 68.6). Red lamp while `BREACH_Monster` lives (touching it shows "CRATE SEALED"); after the kill the lamp turns green and grip opens the lid: **+2 spare magazines in the body pouch and full health.**

**UI:** objective line added under the wrist health panel (`WristHealthDisplay/ObjectivePanel`); 4-second world-space message panel (`GAMEPLAY/UI/MissionMessagePanel`) placed 1.5 m ahead on each step; `MissionCompletePanel` at the end. Both panels are copies of the existing GameOverPanel.

**Small additions to existing scripts:** `MagazinePouch.AddSpares(int)`, `PlayerHealth.Heal(float)` + `invulnerable`, three new procedural sounds in `BreachSfx` (confirm, power-up, switch).

**Known limits:** no headset test yet; doors open once and stay open (no proximity close); the core doesn't need to be carried to extraction; no restart after mission complete or death (stop/start Play); the NavMesh wasn't re-baked (enemy never leaves the optional route, so the doors don't matter to it).

---

## ✅ Sprint 2 — Shooting, physical reload, enemy AI, health, combat UI (2026-11-30)

**Verified in the Unity Editor only. Not tested on the headset.** Editor tests used the real right-trigger binding (simulated XR controllers) for firing, and drove grabs and hand poses through the XR Interaction Manager.

| System | Implementation |
|---|---|
| Firing | `Scripts/Weapons/RifleController.cs` on `BREACH_Rifle`. Uses the XRI *Activate* (trigger) from the **primary-grip hand only**; the support hand's trigger is ignored. Automatic, 0.11 s between shots (~545 rpm). One hitscan `Physics.Raycast` from `References/Muzzle` per shot (80 m, 20 damage). Hit mask excludes Player, Weapon (rifle and magazines), Grabbable, Ignore Raycast and UI. Damage goes to `IDamageable` via `GetComponentInParent`, so it applies once per shot. Fires only when held by a hand AND a magazine with rounds is seated; otherwise a dry click |
| Feedback | Muzzle flash (1-particle additive burst + 40 ms point light), pooled world-space impact sparks (blood-red on enemy hits), haptics (primary 0.7 / support 0.35), procedural gunshot and dry-click audio (`Scripts/Combat/BreachSfx.cs`; replace with authored clips later) |
| Magazine | Prefab `Prefabs/Weapons/BREACH_RifleMagazine.prefab` (pack's `rifle_magazine_001`, scaled 0.52). Rigidbody, box collider, XRGrabInteractable (interaction layer **Magazine**, physics layer Weapon). `Magazine.cs` holds its own rounds (30), so rounds never duplicate. Empty magazines left on the floor despawn after 60 s; partly full ones stay and can be reused |
| Magazine well | `BREACH_Rifle/References/MagazineSocket`: XRSocketInteractor + `MagazineWell.cs`. Spawns the starting magazine. **Removal:** grab the seated magazine with a hand. **Insertion:** a hand-held magazine snaps in only within **7 cm** of the seat and within **40°** of alignment. The socket never auto-grabs loose magazines. A magazine just pulled out must move 15 cm clear before it can be re-inserted |
| Pouch | `XR Origin/PLAYER_SYSTEMS/BODY_ANCHOR/MAGAZINE_POUCH` (left-front waist, body-relative). `MagazinePouch.cs`: **3 spare magazines** total, one shown at a time, restocks 0.35 s after you pull one. Doesn't accept magazines back |
| Enemy | Prefab `Prefabs/Enemies/BREACH_Monster.prefab` (Fantasy Monster 01). NavMeshAgent (1.9 m/s), capsule hitbox on physics layer **Enemy (11)**, kinematic rigidbody, `EnemyHealth.cs` (100 HP), `EnemyAI.cs` (Idle → detect within 11 m with line of sight, or when shot → Chase → Attack within 1.9 m: 15 damage once per swing after 0.6 s, 1.9 s cooldown → Dead: stops, Die animation, colliders off). Thinks every 0.2 s. Animator `Animations/BREACH_Monster.controller` (Speed blend Idle/Walk/Run, Attack, Hit, Die; looping copies of the in-place clips in `Animations/`). Procedural roar, swipe, hit and death sounds |
| NavMesh | `GAMEPLAY/NAVIGATION/NavMeshSurface` (AI Navigation, physics colliders; excludes Player, Weapon, Grabbable, Enemy, UI). Data `Assets/Scenes/BREACH_Environment/NavMesh-BREACH.asset`. Locked doors block it correctly. **Re-bake after changing the layout** (select the NavMeshSurface → Bake; disable the XR Origin while baking so its body triggers aren't included) |
| Encounter | One enemy at `GAMEPLAY/ENEMIES/ENEMY_SPAWN_COMBAT_A` (0, 0.16, 63.8), guarding the reward doorway and facing the combat-room entrance |
| Player health | `Scripts/Player/PlayerHealth.cs` on the XR Origin: 100 HP, 0.25 s grace period after a hit, red edge vignette (`Main Camera/DamageVignette`, fades; no camera shake), haptics on both hands, hurt sound. **Death:** move and turn providers disabled, enemies stand down, `GAMEPLAY/UI/GameOverPanel` ("YOU DIED") placed 1.6 m in front of the player |
| UI | World-space only (no screen-space canvases). Rifle `AmmoDisplay` (rounds in magazine + reserve rounds in pouch) on the left of the receiver; `Left Controller/WristHealthDisplay` (HP number + bar). Text updates only on change, using cached number strings |
| Layers | New physics layer 11 **Enemy** (Project Settings → Tags and Layers) |

**Editor results:**
- Trigger auto-fire emptied 30 rounds, then dry-clicked and stopped; the release event arrives.
- Reload: pulled the seated magazine (counter `--`), it didn't re-seat at the well, dropped it, took a pouch spare (pouch restocked, reserve 90 → 60), it did NOT snap at 12 cm, it snapped at 3 cm (0 mm error), ammo 30, support hand regrabbed, fired again. A second reload left 1 spare.
- Enemy idle at 12 m, chases at 9.8 m (line of sight), paths around cover, attacks (player 100 → 85).
- 5 hits kill it (100 → 0 in 20s); after death: agent off, colliders off, Die animation, no more damage.
- Player death: HP 0, YOU DIED panel, locomotion off, enemy idles.

**Known limitations / next steps**
- Headset test needed: trigger feel and fire rate, magazine insertion tolerance (7 cm / 40°), pouch reach, ammo/wrist panel readability, vignette strength, enemy speed vs player (1.9 vs 2.0 m/s).
- Sounds are procedural placeholders, and there's no recoil animation (haptics only).
- If the primary hand lets go while the support hand still holds the rifle, the rifle re-snaps to the support hand (XRI default), which then becomes the trigger hand.
- No restart after death yet (out of scope): stop and restart Play mode.
- **Important for anyone editing scripts:** set Preferences → General → *Script Changes While Playing* = *Recompile After Finished Playing*. During testing, a delayed recompile mid-Play wiped XRI runtime state (held objects froze in mid-air and "routine is null" errors appeared). Always let Unity finish compiling before pressing Play.

---

## ✅ Sprint 1 — VR player, locomotion, grabbing, rifle handling (2026-11-30)

**Verified in the Unity Editor only.** The headset has NOT been tested yet. In the editor, interactions were driven through the XR Interaction Manager and locomotion through simulated XR controllers on the real input bindings.

| Item | Where / what |
|---|---|
| Player | `XR Origin (XR Rig)` (XRI 3.5 Starter Assets prefab instance) at `PLAYER_START_REFERENCE`, Floor tracking, physics layer **Player**. `PREVIEW_CAMERA` removed. One `XR Interaction Manager` at scene root |
| Movement | **Right stick** = smooth move, 2.0 m/s, head-relative (`Locomotion/Move` → `XRI Right Locomotion/Move`). Measured 2.00 m/s in editor |
| Turning | **Left stick** = snap turn 45° (`Locomotion/Turn` → `XRI Left Locomotion/Snap Turn`), turn-around off, repeats every 0.5 s if held. Continuous turn, teleport, jump, climb and grab-move are off; teleport mode refs cleared on both `ControllerInputActionManager`s (Left: smooth motion off; Right: smooth motion on) |
| Comfort | `TunnelingVignette` under Main Camera, only during smooth movement (aperture 0.75) |
| Grabbing | Grip button. Near-Far interactors in **direct (near) mode only**; interaction layers Default, Weapon, Magazine, PowerCell, Grabbable; physics scan Default/Weapon/Grabbable |
| Interaction layers | 1 Weapon, 2 Magazine, 3 PowerCell, 4 Grabbable |
| Physics layers | 8 Player, 9 Weapon, 10 Grabbable. Player ignores collisions with Weapon/Grabbable, so held items never push or block the body |
| Rifle | Prefab `Assets/BREACH/Prefabs/Weapons/BREACH_Rifle.prefab` (from `rifle_001`, scaled 0.52 → 0.91 m). Children: `Visuals`, `Colliders` (4 boxes), `Grips/PrimaryGrip_Attach`, `Grips/SecondaryGrip_Attach`, `Grips/SecondaryGrip_Zone`, `References/Muzzle`, `References/MagazineWell` (for Sprint 2). XRGrabInteractable: Multiple select, Instantaneous movement, General Grab Transformer with *First Hand Directed Towards Second Hand* |
| Two-hand rules | `Assets/BREACH/Scripts/Weapons/WeaponGrabRules.cs`. First hand grabs anywhere and snaps to the pistol grip; second hand is only accepted inside the handguard zone; max 2 hands; releasing the support hand keeps the primary grip; grabbing from a body slot releases the slot; releasing near a slot stores it reliably |
| Body slots | `XR Origin/PLAYER_SYSTEMS/BODY_ANCHOR/WEAPON_SLOTS/RightShoulderSlot (primary weapon)` and `LeftShoulderSlot (spare)`. XRSocketInteractors (Weapon layer only, hover ghost, 1 s recycle delay). `BODY_ANCHOR` uses `Assets/BREACH/Scripts/Player/BodyAnchorFollower.cs` (follows head position and yaw past a 35° deadzone; ignores pitch/roll; snap turns carry it instantly). Stored rifle hangs muzzle-down behind the right shoulder |
| Spawn | Rifle lies on `GAMEPLAY/WEAPONS/RiflePickupCrate` next to the spawn; `RIFLE_SPAWN_REFERENCE` marks it |
| Test object | `GAMEPLAY/TEST/TEST_GrabCrate (delete when done)` (Grabbable, velocity-tracked) |

Editor results: grab (grip offset 0 mm, aim 0°), support-zone filter (stock rejected, handguard accepted), two-hand aim (grip stays on primary hand; aim axis 0° from hand line), support release, store (also with an instant reach-and-release), draw, snap turn and walk with the rifle stored, walk while holding (2.00 m/s), grab/release/regrab on the test crate.

**Fixed along the way:** the OpenXR settings asset had been corrupted by the Unity crash during Step 0 (duplicate feature objects with missing scripts; Meta Quest Support was effectively off and Play mode threw "No OpenXR loader library found"). It was repaired in place (backup in `Docs/settings_backup_openxr_corrupt/`), and depth 16-bit and latency optimization were re-applied. Play mode now starts with no errors.

**Notes for the team**
- **Headset test needed:** grip/attach orientation, slot reachability, snap-turn feel and vignette strength.
- Without a headset: Project Settings → XR Plug-in Management → XR Interaction Toolkit → enable *Use XR Interaction Simulator in scenes* (the sample is imported). Turn it off again before testing over Quest Link.
- If the support hand releases and only it remains, the default XRI behaviour applies: the rifle re-snaps its pistol grip into that hand.
- Set Preferences → General → *Script Changes While Playing* = *Recompile After Finished Playing*. A recompile mid-Play left XRI components uninitialised during testing.

---

## 1. Environment layout summary

```
                                   CONTAINMENT CHAMBER (20x20, 8 m tall)  z 66–86
                                          | FinalContainmentDoor (24,66)  [LOCKED]
REWARD AREA z 66–70                 SECURITY CONTROL ROOM (12x8)  z 58–66
   | doorway (0,66)                  A (19.5,62)  ·  B (28.5,62)
COMBAT ROOM (20x16) z 50–66              | PowerLockedDoor (24,58)  [LOCKED]
   | doorway (0,50)                 LAB / POWER PUZZLE (16x16)  z 42–58
OPTIONAL CORRIDOR z 38–50                | doorway (20,42)
   |                                PROGRESSION CORRIDOR (east, then north)
BLOCKED ── CENTRAL JUNCTION (12x12, centre 0,32) ── MAIN ROUTE
(sealed)            |
               MAIN CORRIDOR z 10–26
                    |
               ENTRY / DEPLOYMENT (12x12)  z -2–10   spawn (0, 0.2, 1.5)
```

Critical path: Entry → Main corridor → Junction (east) → Progression corridor → Lab (power puzzle) → PowerLockedDoor → Security room (2 control points) → FinalContainmentDoor → Containment chamber.

Floor guide lines: cyan = main route, amber = optional, red = blocked/locked. The red segment `Strip_ToFinalDoor_Locked` can be recoloured cyan when the door unlocks.

### Hierarchy (root `BREACH_ENVIRONMENT`)
| Group | Purpose |
|---|---|
| `ENTRY`, `MAIN_CORRIDOR`, `CENTRAL_JUNCTION` | Structure (`Structure/` children = floors, walls, doorways) |
| `BLOCKED_ROUTE/BLOCKAGE` | Barricade + debris (collision-blocking) |
| `OPTIONAL_ROUTE/OPTIONAL_CORRIDOR`, `/COMBAT_ROOM/COVER`, `/REWARD_AREA/REWARD_PEDESTAL` | Optional route |
| `MAIN_PROGRESSION/PROGRESSION_CORRIDOR` | Corridor to lab |
| `MAIN_PROGRESSION/LAB_POWER_AREA/POWER_PUZZLE_AREA` | Puzzle 1 (capacitor, socket station, cell pickup, conduit) |
| `MAIN_PROGRESSION/SECURITY_CONTROL_AREA` | Puzzle 2 (`POWER_LOCKED_DOOR`, `CONTROL_POINT_A`, `CONTROL_POINT_B`, `SECURITY_PROPS`) |
| `MAIN_PROGRESSION/CONTAINMENT_DOOR_AREA` | Final door, lock pillars, `LOCK_INDICATORS`, `HAZARD_MARKINGS`, access terminal |
| `MAIN_PROGRESSION/CONTAINMENT_CHAMBER/CONTAINMENT_CORE` | `ShieldCore (data core focal point)` |
| `ENVIRONMENT_PROPS` | Decoration, `GUIDE_STRIPS`, `LOWPOLY_PACK_PROPS` |
| `LIGHTING` | All 40 active lights, grouped per area (Mixed mode, no shadows) |
| `NAVIGATION_REFERENCE` (+ `/PUZZLE_REFERENCES`) | Empty transforms for scripts, plus `PREVIEW_CAMERA` |

---

## 2. Reference markers (actual names)

`BREACH_ENVIRONMENT/NAVIGATION_REFERENCE/…`

| Marker | Position (x, y, z) | Yaw |
|---|---|---|
| `PLAYER_START_REFERENCE` | (0.00, 0.20, 1.50) | 0 |
| `ENTRY_REFERENCE` | (0.00, 0.20, 4.00) | 0 |
| `MAIN_JUNCTION_REFERENCE` | (0.00, 0.20, 32.00) | 0 |
| `BLOCKED_ROUTE_REFERENCE` | (-8.00, 0.20, 32.00) | 270 |
| `OPTIONAL_ROUTE_REFERENCE` | (0.00, 0.20, 44.00) | 0 |
| `COMBAT_ROOM_REFERENCE` | (0.00, 0.20, 58.00) | 0 |
| `REWARD_AREA_REFERENCE` | (0.00, 1.26, 68.60) — top of pedestal | 180 |
| `MAIN_PROGRESSION_REFERENCE` | (12.00, 0.20, 32.00) | 90 |
| `LAB_REFERENCE` | (21.00, 0.20, 50.00) | 0 |
| `CONTAINMENT_REFERENCE` | (24.00, 0.20, 71.50) | 0 |
| `DATA_CORE_REFERENCE` | (24.00, 2.20, 76.00) | 0 |
| `PREVIEW_CAMERA (replace with XR Origin)` | (0.00, 1.70, 1.50) — Camera, tag MainCamera | 0 |

`…/NAVIGATION_REFERENCE/PUZZLE_REFERENCES/…`

| Marker | Position | Yaw |
|---|---|---|
| `POWER_CELL_REFERENCE` | (20.30, 1.59, 52.20) | 0 |
| `POWER_SOCKET_REFERENCE` | (24.55, 1.19, 48.70) — top of socket pedestal | 270 |
| `POWER_PANEL_REFERENCE` | (23.30, 0.20, 49.50) — player stand spot | 90 |
| `POWER_LOCKED_DOOR_REFERENCE` | (24.00, 0.20, 58.00) | 0 |
| `SECURITY_CONTROL_REFERENCE` | (24.00, 0.20, 61.50) | 0 |
| `CONTROL_POINT_A_REFERENCE` | (19.50, 1.10, 62.00) | 270 |
| `CONTROL_POINT_B_REFERENCE` | (28.50, 1.10, 62.00) | 90 |
| `CONTAINMENT_DOOR_REFERENCE` | (24.00, 0.20, 66.00) | 0 |

---

## 3. Integration points for scripts

| Need | Use this | Status |
|---|---|---|
| Player spawn | `PLAYER_START_REFERENCE` (faces +Z toward corridor) | ✅ exists |
| Weapon slot placement | — | ❌ **No marker.** The slots are body-locked to the XR rig, so they belong on the rig prefab, not in the scene. |
| Optional-route enemy placement | `COMBAT_ROOM_REFERENCE` (room centre only) | ⚠️ **No spawn markers.** Add e.g. `ENEMY_SPAWN_A/B/C` near the room's north end (around z 63–64, x ±7) and a NavMesh. |
| Combat cover | `OPTIONAL_ROUTE/COMBAT_ROOM/COVER/*` (`Pillar`, `LP_CoverCrate`, `LP_FuelTankCover`, `LP_ExplosiveBarrel`…) | ✅ exists |
| Reward | `REWARD_AREA_REFERENCE` + `REWARD_PEDESTAL/RewardPedestal (loot box goes here)` | ✅ exists |
| Power cell (pickup) | `POWER_PUZZLE_AREA/POWER_CELL_PICKUP/PowerCell (carry to socket)` — the only non-static puzzle prop; has a BoxCollider, no Rigidbody | ✅ exists |
| Power socket | `POWER_SOCKET_REFERENCE` + `POWER_SOCKET_STATION/PowerSocket_Pedestal (insert cell on top)` (red = empty) | ✅ exists |
| Power status feedback | `POWER_SOCKET_STATION/PowerControlPanel`, `PowerStatusTerminal`; lamps `POWER_LOCKED_DOOR/PowerDoor_StatusLamp_LabSide` / `_SecSide` | ✅ exists |
| Power-restoration door | `SECURITY_CONTROL_AREA/POWER_LOCKED_DOOR/PowerLockedDoor (opens when power restored)` | ✅ exists (closed) |
| Security control point A | `CONTROL_POINT_A_REFERENCE` + `CONTROL_POINT_A/ControlPanel_A (switch 1)`, lamp `StatusLamp_A` | ✅ exists |
| Security control point B | `CONTROL_POINT_B_REFERENCE` + `CONTROL_POINT_B/ControlPanel_B (switch 2)`, lamp `StatusLamp_B` | ✅ exists |
| Final containment door | `CONTAINMENT_DOOR_AREA/FinalContainmentDoor (locked until both puzzles done)` | ✅ exists (closed) |
| Lock feedback | `LOCK_INDICATORS/LOCK_INDICATOR_POWER`, `LOCK_INDICATOR_SECURITY`, `LockPillar_L/R` | ✅ exists |
| Containment objective | `DATA_CORE_REFERENCE` inside `ShieldCore (data core focal point)` | ✅ exists — see risk R7 |
| Extraction area | — | ❌ **Does not exist.** Suggestion: extract back at the entry airlock (`SealedBlastDoor` at 0,0,-2 / `ENTRY_REFERENCE`) to reuse the space, or define a new zone. |

**Door control (no code written yet):** both lockable doors use the asset's Animator. `PowerLockedDoor` uses `frame_door_2` and `FinalContainmentDoor` uses `frame_door_1`; both Animators are enabled and default to the *closed* state. Each controller has one Bool parameter, **`character_nearby`**: true opens the door, false closes it. Unlocking is therefore just `animator.SetBool("character_nearby", true)`. Door panels have BoxColliders that move with the animation.
**Lamp colours:** materials `Assets/BREACH/Materials/M_Indicator_Locked_Red` and `M_Indicator_Unlocked_Green` are ready to swap onto lamps, socket and pillars.

The two other blast doors (`ENTRY/Structure/SealedBlastDoor`, `BLOCKED_ROUTE/Structure/SealedBlastDoor`) are permanently sealed (Animator off). Don't wire them.

---

## 4. XR readiness audit

| Item | Current state | Verdict |
|---|---|---|
| Unity | 2022.3.62f1 LTS | ✅ |
| Render pipeline | URP 14.0.12. Editor uses `URP-HighFidelity`; **Android default quality = Balanced** | ⚠️ see C5 |
| XR Plug-in Management | **Not installed** | ❌ |
| OpenXR (+ Meta Quest feature) | **Not installed** | ❌ |
| XR Interaction Toolkit | **Not installed** | ❌ |
| Input System | **Not installed**; Active Input Handling = Input Manager (old) | ❌ XRI requires the new Input System |
| Input Actions | None in project | ❌ (come with XRI Starter Assets) |
| XR Origin in scene | None, only `PREVIEW_CAMERA` (no AudioListener) | ❌ expected |
| EventSystem (XR UI) | None | ⚠️ needed for any world-space UI |
| AI Navigation / NavMesh | Package not installed, no NavMesh baked | ❌ needed for enemy AI |
| Active build target | **StandaloneWindows64** (Android module *is* installed) | ❌ switch to Android |
| Build scenes | Only `Assets/Scenes/SampleScene.unity`; `BREACH_Environment` not listed | ❌ |
| Physics timestep | 0.02 s (50 Hz) | ⚠️ held objects will jitter at 72–120 Hz |
| Layers | Only defaults | ⚠️ add gameplay layers |
| Weapons pack | URP Lit, MeshColliders; magazine is a child of the rifle (good for reload) | ⚠️ scale, see R4 |
| Monster pack | URP cel shader (`PVFX/PVFX_URP_Low_CelShader1.0`), 4.3k tris, 1.89 m tall; **no Animator on prefab**; in-place clips (Idle, Walk, Run, Attack01-03, GetHit, Stunned, Die) | ✅ usable; needs an Animator Controller |

### Configuration issues and fixes (original audit — C1–C7 applied in Step 0; C8 package installed, NavMesh bake pending)

| # | Issue | Fix |
|---|---|---|
| C1 | No XR stack | Package Manager: **XR Plug-in Management**, **OpenXR**, **XR Interaction Toolkit** (2.5.x/2.6.x for 2022.3) + import *Starter Assets*. Enable OpenXR for Android; add **Meta Quest Support** feature and the **Oculus Touch Controller Profile**. |
| C2 | Old Input Manager only | Player > Active Input Handling = **Both** (or Input System Package). Requires an editor restart. |
| C3 | Android: minSdk 22, **ARMv7 only**, Mono | Min API **29+** (32 recommended), Target = Automatic, **ARM64 only**, Scripting Backend **IL2CPP**. Quest rejects ARMv7-only builds. |
| C4 | Android graphics / texture | Graphics APIs: Vulkan first (OK as is; consider removing GLES3). Texture compression **ASTC** (currently Generic). Set real Company/Product and package name (currently `com.UnityTechnologies.com.unity.template.urpblank`). |
| C5 | **Lighting will break on Quest.** Android uses Balanced (2 per-object additional lights); Performant has additional lights **disabled**. The level relies on ~40 point lights. | Create `URP-Quest.asset` (copy of Performant): HDR off, MSAA 4x, additional lights **Per Pixel, limit 4**, no shadows, no depth/opaque texture. Assign it to the Android quality level. Longer term: **bake lighting** (lights are already Mixed, geometry is ContributeGI static). |
| C6 | Physics 50 Hz | Fixed Timestep **0.0139** (72 Hz) or 0.0111 (90 Hz). |
| C7 | Scene not in build | Add `BREACH_Environment` to Build Settings (index 0). |
| C8 | No NavMesh | Install **AI Navigation** (`com.unity.ai.navigation`). Add a NavMeshSurface on `BREACH_ENVIRONMENT`, exclude `GUIDE_STRIPS`, bake. |

---

## 5. Development priorities and implementation order

**Recommended adaptation:** finish the **critical path (puzzles and doors) before combat**. The puzzles reuse the same grab and socket interactions as the weapons. They make the whole level playable end-to-end early, and enemy AI is the riskiest item (NavMesh, animation, tuning). If time runs out, you still have a complete loop.

| # | Task | Notes / dependencies |
|---|---|---|
| 0 | **Project setup** (C1–C8) | Blocks everything. Do it first, then a test build to Quest (empty scene + XR Origin) to prove the pipeline. |
| 1 | XR Origin + locomotion | Drag `Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab` to `PLAYER_START_REFERENCE` (XRI 3.x: locomotion lives under the rig's `Locomotion` child); continuous move + teleport. Delete `PREVIEW_CAMERA`. Floor is y=0.2, so either set the rig at y=0.2 or rely on floor-level tracking. |
| 2 | Comfort | Snap turn 45°, optional vignette, seated/standing height. Corridors are 4 m wide and doorways about 2.6 m clear. |
| 3 | Power cell puzzle | `PowerCell (carry to socket)`: add Rigidbody + XRGrabInteractable. `PowerSocket_Pedestal`: XRSocketInteractor at `POWER_SOCKET_REFERENCE`. On insert: lamps green, then `PowerLockedDoor` `character_nearby=true`. |
| 4 | Security control puzzle | `ControlPanel_A/B`: XRSimpleInteractable (poke or press) at `CONTROL_POINT_A/B_REFERENCE`. Each sets its `StatusLamp_*` green. |
| 5 | Containment access | Door controller: when power AND A AND B are done, set `LOCK_INDICATOR_*` and `LockPillar_*` green, open `FinalContainmentDoor`, recolour `Strip_ToFinalDoor_Locked`. |
| 6 | Body-locked weapon inventory | Holster sockets parented to the rig, following the camera's yaw only (hip and chest). |
| 7 | Rifle interaction + firing | `rifle_001` (fix scale R4): XRGrabInteractable with an attach transform, second-hand grip, raycast hit, muzzle flash. |
| 8 | Magazine reload | `rifle_magazine_001` is already a child of the rifle; turn it into a detachable grab plus an XRSocketInteractor in the magazine well. |
| 9 | Player health + damage | Health on the rig; hit vignette. |
| 10 | Enemy AI | Requires C8. Monster01 needs an Animator Controller (in-place clips + NavMeshAgent). Spawn in the combat room (new markers, see §3). Optional: one enemy in containment. |
| 11 | Final objective + extraction | Data core at `DATA_CORE_REFERENCE`. Extraction zone not built yet (see §3). |
| 12 | Gesture-based ultimate | Last, since it depends on input and the combat systems. |
| 13 | Polish | Bake lighting, audio, door SFX, flicker, hand poses. |

---

## 6. Risks and recommendations

- **R1 — XR setup time.** Packages, Input System restart and Android switch can take 30–60 min with asset reimport (ASTC). Start it first, ideally on one machine, and commit before others pull.
- **R2 — No version control visible.** Only the Plastic `collab-proxy` package is present. Agree on scene ownership: one person edits `BREACH_Environment` while others build prefabs, or split work into prefabs or additive scenes to avoid merge conflicts.
- **R3 — Lighting on device (C5).** Without a Quest URP asset or baking, the level renders much darker on headset than in the editor.
- **R4 — Weapon scale.** `rifle_001` is about **1.76 m long** and `pistol_001` about 0.58 m, roughly 2× real size. Scale to about 0.55, or wrap each in a parent at that scale, before building grab poses. Their MeshColliders are non-convex, so replace them with Box/Capsule colliders for Rigidbody use.
- **R5 — Locked doors block testing.** `PowerLockedDoor` and `FinalContainmentDoor` are closed. For playtests before the puzzles work, add a debug toggle that sets `character_nearby=true`.
- **R6 — Static flags.** Almost everything is static. Anything that should move (power cell is already done, future pickups, explosive barrels) must have static turned off before adding a Rigidbody.
- **R7 — Data core reachability.** `DATA_CORE_REFERENCE` (24, 2.2, 76) sits at the centre of the Shield Core, which is enclosed by glass panels. The only opening is the smashed south-east panel. Verify hand reach in VR, or move the objective to a pedestal in front of the core.
- **R8 — Performance budget.** Current scene: about 157k triangles, 40 real-time lights, no real-time shadows, no lightmaps. Enemies (4.3k tris each, skinned) and weapons are fine; keep enemy count small (≤ 4–5 active).
- **R9 — Guide strips have no colliders**, by design. Exclude `GUIDE_STRIPS` from NavMesh baking anyway.

The original audit made no changes. **Step 0 (2026-11-30)** changed packages and project settings as listed at the top. The environment layout, scene contents and scripts are untouched.
