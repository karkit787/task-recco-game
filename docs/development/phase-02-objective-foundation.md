# Phase 2 — Objective Foundation

## Status

**Completed.** The scene is saved, both automated Play Mode tests passed in Unity 6000.3.22f1, and all manual gameplay acceptance criteria passed.

## Goal

Establish one playable objective in `SampleScene`.

> **Walk to the Training Marker → enter interaction range → press E → complete the objective and earn 10 Coins and 20 Score.**

---

## Implemented Features

* The player can inspect the Training Marker through the existing `Player/Interact` action, bound to **E** on keyboard.
* Entering range allows interaction. Completion requires an input press.
* Completing the objective grants **10 Coins** and **20 Score** and turns the marker gray.
* The objective awards its rewards once per scene instance. Walking away and returning keeps the marker completed.

## Component Responsibilities

| Component | Responsibility |
| --- | --- |
| `ObjectiveDefinition` | Stores the shared ID, display name, type, difficulty, rewards, and capability requirements. |
| `ObjectiveCapabilityRequirements` | Stores movement level, combat level, and equipment requirements in the definition. |
| `ObjectiveInstance` | Owns the runtime transition from `Available` to `Completed` and rejects subsequent completion attempts. |
| `WorldObjective` | Connects the placed marker's ID and definition to an objective instance. It grants rewards, updates the marker colour, and raises the completion event. |
| `PlayerInteraction` | Reads `Player/Interact` and queries nearby colliders on the Objective layer. |
| `PlayerProgression` | Tracks the player's Coins and Score as separate totals. |

## Objective Architecture

```text
Player/Interact (E)
    → PlayerInteraction searches the Objective layer within 0.8 units
    → WorldObjective asks its ObjectiveInstance to complete
    → On the first completion, PlayerProgression receives 10 Coins and 20 Score
    → WorldObjective tints the marker gray
```

`InspectTrainingMarker.asset` supplies shared data. `WorldObjective` constructs a separate runtime instance for the placed marker when the scene loads.

---

## Scene Configuration

```text
SampleScene
├── Player (prefab instance)
└── Objectives
    └── TrainingMarker
```

* Player spawns at `(0.12, -1.27, 0)`. The marker is two world units east at `(2.12, -1.27, 0)`.
* The marker uses `training_marker.png` at half scale, a trigger `CircleCollider2D`, and the Objective layer. The trigger lets the player walk through it.
* `WorldObjective` references the existing `InspectTrainingMarker.asset` and the marker's own `SpriteRenderer`. Its instance ID is `sample-scene-training-marker`.
* The Player prefab supplies `PlayerInteraction` and `PlayerProgression`. Its interaction mask includes the Objective layer.

To rebuild the marker configuration, run **Tools → Objectives → Set Up SampleScene Training Marker** in Unity. The command saves `SampleScene` and reuses the existing marker on subsequent runs.

---

## Phase 2 Verification

### Automated Play Mode and Editor Checks

The Play Mode tests in `Assets/Tests/PlayMode/TrainingMarkerTests.cs` exercise the scene through keyboard input. Run them from **Window → General → Test Runner → PlayMode**.

| Check | Result |
| --- | --- |
| Unity script compilation | Passed with no C# compiler errors. |
| Training Marker lifecycle | Passed. E at spawn had no effect, and walking into range left the marker available. E in range completed the marker, turned the renderer gray, and granted exactly 10 Coins and 20 Score. Repeated presses and leaving and returning preserved the completed state and reward totals. |
| Player controls | Passed. Keyboard movement moved the player to the riverbank, the existing river collider stopped movement through the bank, and the Animator switched between Walk and Idle while keeping the last facing direction. |
| Scene setup rerun | Passed. Two successive saves with the configured marker produced the same scene file hash. |

The tests ran in batch mode using simulated keyboard input and checked the renderer's tint and Animator state directly.

### Manual Gameplay Acceptance

The project owner tested `SampleScene` in the Unity Game view and confirmed that all acceptance criteria passed.

| Acceptance check | Result |
| --- | --- |
| Player movement, collision, and animation | Passed. All three worked during gameplay. |
| Pressing E outside interaction range | Passed. The objective stayed available and awarded nothing. |
| Approaching without pressing E | Passed. Entering range left the objective available. |
| Pressing E within interaction range | Passed. The objective completed and awarded exactly 10 Coins and 20 Score. |
| Completed marker appearance | Passed. The marker turned gray in the Game view. |
| Repeated interaction | Passed. Further presses awarded no additional Coins or Score. |
| Leaving and returning | Passed. The marker stayed completed and the reward totals were preserved. |

## Known Limitations

* Completion and progression totals are held in memory for the current scene load. Reloading the scene starts a fresh session.
* The marker uses placeholder art. The Unity Console reports completion and reward totals during development.
* This objective has zero capability requirements. Capability enforcement is deferred.

## Deliberately Deferred Features

* Additional objective types and capability checks.
* Local perception and objective discovery.
* Recommendation ranking and information sharing.
* Reward and interaction UI, upgrades, persistence, and multiplayer.
