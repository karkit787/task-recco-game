# Phase 6A — System knowledge foundation

## Objective and research relevance

Phase 6A establishes the information available to the recommendation system independently of player progression, exploration and ranking. The game idea's sections 9.2–9.4 describe the set equation and voluntary location-sharing decision.

```text
Q_system(t+1) = (Q_current(t) U Q_sacrificed(t)) - Q_utilised(t)
```

| Queue | Meaning |
| --- | --- |
| Current | Retained observations from previous knowledge cycles. Initially empty. |
| Sacrificed | Latest explicitly authorized observations since the last retention cycle, keyed by objective instance ID. |
| Utilised | Stable IDs of completed or explicitly invalidated objectives. |
| System | Usable union of Current and Sacrificed, excluding Utilised. |

ContributionHistory separately retains each successful sharing operation, including source provenance and location. This preserves repeated contributions without multiplying candidates. RetainContributions advances the cycle by storing the usable union in Current and clearing the pending Sacrificed set. History and utilisation remain for the session.

## Architecture and information boundary

```mermaid
flowchart LR
    W[World objectives] --> P[Player perception]
    P -->|Explicit authorized contribution| S[Sacrificed observations]
    W -->|Completion scene and ID| U[Utilised IDs]
    C[Current observations] --> Q[System queue]
    S --> Q
    U -->|Exclude IDs| Q
    Q -->|Retain cycle| C
    Q --> F[Future availability and eligibility filter]
```

PlayerPerception remains the local discovery authority. SystemKnowledgeService takes a configured PlayerPerception reference only during a deliberate TryContribute call. The source must be enabled, in the same scene, registered in the service configuration and have a unique nonblank stable source ID. The service reads the source's currently perceived available objectives, which rechecks range and availability. Callers cannot provide raw objective snapshots, arbitrary objective references or claimed source IDs. Missing, whitespace-padded and duplicate instance IDs in the observation batch are rejected. Configuration in SampleScene uses the stable source ID sample-player.

The authority for consent in Phase 6A is the trusted caller of TryContribute. The Editor-only test action explicitly grants that authorization. Phase 6B will supply the consent workflow. Without a call, no information or location is added. Refusal requires no state change and leaves existing knowledge intact.

## Record schema and queries

ObjectiveKnowledgeRecord captures the instance and definition IDs, display name, type, difficulty, coins, score, capability requirements, objective location, observed state, source ID and contribution sequence. All fields expose get-only properties. Requirements and positions are value types, strings are immutable, and no live gameplay object or definition asset is retained. KnowledgeContribution captures the separate player position, source, sequence and a defensively copied read-only record list. Movement after consent never updates previous snapshots.

Public read-only queries are CurrentQueue, SacrificedQueue, UtilisedQueue, SystemQueue and ContributionHistory. Each returns a fresh read-only collection; historical snapshots remain stable even as later queries change. Ordinal instance-ID order is deterministic. The newest authorized observation wins: pending Sacrificed records supersede retained Current records, and a newer contribution replaces a pending record with the same ID. Distinct instances sharing a definition remain distinct.

WorldObjective emits the existing successful completion lifecycle alongside an internal scene-and-ID notification after rewards are granted. The service subscribes for its scene lifetime and unsubscribes on destruction. Unknown completions store only the ID. Utilised membership is idempotent and takes precedence over every observation. TryMarkUnavailable explicitly invalidates a known ID for future authoritative cancellation. Acceptance, inspection, declining and perception changes do not utilise an objective.

Knowledge is observational. Future recommendation code should enumerate SystemQueue and separately resolve known IDs against authoritative availability and use ObjectiveEligibilityEvaluator for capability compatibility. The service does not enumerate WorldObjective.ActiveObjectives, accept objectives, evaluate capabilities or rank records.

Multiple configured sources may contribute to the same objective; provenance persists on each contribution and the current record identifies its latest source. Networking and cross-scene persistence are deferred.

## Editor setup and diagnostic workflow

Run Tools > Recommendations > Set Up SampleScene System Knowledge in Edit Mode. SystemKnowledgeSetup validates the existing objective IDs, perception, progression, capabilities and acceptance components, then creates a single System Knowledge host and assigns the existing player. Existing conflicting configuration is reported. No initial records are seeded. The setup relies on Undo, SerializedObject and EditorSceneManager to save configuration.

In Play Mode select System Knowledge in the Hierarchy. Its custom Inspector displays every queue's count and IDs, source/sequence metadata, and contribution history including player location snapshots. The view is read-only. Separate development test buttons authorize a sharing operation or retain contributions for the next cycle.

Batch setup entry point: TaskReccoGame.Editor.SystemKnowledgeSetup.VerifySetup. It repeats setup, invokes AdvancedObjectivesSetup.VerifySetup (which verifies earlier setup utilities and temporary placement changes), and compares SHA-256 hashes of Assets and TagManager.asset. Existing gameplay scene objects and map assets are not edited by the Phase 6A setup.

## Automated test coverage

Run Window > General > Test Runner > PlayMode, or Unity 6000.3.22f1 with -batchmode -nographics -projectPath <project> -runTests -testPlatform PlayMode -testResults <results.xml>.

Three focused scene tests extend TrainingMarkerTests:
- KnowledgeSharingAndUtilisation checks empty startup, local perception, refusal, acceptance, completion of unknown and known objectives, explicit contribution, retention, duplicate merge, stable location, stale observation exclusion and read-only snapshots.
- KnowledgeMergesAuthorizedObservers checks unregistered and invalid source IDs, multiple observers, freshest provenance, deterministic ordering, same-definition distinct instances and explicit invalidation.

- KnowledgeUnionsDistinctObservationsAndRejectsInvalidObjectiveIds checks disjoint Current and Sacrificed records, rejection of a malformed objective ID without a partial contribution, repeated completion attempts and exactly-once rewards.

All existing tests are retained.

## Verification results

| Check | Result |
| --- | --- |
| Unity 6000.3.22f1 compilation | Passed |
| Full Play Mode regression | 32 passed, 0 failed, 0 skipped (29 existing and 3 Phase 6A tests) |
| Initial and repeated setup, including previous setup utilities | Passed; 351 SHA-256 hashes preserved |
| Temporary manually adjusted placement checks | Passed through earlier setup verifiers |
| Scene migration | Only the new knowledge host and sample-player source ID were added |
| Asset identity | No duplicate GUIDs detected; all source project Assets files match the final tested isolated copy |
| SampleScene SHA-256 | B457499BCD58CD2655390E7C4C8BE1C97089C5C24BDD586141AAC5A9E056D08A |
| Existing art, Tiled assets and exported textures | No changes in the working tree |

The final Unity batch reports are in the ignored Logs directory: phase6a-verify-final.log, phase6a-tests-final.log and phase6a-tests-final.xml. The first sandboxed run could not connect to Unity Licensing Client; the licensed isolated retry completed the setup and tests. The initial import reported package tooling path warnings but setup and final Play Mode tests succeeded. Only the Editor-generated SampleScene and the requested scripts, metadata and documentation are retained in the working tree. Interactive manual acceptance remains pending.
## Manual acceptance checklist

- [ ] Open SampleScene, enter Play Mode and select System Knowledge. Confirm all queues are empty.
- [ ] Approach a marker, inspect and decline or accept it. Confirm no contribution or utilisation occurs.
- [ ] Complete an unshared objective. Confirm only its ID appears in Utilised.
- [ ] Approach another available objective and click Authorize sharing in the development Inspector.
- [ ] Confirm the objective appears in Sacrificed and System and the location appears in history.
- [ ] Share again. Confirm history grows while usable IDs remain unique.
- [ ] Click Retain contributions for next cycle. Confirm Current holds the usable records and pending Sacrificed is empty.
- [ ] Move away. Confirm knowledge persists and the recorded player location is unchanged.
- [ ] Complete a known objective, return and share again. Confirm it cannot re-enter System.
- [ ] Check ordinary collection, delivery, combat, merchants, tracking and rewards.

## Engineering principles and limitations

Information hiding and encapsulation restrict access to authorized observation snapshots. Defensive copying preserves historical data. The set merge follows the research equation deterministically with stable identities. Event-driven utilisation reuses the authoritative completion transition without exposing private objective details. Reusable query APIs separate information acquisition from selection. Editor automation and regression checks support repeatable scene configuration.

This phase is scene-session only. Future work includes player-facing consent, validated live candidate filtering, recommendation ranking, explanations and research logging.
