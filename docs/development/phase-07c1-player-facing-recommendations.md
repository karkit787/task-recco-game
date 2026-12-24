# Phase 7C-1 — Player-facing recommendations

## Objective and research context

Phase 6A owns immutable system knowledge and the Current, Sacrificed and Utilised queues. Phase 6B acquires information through explicit Guild consent. Phase 7A evaluates known objective eligibility and Phase 7B ranks eligible snapshots with the Balanced utility configuration. Phase 7C-1 exposes that pipeline as an optional gameplay service.

## Guild interaction and request lifecycle

Press E near the established Guild Representative to open the service menu. Share Information opens the existing consent panel. Request Recommendation explicitly starts a session. Sharing or declining closes the consent panel, allowing the player to approach the Guild service again. The Guild remains a world service.

GuildRecommendationController coordinates requests, immutable ranked results, session-local rejected and skipped IDs, and gameplay decisions. GuildRecommendationView presents the controller state on the Gameplay HUD. PlayerInteraction owns the active Guild page and closes the modal on Escape, defeat, invalid interaction or disable.

## Location authorization

The request uses the latest finite immutable KnowledgeContribution location belonging to the registered requesting PlayerPerception source. Guild interaction validation checks source registration and uniqueness. Historical consent permits reusing that exact historical location for this phase. Moving does not update it. The panel identifies the distance origin as the last shared location.

Without a valid contribution, the player sees an explanation and a route to explicit consent or Close. Requesting creates no contribution. Declining creates no authorization and does not revoke earlier snapshots. Persistent revocation and alternative experimental conditions belong to later phases. The game idea document supports voluntary sharing and player autonomy. The separate user-study content document was not present in the accessible workspace.

## Presentation and explanation

The card displays the ranked knowledge record's name, type, difficulty, Coins and Score, and the ranking breakdown's approximate straight-line distance in world units. Eligibility confirms the current capability requirements. Delivery endpoint descriptions are omitted because the knowledge record does not capture them.

RecommendationExplanationFormatter selects the largest weighted contribution in a deterministic order (distance, Coins, Score, suitability), describing that factor in plain language. Zero contributions yield a capability eligibility explanation. Developer diagnostics retain detailed numerical utility.

## Decisions and runtime validation

- Accept resolves the exact stable ID in the player's scene and queries Phase 7A again for the same immutable record. PlayerActiveObjectives.TryAccept owns acceptance, eligibility and duplicate membership. A valid acceptance closes the Guild and triggers the existing tracker and notification.
- Reject records the ID in the current session and advances. Next records a separate skipped ID and advances. Both preserve knowledge and gameplay state.
- Close clears all transient decision and ranking state. A later request may reconsider prior suggestions.
- Stale candidates trigger a notification and a bounded refresh of ranking under the original authorized context. Already visited IDs remain excluded. A failed acceptance cannot award rewards or mark utilisation.
- Empty results explain that no suitable recommendations are available. Exhausted sessions have their own message.

Remote acceptance is permitted for explicitly recommended known eligible objectives. Phase 4A.2 already delegates validation of acceptance source to its callers. Local interaction retains perception and range checks. The recommendation controller uses constrained stable-ID resolution, then normal acceptance. Rewards and utilisation still depend on actual completion. The player can accept remote tasks without gaining general remote interaction permission.

The existing active objective tracker supplies guidance after acceptance. The recommendation card presents the distance calculated from the authorized objective location snapshot. Temporary pre-acceptance arrows are deferred because the existing tracker is tied to active objective membership.

## Input coordination and autonomy

The menu, sharing and recommendation pages use the existing Guild modal state. Movement, attack and interaction blocking follow the existing PlayerInteraction.IsModalOpen checks. Repeated E is ignored while the Guild owns the modal. Session decisions are guarded against duplicate same-frame actions. Button subscriptions are removed on disable. Players may decline, close, explore, upgrade and complete objectives independently.

## Scene and Editor setup

Use Tools > Recommendations > Set Up SampleScene Guild Recommendations in Edit Mode. GuildRecommendationSetup validates the existing ranking, Guild and player components and builds two panels on the existing HUD using the Phase 4A.1 layout and button helpers. Existing references and valid layout are preserved on subsequent calls. The existing Guild sharing panel and EventSystem remain in place.

VerifySetup invokes the earlier ranking and Guild verifiers and compares asset hashes. The licensed Unity 6000.3.22f1 batch setup succeeded and preserved 396 asset hashes. A comparison of serialized scene object IDs before and after setup found 457 original objects, all retained, with only the HUD GameObject and RectTransform blocks changed. No duplicate asset GUIDs were found. Tiled assets and NPC transforms were preserved.

## Automated verification

The existing 42 Play Mode tests are retained. Three consent tests navigate the new menu before exercising their existing assertions. GuildRecommendationConsentAndSessionDecisions covers request authorization, sharing transition, session rejection, reconsideration, acceptance, duplicate button events and unchanged rewards/queues. GuildRecommendationUsesHistoricalLocationAndSkipsStaleCandidates covers historical distance, deterministic first presentation, skipping, stale availability, a fresh session and defeat.

The final Unity 6000.3.22f1 compilation and Play Mode run passed 44 tests, with zero failures or skips. The second setup verification again preserved 396 asset hashes, including SampleScene. The earlier nested verifiers passed. All new serialized component references resolved and no duplicate scene file IDs or asset GUIDs were detected. Reports are in the ignored Logs directory: phase7c1-verify-final2.log, phase7c1-tests-final.log and phase7c1-tests-final.xml.

## Manual acceptance checklist

- [ ] Start SampleScene and approach the Guild. E opens the menu. Repeated E does not reopen it.
- [ ] Share Information opens consent. Not Now creates no contribution.
- [ ] Request without a shared location shows the authorization message. Close resumes normal controls.
- [ ] Explicitly share near the Guild. Reopen and request; check the displayed card and distance against ranking diagnostics and the recorded snapshot.
- [ ] Reject and use Next as further recommendations permit; check queues, Coins, Score and active objectives.
- [ ] Close and request again; previously rejected suggestions can reappear.
- [ ] Accept and follow the tracker. Confirm rewards and utilisation only after normal completion.
- [ ] Upgrade capabilities; request again and compare eligibility.
- [ ] Confirm Escape, Close, defeat, repeated E and modal movement/attack blocking.
- [ ] Inspect rendered layouts at 1920 × 1080 and 1280 × 720 and check the Console.
- [ ] Run the Editor setup twice and verify placements.

If the Guild's local perception produces too few known objectives, use the existing development knowledge Inspector contribution action at a chosen location as an explicit controlled fixture; return to the Guild to request. Do not widen production perception or seed queues.

## Engineering principles and limitations

The controller reuses the ranking pipeline and candidate filtering. Immutable snapshots preserve authorization provenance, and stable identity preserves the information boundary. The existing gameplay lifecycle governs acceptance and completion. Session-local decision sets keep rejection and skipping distinct for later instrumentation.

Rendered resolution/accessibility checks require owner interactive verification. The session is temporary and the existing active tracker displays live objective destinations after acceptance. Location reuse is historical, and records can become stale until another explicit contribution. Phase 7C-2 can add preference/configuration selection and persistent consent controls at the request boundary. Research telemetry and study orchestration remain deferred.
