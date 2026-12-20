# BREACH: Containment

**A single-player VR action game for Meta Quest 3.** The player enters a sealed research facility after a containment failure. They must restore power, solve hand-driven puzzles, survive hazards and creatures, defeat the boss *Subject Zero*, and escape with its energy core.

Built in Unity 2022.3 (URP) with OpenXR and the XR Interaction Toolkit 3.5. This was a team capstone project for the AR/VR Development course.

[**⬇ Download the APK (Release v1.0)**](https://github.com/Devanshsrv/Breach/releases/tag/v1.0)

![Breach Blaster charged between both hands, with the boss ahead](Captures/Report/out/play_blaster.jpg)

## Team

| Name |
|---|
| Devansh Srivastava |
| Anuvrat Deswal |
| Jalaj Singhal |
| Tanishka Agrawal |

## Highlights

- **19 rooms and 8 corridors.** The level has a main mission path plus four optional areas, so no puzzle can block progress.
- **Physical weapons.** The two-handed assault rifle has manual magazine reloads and recoil that is much stronger one-handed (27.5° climb vs 5.5° over five shots). The pump-action shotgun loads shell by shell and shows a guide marker for the loading port. Both guns have bullet tracers and shoulder holsters.
- **Gesture-controlled Breach Blaster.** Bring both empty hands together at the chest to charge an energy orb, then thrust forward to fire. It is charged by 5 kills.
- **Enemy AI** with NavMesh pathfinding, an Idle → Chase → Attack → Dead state machine, and telegraphed wind-ups. There are four enemy types: Monster, Crawler, armoured Brute (with a weak point) and Ambusher.
- **Multi-phase boss fight.** Subject Zero has slam and energy-orb attacks, stagger and exposed windows, and reinforcement waves. It can only be finished with the Blaster.
- **Hand-driven puzzles:** power cell socket, twin security levers, fuse and breaker, valve-wheel vent purge, pull-cord generator, and a three-switch armory code.
- **Hazards:** electrified flooded floor, timed steam vents and toxic gas. Each one is disabled by a puzzle.
- **Spatial UI.** A head-locked room task panel, wrist health and Blaster display, and gaze-following messages that pull in front of walls so they never clip.
- **Procedural audio.** All 40 sound effects are generated in code as 3D sound, so the game uses no audio files.
- **Comfort:** smooth locomotion with a tunnelling vignette, 45° snap turn, and a double-flick dash.

## Screenshots

| | |
|---|---|
| ![Combat](Captures/Report/out/play_combat.jpg) | ![Room task HUD and wrist display](Captures/Report/out/play_hud.jpg) |
| Fighting a Monster and a Crawler with the rifle | Room task panel and wrist health / objective / Blaster status |
| ![Subject Zero](Captures/Report/out/boss.jpg) | ![Brute](Captures/Report/out/brute.jpg) |
| Subject Zero in the containment arena | A Brute in the generator hall |
| ![Shotgun](Captures/Report/out/shotgun.jpg) | ![Electrical room](Captures/Report/out/electrical.jpg) |
| Pump-action shotgun in the security office | Electrical room with its live flooded floor |

![Top-down level map](Captures/Report/out/map.jpg)

*The whole facility from above (ceilings hidden). The player starts at the bottom and the boss arena is at the top right.*

## Controls (Meta Quest Touch controllers)

| Input | Action |
|---|---|
| Right thumbstick | Move (2 m/s, head-relative) |
| Right thumbstick, double flick | Dash 2.6 m |
| Left thumbstick | Snap turn 45° |
| Grip | Grab weapons, magazines, shells, levers, valves and items |
| Trigger | Fire the held weapon |
| Both empty hands together, then push forward | Fire the Breach Blaster (once charged) |
| X (left) | Toggle infinite health (test mode) |
| Y (left), hold 1.5 s | Restart (single press on the death / mission complete screen) |

## Mission flow

1. **Restore power.** Carry the power cell to its socket in the research lab.
2. **Containment access.** Pull both security levers.
3. **Containment breach.** Survive the waves, charge the Blaster with 5 kills, and blast Subject Zero when it is exposed.
4. **Retrieve the core.** A second Blaster shot shatters the capsule so you can grab the core.
5. **Extract.** Return to the facility entrance.

## Install on Quest

1. Turn on **Developer Mode** for your headset in the Meta Horizon app.
2. Download `BREACH.apk` from the [release](https://github.com/Devanshsrv/Breach/releases/tag/v1.0).
3. Connect the headset over USB and run:
   ```
   adb install -r BREACH.apk
   ```
   (or use SideQuest / Meta Quest Developer Hub).
4. Launch **Breach** from *Unknown Sources* in the headset library.

## Open the project

- **Unity 2022.3.62f1** (Android Build Support module for Quest builds)
- Main scene: `Assets/Scenes/BREACH_Environment.unity`
- Gameplay code: `Assets/BREACH/Scripts/` (Combat, Enemy, Hazards, Interaction, Mission, Player, Weapons, World)
- Editor build scripts: `Assets/BREACH/Editor/` (phase builders that generate the gameplay content in the scene)
- Development notes: [`Docs/BREACH_TOMORROW_ROADMAP.md`](Docs/BREACH_TOMORROW_ROADMAP.md)

## Tech

Unity 2022.3 LTS · Universal Render Pipeline · OpenXR · XR Interaction Toolkit 3.5 · Input System · AI Navigation (NavMesh) · C#

The 3D models (environment, props, weapons, creatures) come from free Unity Asset Store packs. All gameplay code, level layout, puzzles, effects, sounds and UI were made for this project.
