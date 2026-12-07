# Wee Woo Run

A low-fidelity Unity driving playtest built around switching between Day and Night.

**[Play in your browser](https://data-driven-motors-g80.github.io/TheOutlaws/)** (WebGL build of the beta milestone; the latest levels are in the source).

## Run locally

1. Install Unity **6000.3.23f1** through Unity Hub and add this repository as a project.
2. Open `Assets/Scenes/WorldShift_Menu.unity`, or choose **The Outlaws > Levels > Play From Home Screen**.
3. Enter Play mode and pick a level.

## How it plays

- The home screen lists the levels: **0 Training, 1 City, 2 Mountain, 3 Ocean, 4 Snow, 5 Desert**. Every level is open from the start.
- Still obstacles belong to Day or Night. The other world's obstacles show as dashed outlines (Day yellow, Night black): you can drive through dashes, but switching while inside one is a crash. Oncoming traffic belongs to one world too.
- Anything that slides sideways or rolls toward you exists in both worlds, stays orange, moves in Day and freezes in Night.
- Mountain starts with a short, skippable close-up of its first rocket crate: collect it in Day to automatically attack the police drones. Checkpoint retries skip the introduction.
- Ocean adds an optional police helicopter: collect Day ammunition to auto-fire; Night freezes attack preparation. Hits weaken the helicopter and 6 bring it down. Missing ammo never fails the level.
- Training teaches each rule with green highway signs before the real levels.
- One hit and the police catch you (BUSTED); you restart at the last checkpoint.
- Beating a level plays a short getaway scene, then unlocks the next destination.
- Every section ends with a big ramp: launch in one world, switch in the air, land in the other. After a successful landing, the recovery deck exists in both worlds and Space responds immediately. Successful landings provide saved checkpoints.

**Team testing:** press **Shift+U** on the home screen (or use **The Outlaws > Levels > Unlock All Levels (testing)** in the Editor) to open every level. An open-lock icon in the corner shows it is on. **Reset Level Progress** clears saved progress.

## Controls

| Action | Input |
| --- | --- |
| Steer | A/D or left/right arrow keys |
| Switch Day/Night | Space |
| Pause/resume | Esc or the on-screen pause button |
| Continue (Training signs, results) | Enter |

On touch devices, use the left/right buttons to steer and the sun/moon button to switch worlds. Tap anywhere to continue past a Training signboard. The original landscape view fits inside the screen's safe area, with margins where needed to keep the game and UI fully visible. You can preview this in Unity's Device Simulator.

## Adding or tuning a level

All layouts live in `Assets/Scripts/WorldShift/WorldShiftLevelCourse.cs`. Each level is a chain like
`.Day(50f, Middle).Night(100f, All).Slider(150f, 1f).Ramp(250f, D)`: offsets are metres from the section start, and `Ramp` ends the section. Every level shares the `City_WorldShift` scene, so you do not need a new scene. `WorldShiftLevelTests` checks that ramps stay clear and that walls leave room to switch.

The older endless escape (cash, garage, fuel, shooting, forks) is still in the code but is no longer reachable from the menu; its rules are [archived](Docs/Archive/LEGACY_ENDLESS_ESCAPE.md).

## Team contributions

Each teammate can add their own entry here.

**Khalid Ali**: gameplay systems, analytics, Training tutorial and the Mountain level

- **Early chase prototype (October):** built the combined chase game, including pursuing police cars, ammo and mystery-box pickups, a backpack HUD, fuel and difficulty tuning for the endless run.
- **Analytics:** wrote the Google Apps Script receiver and the Sheets reports that turn playtest runs into metric tabs, plus the chart scripts and the Beta level dashboard with ramp outcome tracking. See [Docs/ANALYTICS.md](Docs/ANALYTICS.md) and `Docs/analytics/`.
- **Training and playtest fixes (November):** the hands-on tutorial, including the freeze demonstration, clearer tutorial signs, obstacle colors and checkpoint visuals, and changes driven by playtest feedback.
- **Mountain level (Level 2):** polish and content including goats, eagles over the jumps, guardrail gaps, scenery and music, then the police-drone squadron with its two endings, alpine drone art and extra cruiser details.
- **Tests:** added and maintained EditMode tests under `Assets/Tests/Editor/`.

## Development documentation

- [Documentation index](Docs/README.md)
- [Level 5 Desert](Docs/LEVEL2_DESERT.md) and [Level 3 Ocean](Docs/LEVEL3_OCEAN.md)
- [Architecture and code map](Docs/ARCHITECTURE.md)
- [Road geometry and tuning](Docs/CURVED_ROADS.md)
- [Current game scenes](Docs/SCENES.md)
- [Working conventions](AGENTS.md)

For missing scenes, use **The Outlaws > Levels > Create Missing Game Scenes**. It preserves existing scenes and registers only the menu and shared gameplay scene.

Obsolete campaign, environment and validation scenes have been removed. Their scene-dependent tests and editor tools are preserved outside Unity in [the retired-scene archive](Docs/Archive/RetiredScenes/README.md). Shared driving code, prefabs, materials and mechanic implementations remain available.

The project builds on Team 19's Money Heist and Team 21's Redline Run; [integration history](Docs/INTEGRATION.md) and [contribution records](Docs/TeamContribution.md) preserve that provenance. See also [legacy references](Docs/Legacy/README.md) and [historical notes](Docs/Archive/README.md).
