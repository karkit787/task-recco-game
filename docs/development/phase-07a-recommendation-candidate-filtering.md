# Phase 7A — Recommendation Candidate Filtering

## Status

**Completed.** Verified in Unity 6000.3.22f1. The project owner confirmed manual verification and approved committing and pushing Phase 7A to main on 23 December 2026.

## Goal and research model

The first recommendation stage derives eligible candidate snapshots from voluntarily acquired system knowledge.

`Q_system(t+1) = (Q_current(t) ∪ Q_sacrificed(t)) − Q_utilised(t)`

`C_p(t) = { o ∈ Q_system(t) | Available(o) ∧ CapabilityCompatible(p,o) ∧ NotAlreadyAcceptedBy(p,o) }`

Phase 6A continues to own knowledge, retention and utilisation. Phase 6B contributes nearby available observations only after consent. The candidate filtering query consumes the public SystemQueue snapshot exclusively.

## Architecture and data contract

| Component | Responsibility |
| --- | --- |
| SystemKnowledgeService.SystemQueue | Effective known records, deduplicated by stable instance ID and ordered with StringComparer.Ordinal. |
| RecommendationCandidateService.GetCandidates(PlayerActiveObjectives) | Validate the requested player and filter known records on demand. |
| WorldObjective.ResolveActiveById(scene, instanceId) | Resolve an exact active identity in the knowledge service's scene using the existing lifecycle-managed registry. |
| WorldObjective.IsAvailable | Authoritative runtime availability. |
| ObjectiveEligibilityEvaluator.Evaluate | Evaluate configured requirements using the player's current capabilities, exactly as PlayerActiveObjectives.TryAccept does. |
| PlayerActiveObjectives.IsAccepted | Per-player accepted membership by instance ID. |
| RecommendationCandidateResult | Defensive read-only collections of candidates and typed diagnostics. |

```text
Guild sharing -> SystemKnowledgeService.SystemQueue
                           |
                           v
               RecommendationCandidateService
                 |        |          |
             Known-ID  Eligibility  Accepted membership
                 |        |          |
            WorldObjective  PlayerCapabilities
                           |
                           v
              RecommendationCandidateResult -> Phase 7B
```

The service receives a specific PlayerActiveObjectives component, obtains PlayerCapabilities from the same player, and checks the active components and scene. It does not depend on a requesting player's perception or a global player reference. The scene service has an explicit serialized knowledge reference.

Candidates reuse the immutable ObjectiveKnowledgeRecord as a snapshot. Its getters expose InstanceId, DefinitionId, DisplayName, Type, Difficulty, CoinReward, ScoreReward, Location, CapabilityRequirements (a value struct), ObservedState, SourceId and Sequence. No world-object or mutable objective-instance reference is returned. Rewards, names and locations reflect authorized observations. Phase 7B can calculate distance from the given player position to the observed location.

## Filtering and state changes

The query iterates the already sorted SystemQueue. Its ordering is ordinal by instance ID, including separate instances with the same definition. Repeated observations replace the record for the same ID through the existing knowledge service.

The only world lookup is WorldObjective.ResolveActiveById for an already-known ID. It reuses the Phase 3 active registry, checks scene and active status, and fails closed if there are multiple active matches. Setup validates uniqueness across all configured objectives, including inactive ones. Disabled, destroyed and missing objectives cannot resolve. Completed active objectives fail IsAvailable. Completion and explicit cancellation are already removed from SystemQueue by Phase 6A.

The evaluator checks movement, combat, gathering and armour simultaneously using the existing AND semantics. Unsupported equipment and invalid negative levels fail eligibility. Equality and higher levels pass. If a known definition identity, type or capability requirement snapshot no longer matches the live definition, the record requires a fresh authorized observation before it can produce a candidate. This protects both acceptance consistency and authorized snapshot data.

Acceptance is checked against the requesting player's active list. Accepting does not change global knowledge. Sharing, capability purchases, acceptance, completion, disabling and explicit utilisation are reflected in the next query. No cache or event subscription is needed. Moving out of perception range leaves known records intact. Declining sharing contributes no records.

## Diagnostics and stale records

Every effective SystemQueue entry receives one primary typed RecommendationCandidateReason in this order:

1. InvalidKnowledgeRecord (malformed identity, source, observation or incompatible live definition).
2. MissingObjective (missing, disabled, destroyed or ambiguous active identity).
3. Unavailable (resolved but no longer available).
4. InsufficientCapability (including unsupported equipment or invalid requirements).
5. AlreadyAccepted.
6. Included.

Eligibility results include each required and current level when capability evaluation is reached. Utilised IDs have already been subtracted before filtering, so they are visible in the existing Utilised Queue Inspector rather than counted as excluded SystemQueue records. Queries leave all queues, contribution history, capabilities, rewards and objective instances unchanged. Stale entries can be explicitly invalidated later by the existing knowledge service if authoritative cancellation warrants it. There is no expiry rule.

## Editor tooling

Run **Tools > Recommendations > Set Up SampleScene Candidate Filtering** in Edit Mode. RecommendationCandidateSetup validates the existing knowledge, Guild and player dependencies and stable objective IDs, attaches one service to the System Knowledge GameObject and saves the scene. Existing valid references are preserved and configuration conflicts are reported.

The existing System Knowledge custom Inspector shows the current candidate count, excluded count, stable IDs, names, capability levels, requirements and reasons for each authorized requesting player in Play Mode. Inspection recomputes the report on demand as the Inspector repaints. The separately labelled Development share current perception button uses Phase 6A's existing authorized contribution path from the player's current position, without requiring a Guild visit. This action is in Editor-only code and preserves the perception radius.

Batch entry point: TaskReccoGame.Editor.RecommendationCandidateSetup.VerifySetup. It compares asset SHA-256 hashes across repeated setup and runs the earlier Guild and system knowledge verification chain.

## Automated tests

The prior 35 Play Mode tests remain in TrainingMarkerTests. Four focused tests were added.

- CandidatesRespectKnowledgeAndAcceptanceBoundaries checks unshared local knowledge, repeat contributions, perception separation, distinct instances sharing a definition, per-player acceptance, immutable results and completion.
- CandidatesUpdateImmediatelyAfterCapabilityPurchases checks Combat, Gathering and Movement requirements, live upgrades, stable ordering and consistency with gameplay acceptance.
- CandidatesExcludeStaleMissingAndUtilisedRecordsWithoutMutation checks disabled, reenabled and destroyed known objectives, explicit utilisation and preservation of knowledge on read.
- CandidatesValidateConfigurationAndCombinedRequirements checks stale requirement observations, combined Combat and Armour requirements, equal and above-required levels, invalid requirements and completion before a utilisation event.

The previous tests continue to cover Guild consent and sharing, queues, the shared eligibility evaluator, upgrades, collection, delivery, combat, perception, active tracking, reward integrity and the gameplay UI.

Run Window > General > Test Runner > PlayMode.

## Verification results

| Check | Result |
| --- | --- |
| Unity 6000.3.22f1 compilation | Passed |
| Full Play Mode suite | 39 passed, 0 failed, 0 skipped (35 regression, 4 new) |
| Initial setup and repeated setup | Passed |
| Earlier setup verifiers, including Guild and System Knowledge | Passed |
| SHA-256 hashes after repeated setup | 371 preserved |
| Asset metadata integrity | 204 valid GUIDs, no duplicates |
| Scene SHA-256 | 7E4FAF682D1AD108F6BFBA4055F9D514BF4725C04505E8553C09518905732768 |
| NPC/objective positions and IDs, Tiled sources, textures and prefabs | Preserved |

The scene diff adds one component reference to System Knowledge and one serialized RecommendationCandidateService record. All existing transforms and objective records are identical to the Phase 6B commit. The final batch logs are Logs/phase7a-setup-final.log, Logs/phase7a-tests-final.log and Logs/phase7a-tests-final.xml. The earlier full run also passed all 38 tests before the fourth focused test was added.

## Manual verification checklist

Project-owner manual verification confirmed on 23 December 2026.

- [x] Open SampleScene in Play Mode, select System Knowledge and confirm System Queue and candidates are empty.
- [x] Approach an objective without sharing. Confirm local visibility without candidate knowledge.
- [x] Inspect and accept an unshared objective. Verify the queue and candidates remain empty.
- [x] Approach an eligible objective and click Development share current perception in the System Knowledge Inspector. Verify known eligible IDs and requirement details.
- [x] Approach Clear Red Slimes and repeat the development share. Verify InsufficientCapability at Combat 1.
- [x] Earn coins and purchase Sword Level 2 at the Blacksmith. Verify the same ID becomes Included on the next Inspector refresh.
- [x] Accept a known objective through the existing interaction. Verify AlreadyAccepted, with the ID still in System Queue.
- [x] Complete a known objective. Verify the ID enters Utilised and disappears from candidates.
- [x] Move beyond perception range. Verify shared, available, compatible and unaccepted objectives remain candidates.
- [x] Visit the Guild and select Not Now. Verify no new candidate information appears.
- [x] Confirm counts, reasons and capabilities in diagnostics, and check the Console.
- [x] Exit Play Mode, run candidate setup twice and confirm no duplicate components or layout changes.

## Engineering evidence and Phase 7B integration

The service API isolates candidate filtering from knowledge acquisition and gameplay UI. Stable identity, immutable knowledge records, defensive result collections, constrained resolution, reuse of domain eligibility rules and per-player acceptance membership support deterministic, testable queries. The scene setup and hash verifier support repeatable configuration.

The active registry lookup is linear in the currently active world objectives for each known ID, appropriate for the current scene size. Stale observation locations and rewards remain snapshots until explicitly shared again. There is no background availability synchronisation or persistent knowledge. Phase 7B can consume the ordered Candidates collection and a player position to implement configurable utility ranking. Ranking, preferences, recommendation UI and acceptance remain deferred.
