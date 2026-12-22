# Phase 4C — Combat Objectives

## Status

**Completed.** The initial implementation and combat refinement passed automated verification. The project owner accepted Phase 4C and authorized committing and pushing to main on 22 December 2026.

## Goal

Extend the existing objective loop with one reusable combat objective and a directional melee attack, animated enemies, health, defeat progression and the existing reward lifecycle.

## Player Combat

Space initiates a swing in the last cardinal movement direction. E remains the objective interaction control. PlayerCombat reads the existing Input System Attack action, locks movement during a 0.4-second attack, applies a single hit window at 0.18 seconds, and enforces a 0.55-second cooldown. Holding Space does not repeat attacks. Damage defaults to 1 HP and the range defaults to 1.0 world unit. The actual SampleScene player transform is scaled to 0.5, so this reach was calibrated from Unity-rendered attack captures.

The hit query considers enemy colliders in the configured Enemy physics layer. Centre distance and facing dot product constrain the swing to a forward sector. A per-swing set of enemy components prevents duplicate hits from overlapping colliders. A linecast against blocking terrain rejects obstructed targets and ignores the attacking player's own colliders.

Attacks are blocked while the inspection modal is open and while carrying a parcel. A carrying player receives a reminder to finish delivery. The attack uses the existing Animator Controller with four added directional states. PlayerAnimation retains its last-facing behaviour and PlayerCombat selects the corresponding attack state, then returns to idle or walking. The existing carry override controller and parcel attachment continue to be used for delivery. The original unused template Attack bindings are replaced by Space; Move, E/Interact and the UI action map retain their existing bindings.

## Animation and Artwork

The existing character sheet is 128 × 192 pixels with sixteen 32 × 48 frames at 16 pixels per unit. The combat generator copies the directional idle artwork into a separate sheet with three frames per direction, retaining its original appearance and centre pivot. Original weapon, hand and raised-arm shapes create wind-up, strike and recovery poses. The combat sheet uses transparent 48 × 64 pixel frames centred on the same pivot as the original art. The larger transparent frame accommodates the extended weapon. Attack clips run at 7.5 fps. The timed hit occurs during the second frame.

Tiny Battle and Tiny Dungeon sheets were inspected. The available tiles do not provide a complete matching slime idle, movement, hurt and death sequence, so the Editor generates original 16 × 16 slime poses. The slime sheet uses a blue-teal palette to contrast with the existing grass. It has three frames in each of four rows:

- Idle: pulsing shape at a slow loop.
- Move: hopping shape at a faster loop.
- Hurt: compressed orange reaction followed by a changing shape and colour.
- Death: progressively shrinking defeated shape.

All generated textures use 16 pixels per unit, point filtering, uncompressed imports and no mipmaps. The player artwork and Tiled assets retain their original files and GUIDs. The existing Kenney assets are CC0; the original slime and weapon shapes are generated locally from project code.

## Enemy Architecture

EnemyHealth owns stable instance ID, enemy type, maximum/current health, damage validation and one defeat event. It disables all associated colliders immediately at defeat. EnemyBehaviour uses a kinematic Rigidbody2D to move back and forth around its assigned home position, with a configurable 0.65-unit limit and a pause at each end. It plays animation states matching movement, hurt and death, stopping movement during hurt and hiding the sprite after the death clip.

Pre-acceptance damage to objective-linked enemies is rejected with feedback, so early attacks cannot permanently remove required enemies. Dead enemies cannot be damaged again. Defeated enemies remain defeated until the scene reloads.

## Objective Integration

Clear Forest Slimes is an Easy Combat objective requiring three defeats, each slime having 3 HP. Rewards are 30 Coins and 50 Score. ObjectiveDefinition owns requirements and rewards, ObjectiveInstance owns per-instance defeat progress, and WorldObjective validates and records each unique enemy defeat. It calls the same authoritative completion method used by other objective types.

The existing interaction selector, preview, inspection modal, player acceptance, objective tracker, local perception, completion notifications and progression HUD are reused. The tracker displays current defeat count and progress bar, and points to the encounter parent marker. Enemies do not enter the objective discovery registry or recommendation candidates. Acceptance and local knowledge do not share information.

## Encounter Scene

The open eastern grassland beyond the herb patch was selected after inspecting the Tiled floor, decoration and NPC layers and SampleScene river collider bounds.

| Object | Position (X, Y) | Stable ID |
| --- | --- | --- |
| ClearForestSlimes | (23.5, -4.5) | sample-scene-clear-forest-slimes |
| Slime01 | (25.5, -3.5) | sample-scene-clear-forest-slimes-enemy-01 |
| Slime02 | (27.5, -5.5) | sample-scene-clear-forest-slimes-enemy-02 |
| Slime03 | (25.5, -7.5) | sample-scene-clear-forest-slimes-enemy-03 |

Hierarchy: Objectives / ClearForestSlimes / Slime01, Slime02, Slime03. The marker and enemy prefabs use existing sorting and material settings. Enemy trigger colliders are placed on the Enemy layer for melee queries.

## Editor Setup

Run **Tools → Objectives → Set Up SampleScene Combat Objective** in Unity 6000.3.22f1. CombatObjectiveSetup performs scene validation, creates missing definition, prefabs, sprites, clips and controller assets, configures the Attack binding and Enemy layer, places the objective and three enemies by stable IDs, adds PlayerCombat and saves.

CombatAnimationSetup owns pixel art generation, sprite import/slicing, clip creation and Animator state configuration. Existing generated asset paths and stable scene IDs preserve manual positions and prevent duplicates.

The batch entry point TaskReccoGame.Editor.CombatObjectiveSetup.VerifySetup runs setup twice, hashes all Assets files and TagManager.asset, then reruns the earlier training, perception, collection, HUD and delivery setup commands and compares hashes. A separate Editor batch entry point TaskReccoGame.Editor.CombatAnimationSetup.RegenerateArtwork explicitly regenerates only the original combat artwork when requested; the normal setup preserves art and existing sprite GUIDs.

## Verification

| Check | Result |
| --- | --- |
| Unity Editor compilation and setup | Passed, Unity 6000.3.22f1. |
| Play Mode tests | 18 passed, 0 failed, 0 skipped (15 previous and 3 combat tests). |
| Repeated setup and earlier-phase hash checks | Passed: all 276 SHA-256 hashes unchanged for each verification. An explicit manually adjusted position was preserved. |
| Visual acceptance | Graphics-enabled Unity Editor captures reviewed for encounter placement, enemy scale and all four strike directions. Full interactive gameplay and HUD acceptance remain pending. |

The initial Play Mode run found that a collider added to an enemy after spawning was omitted from its cached death-collider list. EnemyHealth now collects all child colliders at the one-time defeat transition. The focused regression test retains the duplicate collider and verifies both single damage per swing and collider disabling. The final suite also covers four attack directions, held input, modal and carrying restrictions, damage timing, facing and range, terrain obstruction, enemy idle/move/hurt/death states, pre-acceptance damage rejection, one defeat event per enemy, partial rewards, final rewards, tracker persistence outside perception, completed marker appearance and earlier objective behaviour.

Git review confirmed the original Tiled map, tilesets, environment textures, base character artwork and delivery override controller were unchanged. All 156 asset GUIDs are unique with metadata present for new assets. The existing non-Attack input bindings are semantically unchanged, and the base player Animator retains its prior states with four combat states added.

## Visual Validation

Unity rendered the actual SampleScene encounter and sampled each attack clip at the active hit time at 1280 × 720. The screenshots are saved under the ignored Logs directory as phase4c-encounter.png and phase4c-AttackUp/Down/Left/Right.png. This confirmed open grassland around all three enemies, distinct slime colouring, consistent sprite sizes and attack orientation. The range was tightened to 1.0 unit to match the scaled player and slime width. An Editor check also moved Slime01 by 0.2 units, reran setup, verified the position was retained, and restored the original coordinates. Interactive motion, combat feel and HUD layout remain subject to manual gameplay review. The far eastern camera view can show the original map edge; no change to terrain or camera boundaries was made.

## Manual Acceptance Checklist

- Open SampleScene, move in four directions and press Space. Check visible swings and return to normal animation.
- Verify holding Space starts only one swing and attacks cannot be used while carrying the parcel or inspecting an objective.
- Travel east of the herb patch and observe the slime size, idle and movement.
- Inspect the combat request, decline, then inspect and accept. Verify 0/3 in the active tracker.
- Attack from the correct direction and distance, observe hurt feedback and animation, and defeat each slime.
- Verify 1/3, 2/3, then final completion. Confirm 30 Coins, 50 Score and a single completion notification.
- Verify the completed marker and absence of defeated enemies after returning.
- Complete training, herb and delivery objectives to check compatibility.
- Test HUD at 1920 × 1080 and 1280 × 720, check the Console, and rerun setup after adjusting an encounter position.

## Engineering Principles and Limitations

The player combat, enemy health and enemy presentation components have focused responsibilities. Authoritative damage timing, progress validation and reward logic are separate from the Animator. Configurable definitions and stable instance IDs support future encounters, and Editor automation makes the scene reproducible.

Phase 4C is offensive melee combat only. Reciprocal enemy attacks, player health, advanced AI, respawning, loot, equipment, upgrades, inventory, recommendation queues, research logging, save/load and multiplayer are deferred. Scene-session state, straight-line objective navigation and simple bounded wandering remain the scope of this phase.

## Combat Refinement — Manual Playtesting Feedback and Corrections

### Feedback and design changes

The initial Phase 4C baseline passed 18 Play Mode tests and preserved 276 setup hashes. Manual feedback identified predictable horizontal slime movement, lack of reciprocal combat, weak hit confirmation, and a short sword and melee range. This iteration retains the same three enemies, objective, rewards and encounter coordinates.

| Feature | Initial Phase 4C | Refined combat |
| --- | --- | --- |
| Enemy movement | Horizontal patrol | Seeded wandering in two dimensions, chase, telegraph, strike, recovery and return |
| Player health | Deferred | 5 HP, 1 damage per slime strike, 0.8-second immunity |
| Melee attack | 1-unit forward sector | 1.5 × 1.1-unit forward-oriented box, 1 damage |
| Weapon art | Short directional sword | Larger original pixel sword, wind-up/strike/recovery and active swing arc |
| Hit feedback | Hurt animation and HUD text | Hurt flash, collision-aware knockback, spark, floating damage number and local hit pause |
| Defeat | Deferred | Persistent defeat notice, R restarts the scene |

### Enemy State Machine

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Wandering
    Wandering --> Idle
    Idle --> Chasing: detect player
    Wandering --> Chasing: detect player
    Chasing --> TelegraphingAttack: in range and cooldown ready
    TelegraphingAttack --> Attacking: wind-up finishes
    Attacking --> Recovering: active window ends
    Recovering --> Chasing: player leaves reach
    Recovering --> TelegraphingAttack: cooldown ready
    Chasing --> ReturningToSpawn: disengage or leash
    Recovering --> ReturningToSpawn: disengage or leash
    ReturningToSpawn --> Idle: reaches home
    Chasing --> Hurt: hit
    Wandering --> Hurt: hit
    Idle --> Hurt: hit
    TelegraphingAttack --> Hurt: hit
    Attacking --> Hurt: hit
    Recovering --> Hurt: hit
    ReturningToSpawn --> Hurt: hit
    Hurt --> Idle: hurt duration ends
    Hurt --> Dead: lethal hit
    Dead --> [*]
```

Any living state can transition directly to Dead when health reaches zero.

EnemyBehaviour makes deterministic destination decisions using a configured random seed combined with the stable enemy ID. Slimes wander around their home point (0.65 units), wait between moves, detect within 4 units and disengage beyond 6 units. Their chase is bounded by a 4.5-unit home leash. Movement speed is 0.65 units/s when wandering and 1.9 units/s when chasing. Circle casts constrain movement against terrain, the player body and other enemies. Attack preparation stops movement and locks the attack direction; a 0.55-second telegraph leads to a 0.22-second active lunge (0.22 units) and 0.65-second recovery. Attack cooldown is 1.65 seconds. Each attack makes one damage attempt during its active window, requiring range, forward direction and line of sight. The attack and telegraph have separate sprite clips, with a bright orange warning symbol above the enemy only during preparation.

### Player Health and Retry

PlayerHealth owns maximum/current HP, damage acceptance, immunity, hurt timing and events. A child circle trigger (local radius 0.68, local vertical offset -0.22, approximately 0.34-unit radius at the existing player scale) represents the player damage region. The existing physical body collider remains responsible for movement.

A successful slime hit grants 0.8 seconds of immunity, flashes the player and pushes the player a short distance through the existing Rigidbody2D movement path. While the inspection modal is open, player damage is rejected to let the player read the request. Enemies otherwise threaten the player before or after objective acceptance, including while carrying a parcel. Melee remains blocked while carrying.

At zero HP, PlayerHealth emits defeat once. PlayerMovement, PlayerInteraction and PlayerCombat stop accepting normal actions, the HUD displays a persistent defeat message, and pressing R reloads SampleScene. This resets scene-session balances, accepted objectives, enemies, delivery stages and health, preventing stale encounter state or duplicate rewards. There is no persistent checkpoint system.

### Melee and Feedback

The player attack query is a forward-offset box, centred 0.75 units ahead of the player, 1.5-unit reach and 1.1-unit width, rotated to match the last cardinal facing direction. Target centre must fall within the forward box, and a terrain linecast rejects attacks through blocking obstacles. The initial 0.4-second movement lock, 0.18-second active frame and 0.55-second cooldown remain. Per-swing enemy deduplication continues to prevent multiple damage events from overlapping triggers.

The original character pixels are retained in larger transparent 112 × 112 attack frames. The original SpriteRect IDs and clip references are preserved while expanding visible weapon length and adding a pixel swing arc. The ordinary idle/walk and delivery override assets are unchanged.

EnemyHealth emits a confirmed-damage event only after damage has been accepted. The enemy impact component shows a brief spark and floating damage number (0.38 seconds), while EnemyBehaviour interrupts movement, flashes and applies collision-aware knockback in the actual swing direction (0.35 units over approximately 0.14 seconds). A local 0.06-second Animator pause emphasizes confirmed strikes. The authoritative attack timer accommodates the pause, and cancellation or disabling restores Animator speed. Global Time.timeScale is never modified. The player health HUD displays HP and a temporary damage notification.

The event surfaces AttackStarted, HitConfirmed, Damaged and Defeated support future audio integration. The warning uses distinct artwork and never reuses the confirmed-hit spark. No suitable existing licensed audio clips were found, so sound remains deferred.

### Animation Priority

Defeat blocks further input and displays persistent defeat presentation. Hurt cancels an active player attack, briefly interrupts movement and uses flash/knockback feedback; normal movement resumes after recovery. Attack plays the existing directional state when eligible. Parcel carrying retains the existing override controller and attachment; it blocks player melee without dropping the parcel. Otherwise normal idle/walk animations continue. Enemy death and hurt override regular AI and animations.

### Editor Setup and Verification

The Combat Objective setup menu was extended to add the health component, body hurtbox trigger, health label, target references, refined attack art and clips, impact sprite and feedback components on the existing enemy prefab. Existing instance IDs, positions, health configuration, objective definition and rewards are reused. The original attack sprite GUIDs remain stable during explicit sheet migration. No Tiled asset or exported map changes are required.

| Check | Refined result |
| --- | --- |
| Unity Editor compilation and setup | Passed |
| Repeated setup and earlier-phase hashes | Passed. All 294 hashes preserved after repeated refined setup, earlier setup commands and the restored adjusted-position check. |
| Play Mode | 24 passed, 0 failed, 0 skipped. All 18 original tests retained and six focused refinement tests added. |
| Visual acceptance | Graphics-enabled Play Mode camera frames inspected for all four sword directions, the enemy telegraph and confirmed hit spark/damage number. Project-owner manual acceptance recorded on 22 December 2026. The retained walkthrough can be used for future regression testing. |

The final test suite additionally verifies deterministic repeated wandering destinations and movement on both axes, chase and disengagement, telegraphed attack misses and hits, health and immunity, collision-safe chase/knockback, the cooldown after the active attack, lateral melee misses, confirmed feedback lifetime, defeat/retry and preservation of all 18 baseline scenarios. The original offensive progression test isolates enemy detection so the original damage and reward assertions remain stable while dedicated refinement tests exercise reciprocal combat.

The setup verifier temporarily adjusts Slime01 by 0.2 units, verifies rerunning setup preserves the adjusted location, restores the position and confirms all 294 hashes match the pre-check scene and assets. The three original encounter coordinates and reward configuration are unchanged.

Visual evidence is saved in the ignored Logs folder as refinement-AttackUp/Down/Left/Right.png, refinement-slime-telegraph.png and refinement-hit-feedback.png. The live game camera captures show the larger sword, actual strike orientation, orange warning, damage number and impact spark at 1280 × 720. The automated batch screen capture did not produce a full-screen overlay screenshot. The owner subsequently accepted the phase after manual playtesting.

### Manual Acceptance Checklist

1. Enter SampleScene and check HP 5/5 next to the balance HUD.
2. Test the larger Space sword swing in all directions, hit region and short attack lock.
3. Travel to the existing combat marker at (23.5, -4.5). Observe wandering, chase and telegraph, then move away to dodge or disengage.
4. Let one attack connect; confirm one HP lost, flash, knockback and immunity.
5. Inspect and accept Clear Forest Slimes. Confirm 0/3 and defeat each enemy with valid swings. Check the confirmed hit spark, damage number, knockback and partial progression.
6. Verify final 30 Coins and 50 Score, completed marker and one completion notification.
7. Check existing training, herb and delivery objectives. While carrying, verify melee cannot start and damage feedback remains valid.
8. Allow defeat, press R and verify reset to a playable scene with full HP.
9. Check the HUD at 1920 × 1080 and 1280 × 720, the Console, and setup preservation of scene positions.

### Limitations

This is a local collision-aware state machine, not a full navigation system. Slimes pause or turn when blocked rather than solving paths around complex structures. The encounter uses three enemies with individual cooldowns and shared player immunity. No advanced group tactics, player equipment, audio, consumables, respawn checkpoints, save/load or recommendation changes are included. The original initial-phase verification results are retained above.
