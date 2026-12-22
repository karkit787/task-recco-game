# Phase 5B — Objective difficulty and eligibility

## Status

Implemented and automated verification passed. Owner manual acceptance is pending.

## Goal

Advanced objectives provide a progression loop from discovery and inspection through an appropriate merchant purchase, explicit acceptance, completion, and increased Coins and Score.

## Runtime design

ObjectiveDefinition retains its Easy, Medium and Hard difficulty and independently configured rewards. ObjectiveCapabilityRequirements retains the serialized Movement, Combat and Gathering fields and adds Armour. Zero means no requirement. Positive levels use AND logic. Negative levels and unsupported legacy equipment identifiers fail closed. Armour uses the existing independent PlayerCapabilities level.

ObjectiveEligibilityEvaluator returns current and required levels and satisfaction for each specified capability. It has no perception, UI, scene enumeration or recommendation dependency. PlayerCapabilities.MeetsRequirements delegates to the evaluator. PlayerActiveObjectives.TryAccept validates eligibility before recording an ID. Accepted objectives retain their membership until their normal completion or unavailability, even if capabilities change.

The inspection panel shows difficulty, rewards, instructions, required and current levels, status, merchant guidance and a disabled Accept button for locked objectives. Decline remains available. The accepted Phase 5A scene has Boots, Sword and Armour at the Blacksmith and Gathering Tools at the Herbalist. Discovery and tracker membership are still independent. No capability upgrade automatically accepts a request.

## Objective configuration

| Objective | Difficulty | Required level | Quantity | Coins | Score |
| --- | --- | --- | --- | --- | --- |
| Gather Crystal Shards | Medium | Gathering 2 | 4 | 45 | 70 |
| Clear Red Slimes | Medium | Combat 2 | 3 | 55 | 90 |
| Urgent Town Delivery | Medium | Movement 2 | Pickup and deliver | 40 | 65 |

Collection uses the existing CollectibleResource and WorldObjective collection progression. Its configurable resource label preserves the herb interaction prompt and allows crystal interaction text. The crystal is original generated 16x16 pixel art, with transparent background, 16 PPU, point filtering, no mipmaps and no compression.

Combat uses EnemyHealth, EnemyBehaviour and EnemyHitFeedback with the existing slime animator and a red renderer tint. The slime frames are original project art generated in Phase 4C. No new third-party art is imported. Each red slime has 5 HP and one attack damage. Existing acceptance gating prevents damage before acceptance and therefore prevents pre-acceptance defeats from consuming target instances.

Delivery uses DeliveryEndpoint, the existing parcel presentation, stage progression and tracker destination. There is no timer. All rewards and duplicate-completion rules use the existing runtime.

## Scene placement

Coordinates are world units based on the exported map composition and existing town layout.

| Object | Position |
| --- | --- |
| Crystal marker | (8.5, -14.5) |
| Crystals | (7.5, -15.5), (9.5, -15.5), (7.5, -17.5), (9.5, -17.5) |
| Red slime marker | (18.5, -15.5) |
| Red slimes | (21.5, -13.5), (23.5, -16.5), (21.5, -19.5) |
| Urgent delivery request and pickup | (-7.5, -7.5) |
| Urgent delivery drop-off | (14.5, -17.5) |

The direct delivery distance is about 24.2 units, compared with the basic delivery's historical 14 units. Existing map textures and NPC artwork are reused. Static placement review is not a manual gameplay acceptance test.

## Economy

Basic collection, combat and delivery rewards total 65 Coins, and each training marker grants 10. A Level 2 Sword costs 30, Boots and Gathering Tools cost 20 each. Completing basic objectives can fund at least one appropriate upgrade, and earned advanced rewards enable further progression. No starting Coins or price changes are needed. Score remains cumulative.

## Editor setup

Run Tools > Objectives > Set Up SampleScene Advanced Objectives. AdvancedObjectivesSetup creates missing definitions and prefab variants through Unity Editor APIs, places instances using stable IDs, associates each target and endpoint with its parent, and saves SampleScene. Existing matched instances preserve their positions. VerifySetup repeats setup, invokes previous setup verifiers, and temporarily moves and restores a crystal while comparing asset hashes.

## Verification

| Verification | Result |
| --- | --- |
| Unity 6000.3.22f1 compilation and initial setup | Passed |
| Complete Play Mode suite | 29 passed, 0 failed, 0 skipped |
| Eligibility cases | No requirements, negative requirement, below / equal / above level, independent Armour and Combat, AND logic |
| Advanced objective regression | Locked discovery and inspection, direct acceptance rejection, no automatic acceptance, explicit acceptance after upgrades, duplicate rejection, physical visibility, blocking collider clearance, pre-acceptance interaction rejection, progress and exact rewards |
| Earlier gameplay regression | All 27 previous tests retained and passed |
| Repeated setup, earlier setup commands and temporary crystal position adjustment | 340 SHA-256 hashes preserved |
| Asset GUID integrity | 188 metadata GUIDs, zero duplicates |
| Scene records | All 373 original records retained, only the Objectives parent changed to include new children; 29 new records |
| Original Tiled map and environment assets | Unchanged in Git |
| Static layout review | Reviewed exported map composite with all advanced positions, and Play Mode blocking-collider clearance checks passed |
| Interactive UI and gameplay acceptance | Pending owner verification |

The first full regression run passed 28 of 29 tests. The existing exact perception-set assertion was updated to include Urgent Town Delivery at the new scene location. The final run passed all 29 tests, with the advanced case verifying all three reward totals (140 Coins and 225 Score), and no skipped tests. Existing assertions continue to check exact perceived objective sets. Logs are in Logs/phase5b-verify-final.log and Logs/phase5b-tests-complete.xml. The annotated map is Logs/phase5b-placement-review.png. The map is a static composition of exported layers and scene coordinates. Rendered Unity Game view screenshots and interactive testing at both target resolutions remain pending.

## Manual acceptance checklist (owner pending)

- Start SampleScene in Play Mode. Check Level 1 capabilities and zero Coins and Score.
- Discover each advanced request, inspect all details, confirm acceptance is disabled and the tracker has no entry.
- Earn Coins through easy objectives, buy the relevant upgrade at the Blacksmith or Herbalist, return and explicitly accept.
- Collect four crystals, defeat three red slimes, and pick up and deliver the urgent parcel. Verify the exact rewards, tracker stages, carry presentation and completion once.
- Check marker perception, physical sprite visibility, paths and combat playability. Check inspection and HUD at 1920x1080 and 1280x720 and the Unity Console.
- Confirm existing easy objectives and merchants still work. Adjust an advanced placement and rerun setup to verify preservation.

## Engineering evidence and deferred features

The new encounters configure existing gameplay classes with new definition assets and stable scene IDs. The eligibility result is available to future Phase 7 candidate filtering independently of objective availability and perception. No recommendation queue, ranking, sharing, persistence or new objective type is introduced. Interactive layout and gameplay acceptance remain pending owner testing.
