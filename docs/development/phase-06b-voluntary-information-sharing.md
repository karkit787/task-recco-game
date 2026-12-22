# Phase 6B — Voluntary information sharing

## Objective and research relevance

The Adventurer's Guild gives the player an explicit choice to contribute current location and locally perceived available objective information. This implements the voluntary information-sharing decision described in the game idea's information-sharing and recommendation sections. The player can continue exploring, completing objectives, earning Coins and Score, and purchasing upgrades irrespective of consent. The supplied game idea was reviewed; a separate user_study_content_doc.md was not present in the local project context.

Phase 6A passed owner manual verification and was committed as 1695387. Phase 6B uses its existing research equation:

```text
Q_system(t+1) = (Q_current(t) U Q_sacrificed(t)) - Q_utilised(t)
```

The information-sharing decision determines which observations enter the knowledge model. The later recommendation phase will use system-known records to filter and rank objectives.

## Scene placement and NPC artwork

Guild Representative is a distinct reusable prefab in SampleScene at world position (-3.5, -4.5, 0), in the open town lawn south of the western bench near the square. The Editor setup checks for existing colliders at the initial location before placing the NPC. The character uses a 16 × 16 purple-hatted civilian tile from the existing CC0 Kenney Tiny Dungeon packed sprite sheet, column 0, row 7. A separate point-filtered sprite is derived from that tile at 16 pixels per unit. The original tileset and exported map layers stay intact.

The prefab uses the existing Objective interaction layer, a trigger collider for interaction, a small solid body collider, and sprite sorting order 10. Its renderer remains visible during exploration. The Guild has its own stable interaction ID and implements IInteractionTarget with a null objective reference, so it does not enter objective tracking or knowledge queues.

The existing E interaction radius of 0.8 units and local perception gate apply. The HUD shows **E — Talk to Guild**.

## Consent interface

The Guild Sharing Modal is built using the existing Gameplay HUD Canvas, TextMeshPro font, panel and button helpers. The reference resolution is 1920 × 1080 with the existing scale-with-screen-size setup. The central panel uses the existing dark panel style and a dim background. Both decision buttons use the same colour and size. No action is selected when the dialog opens.

Title: Adventurer's Guild — Information Sharing

Consent text:

> Share your current location and information about nearby available objectives with the Guild?
>
> Sharing may improve future recommendations. Your location is recorded only when you choose to share.
>
> You can continue exploring and completing objectives if you decline.

Actions: Share Information, Not Now, Close.

## Component responsibilities and consent flow

```mermaid
flowchart LR
    A[Player presses E] --> B[PlayerInteraction validates Guild target]
    B --> C[GuildSharingView shows consent]
    C -->|Share Information| D[Validate and consume active interaction]
    D --> E[GuildRepresentative]
    E --> F[SystemKnowledgeService.TryContribute]
    F --> G[PlayerPerception current available observations]
    F --> H[Contribution history and Sacrificed]
    H --> I[System Queue]
    C -->|Not Now / Close / Escape| J[Dismiss]
    D --> K[HUD feedback]
```

GuildRepresentative implements the world service interaction and delegates validated contributions to the Phase 6A service. PlayerInteraction owns the transient active Guild reference and modal state, validates the nearest eligible target on opening and verifies the active source, range, perception and health before Share. The interaction is consumed before calling the contribution path, so a second button event cannot reuse the same decision. GuildSharingView subscribes to GuildChanged and forwards button events; GameplayHud presents outcome notifications.

Only Share calls the trusted contribution API. Not Now dismisses and displays a neutral message. Escape and Close dismiss the request. Opening, repeated E, refusal, dismissal and invalid requests leave the queues and location history unchanged. The player can return and make a fresh decision. Sharing does not change Coins, Score, objective acceptance, capability levels or objective availability.

The service extracts its existing source validation into an internal IsAuthorizedSource query, reused by the Guild. After a valid contribution request, PlayerPerception refreshes its local view at that moment and the service consumes PerceivedAvailableObjectives. The service captures immutable snapshot records and player position. This retains the Phase 6A API and merge policy. No scene-object scan is added to the knowledge service or UI. PlayerPerception remains the local discovery authority.

The trusted TryContribute API and Editor-only debug buttons remain available for development and existing Phase 6A tests. The normal gameplay path requires a live Guild interaction and explicit Share button event. This is a single-player gameplay consent boundary. Networking and server-side authorization are deferred.

## Queue and snapshot semantics

Each successful choice creates one KnowledgeContribution, including when the objective list is empty. The location is recorded at the time of the decision. If no available nearby objectives exist, the notification confirms the location was shared and no nearby available objectives were found. A successful nonempty share displays confirmation of information sharing. Invalid source or interaction yields failure feedback.

New observations enter Sacrificed and immediately appear in System Queue. Repeated shares preserve a new history entry and location snapshot; the latest authorized record for an instance wins. Existing knowledge persists when the player declines. Utilised IDs exclude completed objectives regardless of subsequent sharing. RetainContributions remains the explicit cycle-advancement operation in the development Inspector. Sharing itself does not advance that cycle.

The player can contribute only objectives actually visible to their local perception at the Guild. Accepted or previously visited objectives outside current perception are excluded. The default perception radius is preserved. Because the Guild is in town, distant objectives may never be available to the Guild during this phase, and an empty contribution is valid.

## Modal input coordination

PlayerInteraction includes the active Guild in IsModalOpen, which already blocks attacks and other interactions. It suppresses repeated E and uses the existing same-frame dismissal guard. PlayerMovement blocks normal movement while the Guild or upgrade modal is open, preserving the prior inspection movement behavior. Damage and defeat follow the existing health rules. Defeat synchronously closes the Guild modal, and disabled interactions, invalid source/range and Escape close it in the normal update path. UI listeners are registered on enable and removed on disable. The panel uses the existing EventSystem and Input System UI module.

## Editor automation and verification

Run **Tools > Recommendations > Set Up SampleScene Guild Sharing** in Edit Mode. GuildSharingSetup validates Phase 6A's configured player source, service and HUD, creates the missing artwork/prefab and scene instance, builds the modal and binds references through SerializedObject and Editor APIs. Existing valid configuration is reused; partial or conflicting setup is reported. Existing manual positions and UI adjustments are retained.

The batch entry point is TaskReccoGame.Editor.GuildSharingSetup.VerifySetup. It compares all asset and TagManager SHA-256 hashes after repeat setup, calls SystemKnowledgeSetup.VerifySetup and its earlier setup verifiers, and temporarily adjusts and restores the Guild position while checking preservation.

## Automated tests

The existing 32 Play Mode tests are retained. Three focused tests extend TrainingMarkerTests.

- GuildConsentDismissalAndModalInput checks range, E interaction, no contribution on open, repeated E, interaction and attack blocking, absence of a default selected action, movement blocking, competing in-range merchant and objective targets, Not Now, Escape and Close, stale Share button and unchanged progression.
- GuildSharingCapturesOnlyCurrentPerceptionAndPreservesHistory checks explicit single contribution, current local observations, exclusion of distant objectives, immutable location snapshots, repeat visits, deduplication, retention, utilisation, decline and unchanged rewards.
- GuildEmptySharingFailureAndDefeat checks empty-objective location sharing, success and failure feedback, invalid source rejection, and immediate defeat dismissal.

Run Window > General > Test Runner > PlayMode, or use Unity 6000.3.22f1 with -batchmode -nographics -projectPath <project> -runTests -testPlatform PlayMode -testResults <results.xml>.

## Verification results

| Check | Result |
| --- | --- |
| Unity 6000.3.22f1 compilation | Passed |
| Full Play Mode suite | 35 passed, 0 failed, 0 skipped (32 existing, 3 Phase 6B) |
| Initial and repeated Guild setup | Passed |
| Earlier setup utilities, including Phase 6A | Passed |
| Scene and gameplay asset hashes | 361 SHA-256 hashes preserved after repeated setup |
| Temporarily adjusted Guild, merchant and previous objective placements | Preserved and restored by setup verifiers |
| SampleScene SHA-256 | F2382C2A5ECFD1BD03DE3ABEBB0AF5C267A6A45A22162F7C1E4516451B4FBDB9 |
| GUID integrity | No duplicate asset GUIDs detected |
| Tiled sources and exported environment textures | Preserved |
| Working Assets compared with the final isolated verified copy | All file hashes matched |

The existing serialized scene records were compared by file ID. The only changes to existing records were the HUD component list, HUD child list and scene roots. All other records matched, including objective IDs and NPC placements. The new records contain the Guild prefab instance and consent panel.

Batch verification was performed using a licensed isolated Unity project. The final results are in the ignored Logs directory (phase6b-verify-final.log, phase6b-tests-final.log and phase6b-tests-final.xml). All tests passed on the first full run; the final run also passed after strengthening verification of input blocking and refusal. The headless tests verify behavior and configured controls. Rendered layout and visual accessibility at the two target resolutions remain owner manual acceptance checks.
## Manual acceptance checklist

- [ ] Open SampleScene and enter Play Mode; select System Knowledge and confirm empty queues.
- [ ] Locate the purple-hatted Guild Representative south of the western bench in the town square.
- [ ] Approach and press E; confirm readable consent and no default selected action.
- [ ] Select Not Now, then repeat visits with Escape and Close. Confirm no history or location is recorded.
- [ ] Confirm normal exploration and controls resume; inspect and accept an objective without sharing.
- [ ] Return to Guild, reopen and explicitly share. Confirm one contribution and only currently perceived available IDs.
- [ ] Move away and confirm the location snapshot remains unchanged.
- [ ] Return and share again; confirm history grows and System Queue IDs remain unique.
- [ ] Complete a known objective and verify utilisation excludes its ID.
- [ ] Decline another request and verify existing knowledge and rewards persist.
- [ ] Verify collection, delivery, combat, upgrades, health, movement and objective tracking.
- [ ] Check modal layout and buttons at 1920 × 1080 and 1280 × 720, and check the Console.
- [ ] Rerun Guild setup, confirm no duplicates or unexpected scene changes.

## Engineering evidence and deferred work

The consent interaction preserves player autonomy and owns transient choice state independently of knowledge state. Service encapsulation, stable instance IDs, provenance, defensive snapshots and data ownership remain in the Phase 6A model. The HUD and Guild view react to events from the existing interaction controller, which also governs modal input. Reusing the world interaction contract and Editor UI helpers reduces duplicated code and preserves prior gameplay conventions. Idempotent generation and regression checks support incremental development.

Recommendation generation, filtering, ranking, preferences, persistent consent, continuous location tracking, research telemetry and multiplayer are deferred. Manual rendered presentation checks remain part of owner acceptance.
