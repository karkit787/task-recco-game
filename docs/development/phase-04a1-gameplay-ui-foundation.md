# Phase 4A.1 — Gameplay UI Foundation

Phase 4A.2 replaces the nearby tracker with an accepted-objectives list and adds objective inspection. The original HUD behaviour and verification are recorded below. [Current HUD](phase-04a2-objective-acceptance-and-tracking.md)

## Status

**Completed.** The HUD is configured in `SampleScene`. The project owner approved the combined Phase 4A milestone on 22 December 2026.

## Goal

> Read Coins and Score, discover nearby objectives, and follow collection progress in the Game view.

## Implemented Features

* A balance panel displays separate Coins and Score totals. The objective tracker shows one local objective with its name, instruction, reward, and status. Collections add a count and progress bar.
* The contextual prompt shows **E — Interact** or **E — Collect herb** for the next eligible target.
* Brief notifications show partial pickups and final objective rewards. The latest successful interaction replaces the previous notification. Notifications expire after three seconds by default, using unscaled time.

## Scene and Layout

The `Gameplay HUD` root in `SampleScene` uses a uGUI **Screen Space – Overlay** Canvas. Its Canvas Scaler uses **Scale With Screen Size**, a **1920 × 1080** reference, and a **0.5** width/height match.

| Element | Anchor | Contents |
| --- | --- | --- |
| Balances | Top left, 28 px inset | Coins and Score on separate lines |
| Objective Tracker | Top right, 28 px inset | Name, current instruction or Completed status, applicable collection progress, and reward |
| Interaction Prompt | Bottom centre, 30 px up | E binding and the eligible target action |
| Notification | Bottom centre, 112 px up | Latest pickup or completion and rewards |

Panels use content-sized vertical layouts, neutral backgrounds, and TextMeshPro labels. Text rendering uses the Liberation Sans SDF font and the supporting settings, fallback, shader, and license from Unity's installed TMP Essential Resources. The HUD needs no extra packages, art, EventSystem, or pointer input. Colours and layout can be edited in the scene, and the notification duration is serialized on `GameplayHud`.

## Responsibilities and Data Sources

| Component | Data source and responsibility |
| --- | --- |
| `ProgressionHud` | Reads the authoritative `PlayerProgression.Coins` and `Score` on enable and subscribes to `Changed` while enabled. |
| `GameplayHud` | Uses the current local perception view and objective getters for tracking. Queries the existing interaction selector in `LateUpdate`, after perception refreshes and before rendering. Subscribes to `PlayerInteraction.InteractionSucceeded` while enabled. |
| `PlayerInteraction` | Uses the same eligible-target selector for E and the HUD. The selector still uses the 0.8-unit radius, nearest centre, and ordinal ID tie-breaking. An accepted interaction reports its associated objective after gameplay state updates. |
| `WorldObjective` and `CollectibleResource` | Return success to the interaction component through the internal target interface. The objective retains the existing completion event, rewards, and Console logging. |

`ObjectiveDefinition.Instruction` is optional display text. Gather Medicinal Herbs uses **Collect medicinal herbs**. Other definitions fall back to an instruction based on objective type. The HUD reads collection progress and completion state directly from each objective.

### Tracker Selection and Perception

1. Prefer the current interaction target's objective when that objective itself is perceived.
2. Otherwise prefer the nearest perceived available objective with partial collection progress.
3. Otherwise show the nearest perceived available objective, then the nearest perceived completed objective as a fallback.

Squared distance is measured from the player's position. Equal-distance candidates in the same priority use ordinal instance IDs. The tracker hides when it has no perceived objective. A visible herb can show a pickup prompt while its parent marker is beyond perception. In that case the tracker shows only a separately perceived objective, and completion feedback omits the unperceived parent's name. Moving out and back restores the authoritative progress without retaining discovery history. The HUD does not expose resource coordinates or share knowledge with the future recommendation system.

### Notifications

The HUD shows a result for each successful player interaction. A partial pickup displays its count. A final pickup produces one completion notification with both rewards. Unsuccessful presses emit no notification, including repeated presses near an already used target. The notification records the player's recent action, and the tracker updates independently as perception changes.

## Editor Automation

In Edit Mode run **Tools → UI → Set Up SampleScene Gameplay HUD**. It opens `SampleScene`, creates the Canvas with its four panels, binds the existing player components and TMP font, and saves the scene. An existing HUD is preserved on rerun, including scene-level layout edits. To rebuild the defaults, remove the HUD root in Edit Mode, save the scene, then rerun the command. The bundled TMP font assets are already in the project.

## Verification

### Automated Checks

Run **Window → General → Test Runner → PlayMode**. The UI tests use the existing simulated keyboard input and assert label values, visibility, bar fill, reward updates, notification expiry, and mixed-target interaction. The gameplay regressions remain in the same suite.

| Check | Result in Unity 6000.3.22f1 batch mode |
| --- | --- |
| Compilation | Passed for the runtime, Editor, and Play Mode test assemblies. |
| Play Mode | 10 passed, 0 failed, 0 skipped. Three HUD tests and seven gameplay regressions passed. |
| HUD setup | Created the four-panel Canvas at the expected overlay mode and reference resolution. A rerun preserved the SHA-256 hashes of the scene, the herb definition, and the TMP resources. |
| Previous setup commands | Phase 2, Phase 3, and Phase 4A setup ran successfully and preserved the same hashes. |

The batch run checked UI state and gameplay behaviour. The checks below cover appearance in the Game view.

### Manual Acceptance

The checklist below records the original Phase 4A.1 behaviour. The project owner approved the updated HUD in Phase 4A.2.

1. Open `SampleScene`, enter Play Mode, and focus the Game view. Check at both **1920 × 1080** and **1280 × 720**. The balance panel should show zero totals, the nearby marker should be tracked, and the prompt and notification should stay hidden at spawn.
2. Approach the Training Marker at `(2.12, −1.27)`. Check that **E — Interact** appears within range. Press E and confirm **10 Coins**, **20 Score**, a completion notification, and the prompt disappearing. Press E again. The totals should stay the same, and the notification should expire without being refreshed.
3. For a collection-only check, restart Play Mode. Walk south to about Y = −4, then east past East Meadow toward the herb patch around `(17.5, −5.5)`. Confirm **Gather Medicinal Herbs**, **Collect medicinal herbs**, **0/3**, and **15 Coins, 30 Score** when the objective is tracked.
4. Move within range of one herb, check **E — Collect herb**, and press E. Check **1/3**, a one-third bar, a pickup notification, and zero balances. Walk back toward spawn until the herb objective leaves the tracker, then return. The tracker should recover **1/3** and the collected herb should stay gone.
5. Collect the remaining two herbs. Confirm **2/3**, then **3/3** and **Completed**. The balances should read **15 Coins** and **30 Score** and one final notification should appear. Repeated presses should leave both totals unchanged.

## Known Limitations

The tracker displays one objective, and a newer notification replaces any currently shown. Prompts assume the current keyboard binding. The desktop layout uses stock typography and flat panels. The scene elements can be restyled independently of gameplay. Progress and balances reset on scene reload.
