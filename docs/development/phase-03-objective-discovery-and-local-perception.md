# Phase 3 — Objective Discovery and Local Perception

## Status

**Completed.** The project owner confirmed that all manual gameplay acceptance criteria passed. Unity 6000.3.22f1 compiled successfully, all five Play Mode tests passed, and the scene setup passed its idempotency check.

## Goal

> Explore the town, perceive nearby objectives, approach one, and press **E** to complete it and earn Coins and Score.

Phase 3 establishes an individual player's current objective knowledge as the future source for voluntary information sharing.

## Implemented Features

* Five placed markers share `InspectTrainingMarker.asset`. Each instance has a stable ID, its own completion state, and a one-time reward of **10 Coins** and **20 Score**.
* As the player moves, markers appear and disappear at the perception boundary. Returning to a completed marker reveals it in gray.
* Pressing **E** completes the nearest eligible marker in interaction range. Exact distance ties use ordinal comparison of instance IDs. Multiple colliders attached to one objective still yield just one completion.

## Component Responsibilities

| Component | Responsibility |
| --- | --- |
| `ObjectiveDefinition` | Supplies shared objective type, difficulty, capability requirements, and rewards through getters. |
| `ObjectiveInstance` | Owns each marker's runtime state and rejects repeated completion. |
| `WorldObjective` | Exposes the instance ID, position, definition, and state. Registers active objectives for gameplay, grants rewards on completion, and raises its existing `Completed` event. |
| `PlayerPerception` | Updates its player's read-only view of perceived objectives and offers a filtered available-objective query. The SampleScene player also drives marker presentation. |
| `PlayerInteraction` | Uses **E** to find Objective-layer triggers and select one eligible objective. |
| `PlayerProgression` | Receives Coins and Score through the Phase 2 reward flow. |

## Architecture and Data Flow

Enabled world objectives register on enable and unregister on disable. Each `PlayerPerception` component scans this internal gameplay collection at startup and during `LateUpdate` using squared XY distance. It reuses its list and exposes a read-only view through `PerceivedObjectives`. `PerceivedAvailableObjectives` filters that view against current position and availability when enumerated. Consumers can derive distance from `WorldPosition` and their player's position. `Definition` exposes the static fields needed to construct a future record, and `State` and `IsAvailable` expose the runtime fields.

The SampleScene markers start with their renderers disabled, then the local view enables those in range before rendering. Leaving range changes only marker presentation and perceived membership. It keeps the objective active, leaves its collider and runtime state intact, and retains the current marker colour. Disabled or destroyed objectives drop out on the next refresh. A completed objective can remain perceived and visible while its availability is false.

Interaction queries colliders only on input, resolves each hit to its owning objective, and checks centre distance, availability, and the current perception range. The final selected objective uses the existing completion path. `WorldObjective.Interact` itself depends on availability and a valid reward recipient, so the underlying completion lifecycle works for hidden objectives.

### Future Recommendation-System Queues

`Q_system(t+1) = (Q_current(t) ∪ Q_sacrificed(t)) \ Q_utilised(t)`

| Concept | Boundary |
| --- | --- |
| World existence | Scene instances and their runtime state belong to the gameplay world. The internal active registry serves perception and includes objectives a player may never have seen. |
| Local perception | Applies a player's circular range test to the position of each active objective. The local view uses the result to show markers. |
| Player knowledge | Holds only that player's currently perceived objectives. Discovery stays local, and entries leave the collection when they go out of range. |
| System knowledge | Comes from the future queue update. Perception alone sends no data to the system. |
| Current Queue | Holds information the future recommendation system has already retained. |
| Sacrificed Queue | Receives the player's location and selected perceived objective information only after an explicit sharing choice. Stable instance IDs support record matching and deduplication. |
| Utilised Queue | Identifies retained information to remove when an objective completes or becomes otherwise unavailable under future rules. The existing per-objective `Completed` event carries the objective and its ID. Walking away or hiding a renderer is a perception change and leaves retained information eligible for the future system. |

Future recommendation candidates come from explicitly contributed and retained records. The world registry is for gameplay discovery. Queue maintenance and recommendation ranking are separate future responsibilities.

## Scene Configuration

The player spawns at `(0.12, -1.27, 0)`. All markers reuse the Phase 2 sprite, sorting, half scale, and an Objective-layer trigger. All positions below are world-space, with Z equal to zero.

| Marker | Instance ID | X, Y | At spawn |
| --- | --- | --- | --- |
| Training Marker | `sample-scene-training-marker` | 2.12, -1.27 | Visible |
| Square Marker | `sample-scene-square-marker` | 3.50, -1.27 | Visible |
| East Meadow Marker | `sample-scene-east-meadow-marker` | 7.00, -4.00 | Visible |
| West Lane Marker | `sample-scene-west-lane-marker` | -12.00, -6.00 | Hidden |
| South Bridge Marker | `sample-scene-south-bridge-marker` | 0.00, -14.00 | Hidden |

* **Perception** uses a **10-unit radius**. Town tiles are 16 pixels at 16 pixels per unit, so a 20-unit diameter spans 20 tiles. The town floor sprite spans 80 × 60 units and the existing orthographic camera spans 20 units vertically. At 16:9 the view is about 35.6 units wide. The chosen circle fits the study's approximate 20–25-block span and requires exploration within the town.
* **Interaction** uses the existing **0.8-unit radius**, measured to the marker centre after the collider query. Training and Square are 1.38 units apart, so both centres can be eligible from the space between them.
* Select the Player in the Scene view to inspect the cyan perception and yellow interaction gizmos. During Play Mode the Perception Inspector shows the current objective count.

## Editor Automation

Run **Tools → Objectives → Set Up SampleScene Local Perception** in Edit Mode. The utility uses the original Training Marker to configure missing markers, looks up existing markers by their stable IDs, and preserves their positions and the existing perception radius on reruns. It validates the expected definition, sprite, trigger, layer, and player interaction mask before saving `SampleScene`. If the original marker is missing, run the Phase 2 Training Marker command first.

## Phase 3 Verification

### Automated Play Mode and Editor Checks

Use **Window → General → Test Runner → PlayMode** to run the scene tests. They exercise keyboard interaction, initial and changing perception, independent observers and objective states, disabled and destroyed objectives, range gating, deterministic selection, reward totals, and the Phase 2 lifecycle and controls.

| Check | Result in Unity 6000.3.22f1 batch mode |
| --- | --- |
| Script compilation | Passed with no C# compiler errors on the final run. |
| Play Mode suite | Five passed, zero failed, zero skipped. Both Phase 2 regression tests passed. |
| Scene setup idempotency | Passed. Rerunning the setup on the configured scene left the scene file byte-for-byte identical, as verified by its SHA-256. |

| Play Mode test | Result |
| --- | --- |
| `ECompletesTheMarkerOnceAndLeavingRangePreservesCompletion` | Passed. The original marker grants rewards once and stays completed after the player leaves and returns. |
| `PlayerWalksAndAnimatesAgainstRiverCollision` | Passed. Keyboard movement, directional animation, camera follow, and river collision work. |
| `PerceptionTracksRangeRadiusAndObjectiveLifecycle` | Passed. Initial visibility, radius and range changes, independent observers, and objective disable, destruction, and hidden completion behave as expected. |
| `InteractionRequiresBothRangesAndCompletesNearestAvailableOnly` | Passed. Interaction requires both ranges, selects one eligible objective, and awards each objective's rewards once. |
| `EqualDistanceUsesOrdinalInstanceId` | Passed. An exact distance tie resolves by ordinal instance ID. |

The tests ran in an isolated copy of the project. The batch-mode visibility assertions check renderer state and colour.

### Manual Gameplay Acceptance

The project owner confirmed that all six checks passed in the Unity Game view.

| Acceptance check | Result |
| --- | --- |
| Spawn visibility and interaction | Passed. Training, Square, and East Meadow were visible. West Lane and South Bridge were hidden, the environment remained visible, the perceived count was three, and **E** awarded nothing at spawn. |
| Overlapping interaction ranges | Passed. The first **E** completed Square and awarded 10 Coins and 20 Score. The second completed Training and brought the totals to 20 Coins and 40 Score. Another press left the totals unchanged. |
| Exploration and discovery | Passed. East Meadow and West Lane were independently discoverable and completable. West Lane appeared as the player approached and earlier markers disappeared with distance. |
| South Bridge and total rewards | Passed. South Bridge appeared as the player approached after crossing the bridge. Completing it brought the totals to 50 Coins and 100 Score. |
| Returning to a completed objective | Passed. Square reappeared gray and another **E** left the totals unchanged. |
| Player controls and presentation | Passed. WASD and arrow keys, directional idle and walk animations, camera follow, and river collision worked in gameplay. |

## Known Limitations

* Perception is a per-frame circular distance check over active objectives. It ignores line of sight and uses no discovery memory. Marker rendering is driven by one local view in SampleScene.
* Completion and reward totals last for the current scene load. Placeholder marker art and Console reward messages remain development tools.

## Deliberately Deferred Features

Information sharing, all three queues, recommendation generation, ranking and explanations, multiplayer, permanent discovery memory, additional objective types, capability checks, upgrades, fog of war, player-facing objective UI, leaderboards, and save/load.
