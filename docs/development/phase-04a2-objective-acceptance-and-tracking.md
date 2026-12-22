# Phase 4A.2 — Objective Acceptance and Active Objective Tracking

## Status

**Completed.** The inspection panel, active tracker and herb visibility correction are configured in `SampleScene`. The project owner confirmed the milestone was complete and approved pushing it to `main` on 22 December 2026.

## Goal

> Explore → discover → approach → inspect → accept or decline → perform the objective → complete → earn Coins and Score.

Players can pursue several accepted objectives at once. Each active objective stays tracked as the player explores the town.

## Player Acceptance Model

| Concept | Owner | Behaviour |
| --- | --- | --- |
| Perception | `PlayerPerception` | The existing configurable 10-unit circle controls objective discovery and marker visibility. The interaction selector also checks this circle at each target's own position. |
| Acceptance | `PlayerActiveObjectives` | An ordered, read-only list of accepted world objectives, indexed by stable instance ID. Membership belongs to one player and lasts for the current scene load. |
| Availability and completion | `WorldObjective` and `ObjectiveInstance` | The existing world state governs availability, collection count, completion, and the one-time `Completed` event. |
| Rewards | `PlayerProgression` | The existing completion flow grants Coins and Score. The balance HUD continues to subscribe to progression changes. |

Acceptance is non-exclusive and leaves world availability intact. Inspecting, declining, and accepting leave progress and rewards unchanged. Duplicate acceptance and acceptance of unavailable objectives are rejected. Completion and disabling an objective remove it from the active list immediately. Other entries keep their order. Perception changes leave accepted membership and progress intact.

## Inspection and Interaction

`PlayerInteraction` selects one target using the existing 0.8-unit centre distance, perception check, nearest-target selection, and stable-ID tie-break. The same selector supplies the prompt and handles E.

| Target | Prompt and action |
| --- | --- |
| Available, unaccepted marker | **E — Inspect objective** opens a modal with its name, type, instruction, difficulty, reward, applicable requirements, and current distance. |
| Accepted interaction marker | **E — Complete objective** completes it and awards **10 Coins and 20 Score**. |
| Eligible herb for an accepted collection | **E — Collect herb** consumes that herb and advances its parent. |

Click **Accept** to revalidate the currently inspected marker and add it to the active list. **Decline** and **Escape** close the modal. It also closes if the marker becomes unavailable or leaves interaction or perception range. While the modal is open, and during the frame it closes, gameplay interaction ignores E. Completion requires a separate press.

The gathering objective must be accepted at its marker before herbs become eligible for pickup. The marker has no further action after acceptance. The first two herbs grant no reward. The third completes the parent, awards **15 Coins and 30 Score**, removes its tracker entry, and leaves the perceived marker gray. Acceptance, pickups, and completion use the existing temporary notification area.

### Herb Visibility and Eligibility

Uncollected herbs are physical sprites. They render whenever the camera can see them, including beyond the perception circle. A visible herb adds nothing to the player's perceived or accepted objective lists. The parent marker still appears only within objective perception range.

The same target selector supplies the pickup prompt and handles E. A herb must be uncollected, have an available and accepted parent, and fall within both its own perception check and the 0.8-unit interaction radius. The resource rechecks perception when picked up. Collection turns off the herb renderer and trigger for the current scene load. Accepted tracking, progress, and rewards are independent of herb rendering.

After the visibility correction, Unity 6000.3.22f1 compiled successfully and all 13 Play Mode tests passed. The updated collection test checks renderer state, local knowledge, and pickup eligibility separately. Rerunning collection setup preserved the updated herb prefab and `SampleScene`.

## Active Tracker and Navigation

`ActiveObjectivesTracker` listens for list changes and uses one reusable scene entry template. It adds and removes only the affected rows. `ActiveObjectiveEntry` displays the objective name, instruction, collection count and bar where relevant, and distance and direction. The upper-right panel hides when empty and has a scrollable viewport capped at 470 reference pixels. Rows wrap longer names and keep their acceptance order. Scroll over the list to reach additional entries.

Each row derives distance from `Vector2.Distance(playerPosition, TrackingDestination)` and shows one decimal place. The arrow points in the world XY direction to that destination. At distances that round to zero the row shows **At destination**. Both existing objective types use their parent marker as the destination. The tracker uses accepted objective destinations even when their world sprites are hidden. Individual herb locations stay outside the tracker.

## Future Recommendation Compatibility

`System Queue = Current Queue + Sacrificed Queue − Utilised Queue`

The world, local perception, and the active list remain separate from system knowledge. Accepting through exploration adds a player task without sharing it or removing it from global recommendation eligibility. Declining and leaving perception create no utilisation. Completion still exposes the stable objective ID through `WorldObjective.Completed`. A future recommendation interface can validate its own acceptance source and call `PlayerActiveObjectives.TryAccept` without routing through the exploration modal.

## Scene Setup

In Edit Mode run **Tools → UI → Set Up SampleScene Gameplay HUD**. The command upgrades the previous nearby tracker, adds the active objectives component to the scene player, creates the reusable entry template and modal, binds the buttons, and configures one EventSystem with the Input System UI module. The existing balance and notification panels, overlay Canvas and scaler, and TMP resources are reused. The four other interaction markers have distinct display names while sharing the existing definition. The setup saves `SampleScene`, and later runs preserve the configured HUD. No prefab, terrain, or art changes are required.

## Verification

### Automated Checks

Run **Window → General → Test Runner → PlayMode**. The suite covers both interaction flows, multiple active objectives, ordering and removal, local visibility, resource gating, rewards, completion events, the UI, and prior movement, collision, camera, and animation behaviour.

| Check | Result in Unity 6000.3.22f1 batch mode |
| --- | --- |
| Compilation | Passed for gameplay, Editor, and Play Mode test assemblies. |
| Play Mode | 13 passed, 0 failed, 0 skipped. The ten earlier tests were retained with acceptance-aware scenarios, and three focused tests cover inspection, multiple objectives, and the bounded scrolling list. |
| HUD setup | Migrated the Phase 4A.1 scene and configured one tracker, inspection panel, player acceptance component, and Input System EventSystem. A rerun preserved the scene and gameplay asset SHA-256 hashes. |
| Earlier setup commands | Training Marker, Local Perception, and Collection Objective setup preserved those same hashes. |

Batch mode verified both the objective state and the uGUI controls and layout. The project owner subsequently approved the completed milestone.

### Manual Acceptance

**Project-owner acceptance recorded on 22 December 2026.** The checklist below is retained for future gameplay verification at **1920 × 1080** and **1280 × 720**.

1. Open `SampleScene` and enter Play Mode. Check zero Coins, zero Score, and an empty tracker.
2. Approach Training Marker at `(2.12, −1.27)`. Press E and read the inspection details. Decline, inspect again, and try Escape. Check that the marker remains available and the tracker stays empty.
3. Inspect again and accept Training. Check that the row appears, the prompt changes to **E — Complete objective**, and balances stay zero. Walk away without completing it. Check that its distance and arrow update.
4. Accept Square Marker at `(3.5, −1.27)`. Confirm both entries appear in acceptance order. Walk south to about Y = −4 and east past East Meadow to the herb patch.
5. Near Herb01 at `(16.5, −4.5)`, press E before accepting the parent. The herb should stay visible and uncollected. Inspect and accept the collection marker at `(17.5, −5.5)`. Check three rows and collection progress at **0/3**.
6. Collect one herb. Verify **1/3** and zero rewards. Walk west toward X = 5 while keeping the patch in the Game view. The marker should disappear when it leaves perception, the two remaining herbs should stay visible whenever on screen, and the tracker should keep **1/3**. Return and verify the marker reappears and the first herb stays gone.
7. Collect the other two herbs. Verify **15 Coins**, **30 Score**, one completion notification, a gray collection marker, and removal of only the collection row.
8. Return to Training and Square and complete both. Verify **35 Coins**, **70 Score**, and an empty tracker. Check layout, button input, prompt clarity, and the Console at both resolutions.

## Known Limitations

Acceptance, rewards and progress are scene-session state. Tracking shows straight-line distance and a world direction to the marker. The HUD is designed for the current single-player keyboard and pointer setup. The notification area displays the most recent event. Abandonment and objective history are deferred.
