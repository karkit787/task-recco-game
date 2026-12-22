# Phase 4A — Collection Objectives

Phase 4A.2 adds explicit acceptance before herb pickup. The current herb sprites stay visible outside perception, while pickup still uses perception and interaction range. The original behaviour and verification are recorded below. [Current collection flow](phase-04a2-objective-acceptance-and-tracking.md#herb-visibility-and-eligibility)

## Status

**Completed.** All seven automated Play Mode tests passed at this phase. The project owner approved the combined Phase 4A milestone on 22 December 2026.

## Goal

> Explore the town, discover medicinal herbs, and press **E** near three separate plants to earn **15 Coins** and **30 Score**.

## Implemented Features

* **Gather Medicinal Herbs** is an Easy Collection objective with no capability requirements. It starts at 0/3 and remains available at 1/3 and 2/3. Each pickup logs the new count in the Unity Console. The third pickup awards the full reward, turns the marker gray, and raises `WorldObjective.Completed` once.
* Herbs can be collected in any order without visiting the marker. Each plant disappears on pickup and stays collected after the player walks away and returns.
* The five interaction markers retain their independent state and rewards.

## Component Responsibilities

| Component | Responsibility |
| --- | --- |
| `ObjectiveDefinition` | Stores the required quantity and the existing objective configuration. |
| `ObjectiveInstance` | Owns the runtime count and gates completion on the required quantity. |
| `WorldObjective` | Owns the placed objective ID and centre. Records pickups and runs the existing reward, tint, and completion event flow. |
| `CollectibleResource` | Holds a resource ID, position, parent objective reference, and independent collected state. Hides its sprite and disables its root trigger on collection. |
| `PlayerInteraction` | Resolves Objective-layer collider hits to interaction targets and selects one by centre distance, then ordinal ID. |
| `PlayerPerception` | Uses each marker or plant's position to drive the local presentation. Only objective markers contribute to `PerceivedObjectives`. |
| `PlayerProgression` | Receives the Coins and Score once the parent objective completes. |

## Architecture and Data Flow

The keyboard **E** binding still uses the established **0.8-unit** interaction radius. Collider hits resolve to their owning target, so child colliders do not create extra pickups. Interaction checks current perception distance as well as resource visibility. The collection marker provides the objective's world position, and pressing E at the marker can only affect a nearby eligible herb.

Each accepted interaction increments the objective count and consumes that herb before notifying any completion listeners. Partial collection changes neither reward total. Perception only changes presentation. Leaving the default **10-unit** radius hides uncollected herbs and the marker, while the runtime count and pickup state remain in memory. Completed markers reappear gray when perceived.

### Future Recommendation-System Queues

`System Queue = Current Queue + Sacrificed Queue − Utilised Queue`

The parent objective is the single recommendation candidate. Its stable instance ID and centre belong to the objective record. The three resource IDs identify individual pickups and remain distinct from the objective ID. Perception works from world state and discovery stays local. Future system knowledge would come from explicit sharing. Leaving range and partial collection do not trigger utilisation. The parent's existing completion event provides its stable instance ID for future utilisation records.

## Scene and Asset Configuration

```text
SampleScene
└── Objectives
    ├── [five existing interaction markers]
    └── GatherMedicinalHerbs (CollectionObjective prefab)
        ├── Herb01 (CollectibleHerb prefab)
        ├── Herb02 (CollectibleHerb prefab)
        └── Herb03 (CollectibleHerb prefab)
```

The east-side grass is reachable from the square along the north side of the river. All coordinates are world-space, with Z equal to zero.

| Object | Stable ID | X, Y |
| --- | --- | --- |
| GatherMedicinalHerbs | `sample-scene-gather-medicinal-herbs` | 17.5, −5.5 |
| Herb01 | `sample-scene-medicinal-herb-01` | 16.5, −4.5 |
| Herb02 | `sample-scene-medicinal-herb-02` | 17.5, −4.5 |
| Herb03 | `sample-scene-medicinal-herb-03` | 18.5, −5.5 |

* The marker reuses `Assets/Art/Markers/training_marker.png`. The plant sprite is the leafy sprout at zero-based column 5, row 5 from the top of `Assets/Art/Background/tiny_farm/tilemap_packed.png`. The Tiny Town sheet was also inspected and contains terrain plants and mushrooms. The standalone crop keeps both sheets and their import settings intact. [Kenney Tiny Farm, CC0](https://kenney.nl/assets/tiny-farm)
* Unity imports `Assets/Art/Sprites/medicinal_herb.png` as a transparent single **16 × 16** sprite with **16 pixels per unit**, Point filtering, no compression, and no mipmaps. Both prefabs reuse the marker material and render on the Default sorting layer at order 9. They use the Objective physics layer and 0.35-unit circle triggers.
* `GatherMedicinalHerbs.asset` supplies the configuration. The placed instances supply the stable IDs and the three resource-to-objective references. Changing the herb prefab's SpriteRenderer sprite updates the artwork.
* Tiled remains the source for the 80 × 60 static town. The existing workflow uses exported layer textures as Unity sprites and has Unity-authored river colliders. Phase 4A places the marker and herbs in Unity. No Tiled re-export or art work is required for acceptance.

## Editor Automation

In Edit Mode, run **Tools → Objectives → Set Up SampleScene Collection Objective**. With the Phase 2 and Phase 3 configuration present, it extracts and imports the sprite if needed, creates missing definition and prefab assets, and saves missing scene instances. Reruns match instances by stable ID and preserve their transforms and existing prefab and definition assets. Scene placement supports Undo. When placing additional prefab instances manually, assign a unique ID to each and link each resource to its Collection objective.

## Phase 4A Verification

### Automated Play Mode and Editor Checks

Run the suite through **Window → General → Test Runner → PlayMode**. The collection tests use keyboard input and check per-resource perception, the two range gates, nearest selection and ID ties, multiple colliders, partial progress, reward totals, the completion event, and returning to collected resources. The original five Play Mode tests remain in the suite.

| Check | Result in Unity 6000.3.22f1 batch mode |
| --- | --- |
| Script compilation | Passed. Unity compiled the gameplay, Editor, and Play Mode test assemblies. |
| Play Mode tests | 7 passed, 0 failed, 0 skipped. Both new collection tests and all five Phase 2 and Phase 3 regression tests passed. |
| Phase 4A setup | Generated the scene configuration and new assets in an isolated copy. A second run preserved the SHA-256 hashes of the scene, both prefabs, the definition, and the sprite. |
| Earlier setup commands | The Phase 2 and Phase 3 commands both ran successfully and preserved the same hashes. |

Batch mode verified keyboard interactions and renderer state. The checklist below covers the visual and navigation checks in the Game view.

### Manual Gameplay Acceptance

The checklist below records the original Phase 4A behaviour. The project owner approved the updated gameplay flow in Phase 4A.2.

1. Open `SampleScene`, clear the Console, enter Play Mode, and focus the Game view. At spawn the new marker and herbs should be hidden. Keep the existing markers untouched if you want isolated reward totals.
2. Walk south to approximately Y = −4, then east past East Meadow to the grass around X = 17.5. As you approach, check that the marker and herbs appear and that walking nearby yields no progress.
3. Press **E** at the centre of the collection marker (17.5, −5.5). The nearest herb is one unit away, so the Console should show no pickup. Move within 0.8 units of a herb and press **E**. Check that one plant disappears and the Console reports **1/3**. Press **E** again from the same spot with the other herbs out of interaction range.
4. Walk back toward spawn until the remaining herbs and marker leave perception, then return. Check that the first plant stays gone. Collect one more herb and confirm **2/3** with no reward message.
5. Collect the final herb. Confirm **3/3**, one completion message for **15 Coins and 30 Score**, and a gray marker. Leave and return, then press **E** again. The gray marker should return, the plants should stay gone, and no further reward should appear.

## Known Limitations

Progress, collected state, and rewards are held in memory for the scene session. Perception uses circular distance and one local presentation driver. Progress feedback uses the Unity Console. The sprout and reused marker are development art. No additional Tiled or asset-authoring work is required for this phase.
