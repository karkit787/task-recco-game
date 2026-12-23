# Phase 7B — Utility scoring and deterministic ranking

## Status

Completed. The project owner confirmed manual testing and approved committing and pushing Phase 7B to main on 23 December 2026.

## Goal and research model

Phase 6A retains authorized objective information according to
`Q_system = (Q_current ∪ Q_sacrificed) − Q_utilised`.
Phase 6B supplies explicit Guild sharing. Phase 7A filters system knowledge by authoritative availability, capability compatibility and player-specific acceptance. Phase 7B ranks those eligible snapshots for decision support. Phase 7C will present recommendations and handle player decisions.

`C_p(t) = { o ∈ Q_system(t) | Available(o) ∧ CapabilityCompatible(p,o) ∧ NotAlreadyAcceptedBy(p,o) }`

`R_p = argmax U(p,o), o ∈ C_p(t)`

The game idea document supplied with the project describes this knowledge, eligibility and recommendation model. A standalone user-study document was not found in the accessible project files.

The utility is a weighted sum of four independent desirability scores:

```text
U = (wD × D + wC × C + wS × S + wP × P) / (wD + wC + wS + wP)
D = 1 − clamp(distance / referenceDistance, 0, 1)
C = clamp(snapshotCoinReward / referenceCoins, 0, 1)
S = clamp(snapshotScoreReward / referenceScore, 0, 1)
P = 1 / (1 + gapPenalty × abs(challengeTier − progressionTier))
```

Distances are Euclidean in the XY plane in Unity world units. Fixed reference values keep each objective's absolute score independent of other candidates. Coins enable purchasing upgrades and Score measures accumulated performance.

## Configuration and suitability

The Balanced configuration is a ScriptableObject in Assets/ScriptableObjects. Its provisional engineering defaults (not empirically validated research weights) are:

| Factor | Weight | Reference |
| --- | ---: | ---: |
| Distance | 0.35 | 30 world units |
| Coins | 0.25 | 60 Coins |
| Score reward | 0.25 | 100 Score |
| Suitability | 0.15 | Gap penalty 1 |

All weights must be finite and nonnegative with a positive total. References and gap penalty must be finite and positive. The algorithm divides each weight by the double-precision sum. Other configuration assets can represent future profiles.

The explicit challenge mapping is Easy = 1, Medium = 2, Hard = 3. This is a provisional ordered engineering scale. Progression is the mean of relevant capability levels clamped to the game's current 1–3 scale. Collection uses Gathering, delivery and exploration use Movement, combat and boss use Combat and Armour. Any additional positive snapshot capability requirements add their corresponding dimensions once. An interaction without requirements uses all four capabilities. Thus a level-1 gatherer scores 1, 0.5, and 1/3 for easy, medium and hard collection respectively; a level-3 gatherer scores 1/3, 0.5, and 1. Eligibility remains a distinct hard filter.

Example at default weights:

| | A (Easy, suitable) | B (Medium, tier 1) |
| --- | ---: | ---: |
| Distance | 6 | 15 |
| Coins | 15 | 60 |
| Score | 20 | 70 |
| D, C, S, P | 0.8, 0.25, 0.2, 1 | 0.5, 1, 0.7, 0.5 |
| Weighted D | 0.28 | 0.175 |
| Weighted C | 0.0625 | 0.25 |
| Weighted S | 0.05 | 0.175 |
| Weighted P | 0.15 | 0.075 |
| Utility | 0.5425 | 0.675 |

B ranks first because its reward contributions offset the distance and suitability difference. The fixed references, tier model and weights may be tuned through controlled engineering experiments. The separation of local and shared knowledge, explicit sharing and eligibility boundaries follow the research design.

## API and privacy

Call `RecommendationRankingService.Rank(PlayerActiveObjectives, RecommendationRankingContext)`. It obtains a fresh Phase 7A result, reads the requesting player's current capability levels and scores only that result's immutable snapshots. There is no public objective-list input. Invalid dependencies, config or missing context throw actionable exceptions. Valid empty candidates return an empty read-only result. Malformed records and unsupported types/difficulties are excluded by Phase 7A diagnostics.

Context factories are `FromPermittedCurrentPosition(Vector2)`, `FromAuthorizedSnapshot(KnowledgeContribution)` and, in the Editor only, `FromDevelopmentFixture(Vector2)`. Current-position permission must be established by the caller according to the study condition. Prior contributions contain a fixed player location and must match the requesting player's source ID. The caller remains responsible for whether reusing the snapshot is allowed. Invalid or absent positions fail; ranking reads no transform and creates no contributions. Phase 7C must establish the actual request authorization policy before calling the service.

The objective location, reward, difficulty, type and relevant requirements originate from the candidate snapshot. Information may become stale until shared again. Phase 7A still checks live availability and requirement compatibility. Ranking does not mutate objective rewards, progression, active objectives, knowledge queues, location snapshots or sharing history.

## Results and ordering

The result contains the request context, configuration name, candidate count and a read-only ranked list. Each entry exposes its immutable objective snapshot (ID, name and position included) and a breakdown containing actual distance, four normalized factors, four normalized-weight contributions and total utility. Calculations use double precision; totals equal the sum of contributions to within 1e-12 floating-point tolerance. Exact finite double comparisons order utilities descending, with exact ties ordered by StringComparer.Ordinal on instance IDs. The sort has no time or random input. Near-equal but different utilities retain their numeric order.

## Editor setup and diagnostics

Run **Tools → Recommendations → Set Up SampleScene Ranking** in Edit Mode. The utility validates Phase 7A dependencies through its existing setup, creates the Balanced asset if absent, attaches the ranking component to System Knowledge and assigns references. Existing valid configuration is retained; invalid existing configuration is reported. The batch verifier is `TaskReccoGame.Editor.RecommendationRankingSetup.VerifySetup`, which compares SHA-256 hashes across Assets and TagManager.asset and calls the previous setup verifiers.

In Play Mode select System Knowledge. Candidate diagnostics show Phase 7A inclusions and exclusions. Ranking diagnostics accept an explicitly labelled development fixture position and a request button for the authorized source. The report displays the last request, captured position, config name, count, ordered IDs and names, distances, normalized scores, weighted contributions, total and tie policy. Run another request after changing inputs. Opening the Inspector does not share information.

## Manual acceptance checklist

Project-owner manual testing completed on 23 December 2026.

- Start Play Mode. Rank an empty System Queue using an explicit development position.
- Use the existing development sharing action to share several perceived objectives, then inspect candidate inclusion/exclusion.
- Rank and verify ordering, score breakdowns and contribution totals.
- Change the fixture position nearer an objective and rerank. Its distance score should increase.
- Temporarily vary the Balanced weights, rerank, and restore the original values.
- Purchase capability upgrades normally and check newly eligible objectives and suitability.
- Accept and complete objectives normally; rerank and confirm their exclusion and Utilised handling.
- Decline Guild sharing and check that no new candidates appear.
- Compare Coins, Score, knowledge queues and contribution history before and after a query.
- Stop Play Mode, rerun the setup and check the scene and Console.

## Verification

Unity 6000.3.22f1 compiled successfully. The existing 39 Play Mode tests are preserved and three focused ranking tests were added:

- `RankingUsesAuthorizedSnapshotsAndPreservesState` covers empty and unknown candidates, duplicate and reordered contributions, position snapshots, distance normalization, weighted contributions, repeated ranking, acceptance, completion and read-only state.
- `RankingSuitabilityTracksRelevantProgressionAndUsesObservedRewards` covers easy/medium/hard suitability over Gathering levels 1–3, stale reward snapshots, fresh authorized observations, reward clamping and unchanged live reward values.
- `RankingValidatesRequestsAndUsesOrdinalTies` covers missing/non-finite positions, missing configuration, disabled capabilities, invalid weights/references, zero weight total, normalized weights, ordinal ties and predictable rank changes.

The earlier capability purchase and Guild refusal tests also assert ranking results directly. Both full batch runs passed; the final run includes the strengthened assertions.

| Check | Actual result |
| --- | --- |
| Unity compilation | Passed |
| Full Play Mode regression | 42 passed, 0 failed, 0 skipped (39 prior tests, 3 new) |
| Initial scene and asset creation | Passed |
| Repeated setup and earlier setup verifiers | 389 SHA-256 hashes preserved |
| Metadata integrity | 213 valid GUIDs, 0 duplicates; new scene/asset references resolve |
| Manual scene positions, objective IDs, Guild, merchants, combat, HUD | Existing serialized scene records preserved except for the added ranking component reference |
| Tiled sources and exported textures | Preserved |
| Interactive manual acceptance | Completed by project owner |

Final SampleScene SHA-256: `CF99EF31214D9A2FC0F51BCB4D05A6150CC4D4E021C7FABA4E08C6225464A2AB`.

Balanced asset SHA-256: `673C10432ABAC5B12304CF3AD2FE049287399617868C02EA8E0A6F1AC9DCEC06`.

The final batch reports are in the ignored Logs directory (`phase7b-tests-final.xml`, `phase7b-tests-final.log`, `phase7b-verify-final.log`). The first sandboxed Editor launch could not initialize its licensing connection; the retry with access to Unity's installed licensing service succeeded. The final setup and test processes both returned exit code 0.

## Engineering principles and limitations

Focused components separate knowledge management, eligibility, mathematical evaluation, ranking and Inspector presentation. Immutable snapshots and results preserve provenance and reproducibility. Data-driven normalization and weights support later controlled experiments. Ranking is synchronous, read-only and request-driven.

The suitability mapping and references are engineering defaults. Distances disregard obstacles and travel time. Phase 7C must enforce study-condition authorization, use the ranking service through its constrained API, and revalidate objective availability/eligibility when acting on a recommendation. Player-facing recommendation controls, preferences, research telemetry, persistent data and networking remain deferred.
