using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TaskReccoGame.Tests
{
    public sealed class TrainingMarkerTests
    {
        private Keyboard _keyboard;
        private GameObject _player;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;
        private InputSettings.EditorInputBehaviorInPlayMode _originalEditorInputBehavior;
        private bool _originalRunInBackground;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            // The batch-mode Test Runner has no focused Game view.
            _originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            var settings = InputSystem.settings;
            _originalBackgroundBehavior = settings.backgroundBehavior;
            _originalEditorInputBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("SampleScene");
            _player = GameObject.Find("Player");
            Assert.That(_player, Is.Not.Null);
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = _originalEditorInputBehavior;
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            Application.runInBackground = _originalRunInBackground;
        }

        [UnityTest]
        public IEnumerator CandidatesRespectKnowledgeAndAcceptanceBoundaries()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            string trainingId = Read<string>(training, "InstanceId");
            string squareId = Read<string>(square, "InstanceId");
            SetRadius(perception, 0.5f);
            yield return MoveTo(training.transform.position);
            Assert.That(Perceived(perception), Has.Member(training));
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(TryAccept(square), Is.True);
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(Read<IEnumerable>(knowledge, "SystemQueue"), Is.Empty);
            Share();
            Share();
            Assert.That(CandidateIds(), Is.EqualTo(new[] { trainingId }));
            var snapshot = CandidateReport();
            Assert.That(((IList)Property(snapshot, "Candidates")).IsReadOnly, Is.True);
            yield return MoveTo(square.transform.position);
            Assert.That(Perceived(perception), Has.No.Member(training));
            Share();
            Assert.That(CandidateIds(), Is.EqualTo(new[] { trainingId }));
            Assert.That(CandidateReason(squareId), Is.EqualTo("AlreadyAccepted"));
            Assert.That(Read<IEnumerable>(knowledge, "UtilisedQueue"), Is.Empty);
            var other = new GameObject("Other requesting player");
            try
            {
                other.AddComponent(_player.GetComponent("PlayerCapabilities").GetType());
                var otherActive = other.AddComponent(_player.GetComponent("PlayerActiveObjectives").GetType());
                var service = knowledge.GetComponent("RecommendationCandidateService");
                var otherResult = service.GetType().GetMethod("GetCandidates").Invoke(service, new object[] { otherActive });
                Assert.That(Records(otherResult, "Candidates").Select(r => (string)Property(r, "InstanceId")),
                    Is.EqualTo(new[] { squareId, trainingId }.OrderBy(id => id, StringComparer.Ordinal)));
            }
            finally { UnityEngine.Object.Destroy(other); }
            Assert.That(TryAccept(training), Is.True);
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(CandidateReason(trainingId), Is.EqualTo("AlreadyAccepted"));
            Assert.That(Read<IEnumerable>(knowledge, "SystemQueue").Cast<object>().Count(), Is.EqualTo(2));
            training.GetType().GetMethod("Interact").Invoke(training, new object[] { _player.GetComponent("PlayerProgression") });
            Assert.That(Read<IEnumerable>(knowledge, "UtilisedQueue"), Has.Member(trainingId));
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(Records(snapshot, "Candidates").Length, Is.EqualTo(1));

            void Share() => Assert.That(knowledge.GetType().GetMethod("TryContribute").Invoke(knowledge, new object[] { perception }), Is.True);
        }

        [UnityTest]
        public IEnumerator CandidatesUpdateImmediatelyAfterCapabilityPurchases()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var combat = Objective("ClearRedSlimes");
            var gathering = Objective("GatherCrystalShards");
            var movement = Objective("UrgentTownDelivery");
            var objectives = new[] { combat, gathering, movement };
            SetRadius(perception, 0.5f);
            foreach (var objective in objectives)
            {
                yield return MoveTo(objective.transform.position);
                Assert.That(knowledge.GetType().GetMethod("TryContribute").Invoke(knowledge, new object[] { perception }), Is.True);
                Assert.That(CandidateReason(Read<string>(objective, "InstanceId")), Is.EqualTo("InsufficientCapability"));
                Assert.That(TryAccept(objective), Is.False);
            }
            Assert.That(CandidateIds(), Is.Empty);
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(RankedIds(), Is.Empty);
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 70 });
            var upgrade = _player.GetComponent("PlayerUpgradeService");
            var purchase = upgrade.GetType().GetMethod("TryPurchase");
            var capabilityType = purchase.GetParameters()[0].ParameterType;
            foreach (string type in new[] { "Combat", "Gathering", "Movement" })
                Assert.That(purchase.Invoke(upgrade, new object[] { Enum.Parse(capabilityType, type), 1, null }), Is.True);
            var expected = objectives.Select(o => Read<string>(o, "InstanceId")).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.That(CandidateIds(), Is.EqualTo(expected));
            Assert.That(CandidateIds(), Is.EqualTo(expected));
            Assert.That(RankedIds(), Is.EquivalentTo(expected));
            Assert.That(Accepted(), Is.Empty);
            foreach (var objective in objectives)
                Assert.That(TryAccept(objective), Is.True);
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(RankedIds(), Is.Empty);
            Assert.That(Read<IEnumerable>(knowledge, "UtilisedQueue"), Is.Empty);
        }

        [UnityTest]
        public IEnumerator CandidatesExcludeStaleMissingAndUtilisedRecordsWithoutMutation()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            string trainingId = Read<string>(training, "InstanceId");
            string squareId = Read<string>(square, "InstanceId");
            SetRadius(perception, 0.5f);
            foreach (var objective in new[] { training, square })
            {
                yield return MoveTo(objective.transform.position);
                Assert.That(knowledge.GetType().GetMethod("TryContribute").Invoke(knowledge, new object[] { perception }), Is.True);
            }
            Assert.That(CandidateIds(), Is.EqualTo(new[] { squareId, trainingId }.OrderBy(id => id, StringComparer.Ordinal)));
            var before = Read<IEnumerable>(knowledge, "SystemQueue").Cast<object>().ToArray();
            ((Behaviour)training).enabled = false;
            Assert.That(CandidateReason(trainingId), Is.EqualTo("MissingObjective"));
            Assert.That(CandidateIds(), Is.EqualTo(new[] { squareId }));
            Assert.That(Read<IEnumerable>(knowledge, "SystemQueue"), Is.EqualTo(before));
            ((Behaviour)training).enabled = true;
            Assert.That(CandidateReason(trainingId), Is.EqualTo("Included"));
            Assert.That(knowledge.GetType().GetMethod("TryMarkUnavailable").Invoke(knowledge, new object[] { squareId }), Is.True);
            Assert.That(CandidateIds(), Is.EqualTo(new[] { trainingId }));
            UnityEngine.Object.Destroy(training.gameObject);
            yield return null;
            Assert.That(CandidateIds(), Is.Empty);
            Assert.That(CandidateReason(trainingId), Is.EqualTo("MissingObjective"));
            Assert.That(Read<IEnumerable>(knowledge, "UtilisedQueue"), Is.EqualTo(new[] { squareId }));
            Assert.That(Read<IEnumerable>(knowledge, "SystemQueue").Cast<object>().Count(), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CandidatesValidateConfigurationAndCombinedRequirements()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var objective = Objective("TrainingMarker");
            string id = Read<string>(objective, "InstanceId");
            SetRadius(perception, 0.5f);
            yield return MoveTo(objective.transform.position);
            Share();
            Assert.That(CandidateReason(id), Is.EqualTo("Included"));
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var definitionField = objective.GetType().GetField("_definition", flags);
            var original = (ScriptableObject)definitionField.GetValue(objective);
            var configured = UnityEngine.Object.Instantiate(original);
            try
            {
                var requirementField = configured.GetType().GetField("_capabilityRequirements", flags);
                var requirements = requirementField.GetValue(configured);
                void Require(string field, int level)
                {
                    requirements.GetType().GetField(field, flags).SetValue(requirements, level);
                    requirementField.SetValue(configured, requirements);
                }
                Require("_combatLevel", 2);
                Require("_armourLevel", 2);
                definitionField.SetValue(objective, configured);
                Assert.That(CandidateReason(id), Is.EqualTo("InvalidKnowledgeRecord"));
                Share();
                Assert.That(CandidateReason(id), Is.EqualTo("InsufficientCapability"));
                Assert.That(TryAccept(objective), Is.False);

                var progression = _player.GetComponent("PlayerProgression");
                progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 120 });
                var upgrade = _player.GetComponent("PlayerUpgradeService");
                var purchase = upgrade.GetType().GetMethod("TryPurchase");
                var capabilityType = purchase.GetParameters()[0].ParameterType;
                Assert.That(purchase.Invoke(upgrade, new object[] { Enum.Parse(capabilityType, "Combat"), 1, null }), Is.True);
                Assert.That(CandidateReason(id), Is.EqualTo("InsufficientCapability"));
                Assert.That(purchase.Invoke(upgrade, new object[] { Enum.Parse(capabilityType, "Armour"), 1, null }), Is.True);
                Assert.That(CandidateReason(id), Is.EqualTo("Included"));
                Assert.That(purchase.Invoke(upgrade, new object[] { Enum.Parse(capabilityType, "Combat"), 2, null }), Is.True);
                Assert.That(CandidateReason(id), Is.EqualTo("Included"));

                Require("_combatLevel", -1);
                Share();
                Assert.That(CandidateReason(id), Is.EqualTo("InsufficientCapability"));
                Assert.That(TryAccept(objective), Is.False);

                // Simulate authoritative completion before a knowledge lifecycle notification.
                var instance = objective.GetType().GetField("_instance", flags).GetValue(objective);
                Assert.That(instance.GetType().GetMethod("TryComplete").Invoke(instance, null), Is.True);
                Assert.That(CandidateReason(id), Is.EqualTo("Unavailable"));
                Assert.That(CandidateIds(), Is.Empty);
                Assert.That(Read<IEnumerable>(knowledge, "SystemQueue").Cast<object>().Count(), Is.EqualTo(1));
                Assert.That(Read<IEnumerable>(knowledge, "UtilisedQueue"), Is.Empty);
            }
            finally
            {
                definitionField.SetValue(objective, original);
                UnityEngine.Object.Destroy(configured);
            }

            void Share() => Assert.That(knowledge.GetType().GetMethod("TryContribute").Invoke(knowledge, new object[] { perception }), Is.True);
        }


        private object CandidateReport()
        {
            var service = GameObject.Find("System Knowledge").GetComponent("RecommendationCandidateService");
            Assert.That(service, Is.Not.Null);
            return service.GetType().GetMethod("GetCandidates").Invoke(service, new object[] { _player.GetComponent("PlayerActiveObjectives") });
        }

        private string[] RankedIds()
        {
            var service = GameObject.Find("System Knowledge").GetComponent("RecommendationRankingService");
            var rank = service.GetType().GetMethod("Rank");
            var context = rank.GetParameters()[1].ParameterType.GetMethod("FromPermittedCurrentPosition")
                .Invoke(null, new object[] { (Vector2)_player.transform.position });
            var report = rank.Invoke(service, new[] { _player.GetComponent("PlayerActiveObjectives"), context });
            Assert.That(((IList)Property(report, "Ranked")).IsReadOnly, Is.True);
            return Records(report, "Ranked").Select(item => (string)Property(item, "InstanceId")).ToArray();
        }

        [UnityTest]
        public IEnumerator RankingUsesAuthorizedSnapshotsAndPreservesState()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var progression = _player.GetComponent("PlayerProgression");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            var service = knowledge.GetComponent("RecommendationRankingService");
            Assert.That(service, Is.Not.Null);
            var rank = service.GetType().GetMethod("Rank");
            var contextType = rank.GetParameters()[1].ParameterType;
            var fixture = contextType.GetMethod("FromDevelopmentFixture");
            object Context(Vector2 position) => fixture.Invoke(null, new object[] { position });
            object[] Rank(object context) => Records(rank.Invoke(service,
                new[] { _player.GetComponent("PlayerActiveObjectives"), context }), "Ranked");
            void Share() => Assert.That(knowledge.GetType().GetMethod("TryContribute")
                .Invoke(knowledge, new object[] { perception }), Is.True);
            SetRadius(perception, 0.5f);
            yield return MoveTo(training.transform.position);
            var original = Context(training.transform.position);
            Assert.That(Rank(original), Is.Empty);
            Share();
            Share();
            var contribution = Records(knowledge, "ContributionHistory").Last();
            var snapshot = contextType.GetMethod("FromAuthorizedSnapshot").Invoke(null, new[] { contribution });
            var first = Rank(original).Single();
            var breakdown = Property(first, "Breakdown");
            Assert.That((double)Property(breakdown, "DistanceScore"), Is.EqualTo(1).Within(1e-6));
            Assert.That((double)Property(breakdown, "CoinScore"), Is.EqualTo(10d / 60).Within(1e-6));
            Assert.That((double)Property(breakdown, "ScoreRewardScore"), Is.EqualTo(0.2).Within(1e-6));
            Assert.That((double)Property(breakdown, "SuitabilityScore"), Is.EqualTo(1));
            double sum = new[] { "Distance", "Coin", "Score", "Suitability" }
                .Sum(factor => (double)Property(breakdown, factor + "WeightedContribution"));
            Assert.That((double)Property(breakdown, "DistanceWeightedContribution"), Is.EqualTo(0.35).Within(1e-7));
            Assert.That((double)Property(breakdown, "CoinWeightedContribution"), Is.EqualTo(0.25 * 10 / 60).Within(1e-7));
            Assert.That((double)Property(breakdown, "ScoreWeightedContribution"), Is.EqualTo(0.05).Within(1e-7));
            Assert.That((double)Property(breakdown, "SuitabilityWeightedContribution"), Is.EqualTo(0.15).Within(1e-7));
            Assert.That((double)Property(breakdown, "TotalUtility"), Is.EqualTo(sum).Within(1e-12));
            Assert.That(sum, Is.InRange(0d, 1d));
            Assert.That((double)Property(Property(Rank(Context((Vector2)training.transform.position + Vector2.right * 15)).Single(),
                "Breakdown"), "DistanceScore"), Is.EqualTo(0.5).Within(1e-6));
            Assert.That((double)Property(Property(Rank(Context((Vector2)training.transform.position + Vector2.right * 40)).Single(),
                "Breakdown"), "DistanceScore"), Is.Zero);
            yield return MoveTo(square.transform.position);
            Assert.That(Rank(snapshot).Single(), Is.Not.Null);
            Assert.That(Property(Property(Rank(snapshot).Single(), "Breakdown"), "Distance"),
                Is.EqualTo(Property(breakdown, "Distance")).Within(1e-5));
            Share();
            var before = Records(knowledge, "SystemQueue");
            var history = Records(knowledge, "ContributionHistory");
            int coins = Read<int>(progression, "Coins");
            int score = Read<int>(progression, "Score");
            var results = Rank(original);
            Assert.That(results.Length, Is.EqualTo(2));
            Assert.That(Property(results[0], "InstanceId"), Is.EqualTo(Read<string>(training, "InstanceId")));
            Assert.That(Rank(original).Select(item => Property(item, "InstanceId")),
                Is.EqualTo(results.Select(item => Property(item, "InstanceId"))));
            Assert.That(Records(knowledge, "SystemQueue"), Is.EqualTo(before));
            Assert.That(Records(knowledge, "ContributionHistory"), Is.EqualTo(history));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(coins));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(score));
            // Reobserve in the opposite order; the contribution sequence is irrelevant to utility.
            Share();
            yield return MoveTo(training.transform.position);
            Share();
            Assert.That(Rank(original).Select(item => Property(item, "InstanceId")),
                Is.EqualTo(results.Select(item => Property(item, "InstanceId"))));
            Assert.That(TryAccept(training), Is.True);
            Assert.That(Rank(original).Select(item => Property(item, "InstanceId")),
                Is.EqualTo(new[] { Read<string>(square, "InstanceId") }));
            training.GetType().GetMethod("Interact").Invoke(training, new object[] { progression });
            Assert.That(Rank(original).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RankingSuitabilityTracksRelevantProgressionAndUsesObservedRewards()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var objective = Objective("TrainingMarker");
            var service = knowledge.GetComponent("RecommendationRankingService");
            var rank = service.GetType().GetMethod("Rank");
            var fixture = rank.GetParameters()[1].ParameterType.GetMethod("FromDevelopmentFixture");
            object context = fixture.Invoke(null, new object[] { (Vector2)objective.transform.position });
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var definitionField = objective.GetType().GetField("_definition", flags);
            var original = (ScriptableObject)definitionField.GetValue(objective);
            var definition = UnityEngine.Object.Instantiate(original);
            var configuration = Property(service, "Configuration");
            var evaluator = service.GetType().Assembly.GetType("TaskReccoGame.Recommendations.RecommendationUtility")
                .GetMethod("Evaluate", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            SetRadius(perception, 0.5f);
            yield return MoveTo(objective.transform.position);
            definitionField.SetValue(objective, definition);
            try
            {
                void Set(string field, object value) => definition.GetType().GetField(field, flags).SetValue(definition, value);
                void EnumField(string field, string value) =>
                    Set(field, Enum.Parse(definition.GetType().GetField(field, flags).FieldType, value));
                object Share()
                {
                    Assert.That(knowledge.GetType().GetMethod("TryContribute")
                        .Invoke(knowledge, new object[] { perception }), Is.True);
                    return Records(knowledge, "SystemQueue").Single();
                }
                object Evaluate(object record, int gathering) => evaluator.Invoke(null, new object[]
                {
                    record, (Vector2)objective.transform.position, 1, 1, gathering, 1, configuration
                });
                EnumField("_type", "Collection");
                foreach (string difficulty in new[] { "Easy", "Medium", "Hard" })
                {
                    EnumField("_difficulty", difficulty);
                    var record = Share();
                    int matching = Array.IndexOf(new[] { "Easy", "Medium", "Hard" }, difficulty) + 1;
                    for (int level = 1; level <= 3; level++)
                    {
                        var suitability = (double)Property(Evaluate(record, level), "SuitabilityScore");
                        Assert.That(suitability, Is.EqualTo(1d / (1 + Math.Abs(matching - level))).Within(1e-12));
                        Assert.That(suitability, Is.InRange(0d, 1d));
                    }
                }
                Set("_coinReward", 30);
                Set("_scoreReward", 50);
                Share();
                Set("_coinReward", 90);
                Set("_scoreReward", 150);
                object Breakdown() => Property(Records(rank.Invoke(service,
                    new[] { _player.GetComponent("PlayerActiveObjectives"), context }), "Ranked").Single(), "Breakdown");
                Assert.That((double)Property(Breakdown(), "CoinScore"), Is.EqualTo(0.5));
                Assert.That((double)Property(Breakdown(), "ScoreRewardScore"), Is.EqualTo(0.5));
                Share();
                Assert.That((double)Property(Breakdown(), "CoinScore"), Is.EqualTo(1));
                Assert.That((double)Property(Breakdown(), "ScoreRewardScore"), Is.EqualTo(1));
                Assert.That(Property(definition, "CoinReward"), Is.EqualTo(90));
                Assert.That(Property(definition, "ScoreReward"), Is.EqualTo(150));
                Set("_coinReward", 0);
                Set("_scoreReward", 0);
                Share();
                Assert.That((double)Property(Breakdown(), "CoinScore"), Is.Zero);
                Assert.That((double)Property(Breakdown(), "ScoreRewardScore"), Is.Zero);
            }
            finally
            {
                definitionField.SetValue(objective, original);
                UnityEngine.Object.Destroy(definition);
            }
        }

        [UnityTest]
        public IEnumerator RankingValidatesRequestsAndUsesOrdinalTies()
        {
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var service = knowledge.GetComponent("RecommendationRankingService");
            var rank = service.GetType().GetMethod("Rank");
            var contextType = rank.GetParameters()[1].ParameterType;
            var fixture = contextType.GetMethod("FromDevelopmentFixture");
            object context = fixture.Invoke(null, new object[] { Vector2.zero });
            object[] args = { _player.GetComponent("PlayerActiveObjectives"), context };
            Assert.That(Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                fixture.Invoke(null, new object[] { new Vector2(float.NaN, 0) })).InnerException, Is.TypeOf<ArgumentException>());
            Assert.That(Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                rank.Invoke(service, new[] { args[0], null })).InnerException, Is.TypeOf<ArgumentNullException>());
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var configField = service.GetType().GetField("_config", flags);
            var saved = (ScriptableObject)configField.GetValue(service);
            var config = UnityEngine.Object.Instantiate(saved);
            configField.SetValue(service, config);
            try
            {
                void Set(string field, float value) => config.GetType().GetField(field, flags).SetValue(config, value);
                void Invalid() => Assert.That(Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                    rank.Invoke(service, args)).InnerException, Is.TypeOf<InvalidOperationException>());
                configField.SetValue(service, null);
                Invalid();
                configField.SetValue(service, config);
                var capabilities = (Behaviour)_player.GetComponent("PlayerCapabilities");
                capabilities.enabled = false;
                try { Invalid(); }
                finally { capabilities.enabled = true; }
                Set("_referenceDistance", 0); Invalid();
                Set("_referenceDistance", 30);
                Set("_referenceCoins", float.PositiveInfinity); Invalid();
                Set("_referenceCoins", 60);
                Set("_referenceScore", -1); Invalid();
                Set("_referenceScore", 100);
                Set("_suitabilityGapPenalty", float.NaN); Invalid();
                Set("_suitabilityGapPenalty", 1);
                Set("_coinWeight", float.NaN); Invalid();
                Set("_coinWeight", float.PositiveInfinity); Invalid();
                Set("_coinWeight", -1); Invalid();
                Set("_distanceWeight", 0);
                Set("_coinWeight", 0);
                Set("_scoreWeight", 0);
                Set("_suitabilityWeight", 0); Invalid();
                Set("_suitabilityWeight", 5);
                var objectives = new[] { Objective("TrainingMarker"), Objective("SquareMarker") };
                SetRadius(perception, 0.5f);
                foreach (var objective in objectives)
                {
                    yield return MoveTo(objective.transform.position);
                    Assert.That(knowledge.GetType().GetMethod("TryContribute")
                        .Invoke(knowledge, new object[] { perception }), Is.True);
                }
                var results = Records(rank.Invoke(service, args), "Ranked");
                Assert.That(results.Select(item => Property(item, "InstanceId")),
                    Is.EqualTo(objectives.Select(o => Read<string>(o, "InstanceId")).OrderBy(id => id, StringComparer.Ordinal)));
                foreach (var item in results)
                    Assert.That((double)Property(Property(item, "Breakdown"), "TotalUtility"), Is.EqualTo(1));
                Set("_suitabilityWeight", 0);
                Set("_distanceWeight", 10);
                args[1] = fixture.Invoke(null, new object[] { (Vector2)objectives[0].transform.position });
                Assert.That(Property(Records(rank.Invoke(service, args), "Ranked")[0], "InstanceId"),
                    Is.EqualTo(Read<string>(objectives[0], "InstanceId")));
            }
            finally
            {
                configField.SetValue(service, saved);
                UnityEngine.Object.Destroy(config);
            }
        }

        private static object Property(object target, string name) => target.GetType().GetProperty(name).GetValue(target);
        private static object[] Records(object result, string name) => ((IEnumerable)Property(result, name)).Cast<object>().ToArray();
        private string[] CandidateIds() => Records(CandidateReport(), "Candidates").Select(r => (string)Property(r, "InstanceId")).ToArray();
        private string CandidateReason(string id) => Property(Records(CandidateReport(), "Diagnostics")
            .Single(r => (string)Property(r, "InstanceId") == id), "Reason").ToString();

        [UnityTest]
        public IEnumerator GuildRecommendationConsentAndSessionDecisions()
        {
            var hud = GameObject.Find("Gameplay HUD");
            var menu = hud.transform.Find("Guild Menu Modal");
            var panel = hud.transform.Find("Guild Recommendation Modal");
            var controller = hud.GetComponent("GuildRecommendationController");
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var guild = GameObject.Find("Guild Representative");
            var position = (Vector2)guild.transform.position + Vector2.up * 0.55f;
            Button ButtonAt(Transform root, string name) => root.Find($"Panel/{name}").GetComponent<Button>();
            yield return MoveTo(position);
            yield return PressE();
            Assert.That(menu.gameObject.activeSelf, Is.True);
            ButtonAt(menu, "Request Recommendation").onClick.Invoke();
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(Read<bool>(controller, "NeedsSharing"), Is.True);
            Assert.That(Records(knowledge, "ContributionHistory"), Is.Empty);
            ButtonAt(panel, "Share Information").onClick.Invoke();
            var sharing = hud.transform.Find("Guild Sharing Modal");
            ButtonAt(sharing, "Share Information").onClick.Invoke();
            Assert.That(Records(knowledge, "ContributionHistory").Length, Is.EqualTo(1));
            var queue = Records(knowledge, "SystemQueue");
            yield return WaitForPerception();
            yield return PressE();
            ButtonAt(menu, "Request Recommendation").onClick.Invoke();
            var first = Property(controller, "Current");
            Assert.That(first, Is.Not.Null);
            string id = (string)Property(first, "InstanceId");
            Assert.That(Records(knowledge, "ContributionHistory").Length, Is.EqualTo(1));
            ButtonAt(panel, "Reject").onClick.Invoke();
            Assert.That(Accepted(), Is.Empty);
            Assert.That(Records(knowledge, "SystemQueue"), Is.EqualTo(queue));
            Assert.That(Records(knowledge, "UtilisedQueue"), Is.Empty);
            AssertRewards(0);
            var next = Property(controller, "Current");
            if (next != null) Assert.That(Property(next, "InstanceId"), Is.Not.EqualTo(id));
            ButtonAt(panel, "Close").onClick.Invoke();
            Assert.That(Property(controller, "Current"), Is.Null);
            yield return WaitForPerception();
            yield return PressE();
            ButtonAt(menu, "Request Recommendation").onClick.Invoke();
            Assert.That(Property(Property(controller, "Current"), "InstanceId"), Is.EqualTo(id));
            ButtonAt(panel, "Accept").onClick.Invoke();
            ButtonAt(panel, "Accept").onClick.Invoke();
            Assert.That(Accepted().Length, Is.EqualTo(1));
            Assert.That(Records(knowledge, "SystemQueue"), Is.EqualTo(queue));
            Assert.That(Records(knowledge, "UtilisedQueue"), Is.Empty);
            AssertRewards(0);
            Assert.That(panel.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator GuildRecommendationUsesHistoricalLocationAndSkipsStaleCandidates()
        {
            var hud = GameObject.Find("Gameplay HUD");
            var menu = hud.transform.Find("Guild Menu Modal");
            var panel = hud.transform.Find("Guild Recommendation Modal");
            var controller = hud.GetComponent("GuildRecommendationController");
            var knowledge = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var guild = GameObject.Find("Guild Representative");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            var position = (Vector2)guild.transform.position + Vector2.up * 0.55f;
            Button Choice(string name) => panel.Find($"Panel/{name}").GetComponent<Button>();
            void Share() => Assert.That(knowledge.GetType().GetMethod("TryContribute")
                .Invoke(knowledge, new object[] { perception }), Is.True);
            SetRadius(perception, 0.5f);
            yield return MoveTo(training.transform.position);
            Share();
            yield return MoveTo(square.transform.position);
            Share();
            var history = Records(knowledge, "ContributionHistory");
            var snapshot = history.Last();
            Vector2 sharedLocation = (Vector2)Property(snapshot, "PlayerLocation");
            var ranking = knowledge.GetComponent("RecommendationRankingService");
            var rank = ranking.GetType().GetMethod("Rank");
            var context = rank.GetParameters()[1].ParameterType.GetMethod("FromAuthorizedSnapshot")
                .Invoke(null, new[] { snapshot });
            var expected = Records(rank.Invoke(ranking, new[] { _player.GetComponent("PlayerActiveObjectives"), context }), "Ranked");
            Assert.That(expected.Length, Is.EqualTo(2));
            SetRadius(perception, 0.7f);
            yield return MoveTo(position);
            Assert.That(Vector2.Distance(sharedLocation, _player.transform.position), Is.GreaterThan(1f));
            yield return PressE();
            menu.Find("Panel/Request Recommendation").GetComponent<Button>().onClick.Invoke();
            var first = Property(controller, "Current");
            Assert.That(Property(first, "InstanceId"), Is.EqualTo(Property(expected[0], "InstanceId")));
            var objective = Property(first, "Objective");
            double distance = (double)Property(Property(first, "Breakdown"), "Distance");
            Assert.That(distance, Is.EqualTo(Vector2.Distance(sharedLocation, (Vector2)Property(objective, "Location"))).Within(1e-5));
            Assert.That(HudText(panel, "Panel/Details"), Does.Contain("last shared location"));
            Assert.That(Records(knowledge, "ContributionHistory"), Is.EqualTo(history));
            Assert.That(Choice("Next Recommendation").gameObject.activeSelf, Is.True);
            Choice("Next Recommendation").onClick.Invoke();
            var second = Property(controller, "Current");
            Assert.That(Property(second, "InstanceId"), Is.EqualTo(Property(expected[1], "InstanceId")));
            Assert.That(Accepted(), Is.Empty);
            Assert.That(Records(knowledge, "UtilisedQueue"), Is.Empty);
            yield return null;
            var stale = new[] { training, square }.Single(o => Read<string>(o, "InstanceId") == (string)Property(second, "InstanceId"));
            stale.gameObject.SetActive(false);
            Choice("Accept").onClick.Invoke();
            Assert.That(Property(controller, "Current"), Is.Null);
            Assert.That(Accepted(), Is.Empty);
            AssertRewards(0);
            Assert.That(Records(knowledge, "UtilisedQueue"), Is.Empty);
            Choice("Close").onClick.Invoke();
            yield return WaitForPerception();
            yield return PressE();
            menu.Find("Panel/Request Recommendation").GetComponent<Button>().onClick.Invoke();
            Assert.That(Property(Property(controller, "Current"), "InstanceId"), Is.EqualTo(Property(expected[0], "InstanceId")));
            var health = _player.GetComponent("PlayerHealth");
            Assert.That(health.GetType().GetMethod("TryDamage").Invoke(health, new object[] { 100, position + Vector2.left }), Is.True);
            Assert.That(panel.gameObject.activeSelf, Is.False);
            Assert.That(Property(controller, "Current"), Is.Null);
        }

        private static void OpenGuildSharing()
        {
            var menu = GameObject.Find("Gameplay HUD").transform.Find("Guild Menu Modal");
            if (menu.gameObject.activeSelf)
                menu.Find("Panel/Share Information").GetComponent<Button>().onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator GuildConsentDismissalAndModalInput()
        {
            var guild = GameObject.Find("Guild Representative");
            Assert.That(guild, Is.Not.Null);
            Assert.That(guild.GetComponent<SpriteRenderer>().enabled, Is.True);
            var interaction = _player.GetComponent("PlayerInteraction");
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var panel = GameObject.Find("Gameplay HUD").transform.Find("Guild Sharing Modal");
            var position = (Vector2)guild.transform.position + Vector2.up * 0.55f;
            object[] History() => Read<IEnumerable>(service, "ContributionHistory").Cast<object>().ToArray();
            Button Choice(string name) => panel.Find($"Panel/{name}").GetComponent<Button>();

            yield return MoveTo(position + Vector2.left * 3f);
            yield return PressE();
            OpenGuildSharing();
            Assert.That(panel.gameObject.activeSelf, Is.False);
            yield return MoveTo(position);
            Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Interaction Prompt/Text"), Is.EqualTo("E — Talk to Guild"));
            yield return PressE();
            OpenGuildSharing();
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(Read<bool>(interaction, "IsModalOpen"), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null);
            Assert.That(History(), Is.Empty);
            var marker = Objective("TrainingMarker");
            var merchant = GameObject.Find("Blacksmith").GetComponent("UpgradeMerchant");
            Vector3 markerPosition = marker.transform.position;
            Vector3 merchantPosition = merchant.transform.position;
            // Put both interaction types within range while the Guild owns the modal.
            try
            {
                marker.transform.position = position + Vector2.right * 0.45f;
                merchant.transform.position = position + Vector2.left * 0.45f;
                Physics2D.SyncTransforms();
                yield return PressE();
                OpenGuildSharing();
                Assert.That(Inspected(), Is.Null);
                Assert.That(Read<bool>(interaction, "UpgradesOpen"), Is.False);
                Assert.That(Read<bool>(interaction, "GuildOpen"), Is.True);
            }
            finally
            {
                marker.transform.position = markerPosition;
                merchant.transform.position = merchantPosition;
                Physics2D.SyncTransforms();
            }
            Assert.That(History(), Is.Empty);
            Vector2 beforeMovement = _player.transform.position;
            SetKeys(Key.W);
            yield return new WaitForSeconds(0.15f);
            SetKeys();
            yield return null;
            Assert.That(Vector2.Distance(_player.transform.position, beforeMovement), Is.LessThan(0.02f));
            int attacks = Read<int>(_player.GetComponent("PlayerCombat"), "AttackCount");
            yield return Swing();
            Assert.That(Read<int>(_player.GetComponent("PlayerCombat"), "AttackCount"), Is.EqualTo(attacks));
            Assert.That(Accepted(), Is.Empty);
            Assert.That(Read<bool>(interaction, "UpgradesOpen"), Is.False);
            Choice("Not Now").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(panel.gameObject.activeSelf, Is.False);
            Assert.That(Read<bool>(interaction, "IsModalOpen"), Is.False);
            Assert.That(History(), Is.Empty);
            Assert.That(RankedIds(), Is.Empty);
            Choice("Share Information").onClick.Invoke();
            Assert.That(History(), Is.Empty);
            yield return PressE();
            OpenGuildSharing();
            SetKeys(Key.Escape);
            yield return null;
            yield return null;
            SetKeys();
            yield return null;
            Assert.That(panel.gameObject.activeSelf, Is.False);
            Assert.That(History(), Is.Empty);
            yield return PressE();
            OpenGuildSharing();
            Choice("Close").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(panel.gameObject.activeSelf, Is.False);
            Assert.That(History(), Is.Empty);
            AssertRewards(0);
        }

        [UnityTest]
        public IEnumerator GuildSharingCapturesOnlyCurrentPerceptionAndPreservesHistory()
        {
            var guild = GameObject.Find("Guild Representative");
            var perception = _player.GetComponent("PlayerPerception");
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var panel = GameObject.Find("Gameplay HUD").transform.Find("Guild Sharing Modal");
            var position = (Vector2)guild.transform.position + Vector2.up * 0.55f;
            var training = Objective("TrainingMarker");
            var distant = Objective("ClearRedSlimes");
            object[] History() => Read<IEnumerable>(service, "ContributionHistory").Cast<object>().ToArray();
            object[] Records(object contribution) => ((IEnumerable)contribution.GetType().GetProperty("Records").GetValue(contribution)).Cast<object>().ToArray();
            string[] Ids(string queue) => Read<IEnumerable>(service, queue).Cast<object>()
                .Select(record => (string)record.GetType().GetProperty("InstanceId").GetValue(record)).ToArray();
            Vector2 Location(object contribution) => (Vector2)contribution.GetType().GetProperty("PlayerLocation").GetValue(contribution);
            Button Choice(string name) => panel.Find($"Panel/{name}").GetComponent<Button>();

            yield return MoveTo(position);
            yield return PressE();
            OpenGuildSharing();
            Assert.That(History(), Is.Empty);
            var expected = Perceived(perception, "PerceivedAvailableObjectives")
                .Select(o => Read<string>(o, "InstanceId")).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.That(expected, Has.Member(Read<string>(training, "InstanceId")));
            Assert.That(expected, Has.No.Member(Read<string>(distant, "InstanceId")));
            Vector2 location = _player.transform.position;
            Choice("Share Information").onClick.Invoke();
            Choice("Share Information").onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(1));
            Assert.That(Location(History()[0]), Is.EqualTo(location));
            Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Notification/Text"),
                Does.Contain("Information shared with the Adventurer's Guild"));
            Assert.That(Ids("SacrificedQueue"), Is.EqualTo(expected));
            Assert.That(Ids("SystemQueue"), Is.EqualTo(expected));
            Assert.That(Accepted(), Is.Empty);
            AssertRewards(0);
            yield return MoveTo(position + Vector2.right * 0.3f);
            yield return PressE();
            OpenGuildSharing();
            Assert.That(History().Length, Is.EqualTo(1));
            Choice("Share Information").onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(2));
            Assert.That(Location(History()[0]), Is.EqualTo(location));
            Assert.That(Location(History()[1]), Is.Not.EqualTo(location));
            Assert.That(Ids("SystemQueue"), Is.EqualTo(Ids("SystemQueue").Distinct()));
            service.GetType().GetMethod("RetainContributions").Invoke(service, null);
            Assert.That(Ids("CurrentQueue"), Is.EqualTo(Ids("SystemQueue")));
            Assert.That(Ids("SacrificedQueue"), Is.Empty);

            yield return MoveTo(training.transform.position);
            Assert.That(TryAccept(training), Is.True);
            training.GetType().GetMethod("Interact").Invoke(training, new object[] { _player.GetComponent("PlayerProgression") });
            string completedId = Read<string>(training, "InstanceId");
            Assert.That(Read<IEnumerable>(service, "UtilisedQueue"), Has.Member(completedId));
            Assert.That(Ids("SystemQueue"), Has.No.Member(completedId));
            yield return MoveTo(position);
            yield return PressE();
            OpenGuildSharing();
            var beforeDecline = Ids("SystemQueue");
            var utilisedBeforeDecline = Read<IEnumerable>(service, "UtilisedQueue").Cast<object>().ToArray();
            Choice("Not Now").onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(2));
            Assert.That(Ids("SystemQueue"), Is.EqualTo(beforeDecline));
            Assert.That(Read<IEnumerable>(service, "UtilisedQueue"), Is.EqualTo(utilisedBeforeDecline));
            Assert.That(Ids("SystemQueue"), Has.No.Member(completedId));
            yield return WaitForPerception();
            yield return PressE();
            OpenGuildSharing();
            Choice("Share Information").onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(3));
            Assert.That(Ids("SystemQueue"), Has.No.Member(completedId));
            Assert.That(Records(History()[2]).Select(record => record.GetType().GetProperty("InstanceId").GetValue(record)),
                Has.No.Member(completedId));
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator GuildEmptySharingFailureAndDefeat()
        {
            var guild = GameObject.Find("Guild Representative");
            var panel = GameObject.Find("Gameplay HUD").transform.Find("Guild Sharing Modal");
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var position = (Vector2)guild.transform.position + Vector2.up * 0.55f;
            var share = panel.Find("Panel/Share Information").GetComponent<Button>();
            object[] History() => Read<IEnumerable>(service, "ContributionHistory").Cast<object>().ToArray();
            SetRadius(perception, 0.7f);
            yield return MoveTo(position);
            Assert.That(Perceived(perception, "PerceivedAvailableObjectives"), Is.Empty);
            yield return PressE();
            OpenGuildSharing();
            share.onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(1));
            Assert.That((IEnumerable)History()[0].GetType().GetProperty("Records").GetValue(History()[0]), Is.Empty);
            Assert.That(Read<IEnumerable>(service, "SystemQueue"), Is.Empty);
            Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Notification/Text"),
                Does.Contain("Location shared"));
            yield return WaitForPerception();
            yield return PressE();
            OpenGuildSharing();
            var sourceField = perception.GetType().GetField("_knowledgeSourceId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var sourceId = sourceField.GetValue(perception);
            sourceField.SetValue(perception, "");
            try
            {
                share.onClick.Invoke();
                Assert.That(History().Length, Is.EqualTo(1));
                Assert.That(panel.gameObject.activeSelf, Is.False);
                Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Notification/Text"),
                    Does.Contain("could not be shared"));
            }
            finally { sourceField.SetValue(perception, sourceId); }

            yield return WaitForPerception();
            yield return PressE();
            OpenGuildSharing();
            Assert.That(panel.gameObject.activeSelf, Is.True);
            var health = _player.GetComponent("PlayerHealth");
            Assert.That(health.GetType().GetMethod("TryDamage").Invoke(health, new object[] { 100, position + Vector2.left }), Is.True);
            Assert.That(panel.gameObject.activeSelf, Is.False);
            share.onClick.Invoke();
            Assert.That(History().Length, Is.EqualTo(1));
            Assert.That(Read<bool>(health, "IsDefeated"), Is.True);
        }

        [UnityTest]
        public IEnumerator KnowledgeUnionsDistinctObservationsAndRejectsInvalidObjectiveIds()
        {
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            string trainingId = Read<string>(training, "InstanceId");
            string squareId = Read<string>(square, "InstanceId");
            var share = service.GetType().GetMethod("TryContribute");
            string[] Ids() => Read<IEnumerable>(service, "SystemQueue").Cast<object>().Select(record =>
                (string)record.GetType().GetProperty("InstanceId").GetValue(record)).ToArray();

            SetRadius(perception, 0.5f);
            yield return MoveTo(training.transform.position);
            var idField = training.GetType().GetField("_instanceId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            try
            {
                idField.SetValue(training, "");
                Assert.That(share.Invoke(service, new object[] { perception }), Is.False);
                Assert.That(Ids(), Is.Empty);
                Assert.That(Read<IEnumerable>(service, "ContributionHistory"), Is.Empty);
            }
            finally
            {
                idField.SetValue(training, trainingId);
            }

            Assert.That(share.Invoke(service, new object[] { perception }), Is.True);
            service.GetType().GetMethod("RetainContributions").Invoke(service, null);
            yield return MoveTo(square.transform.position);
            Assert.That(share.Invoke(service, new object[] { perception }), Is.True);
            Assert.That(Ids(), Is.EqualTo(new[] { squareId, trainingId }.OrderBy(id => id, StringComparer.Ordinal)));
            Assert.That(TryAccept(square), Is.True);
            var progression = _player.GetComponent("PlayerProgression");
            var interact = square.GetType().GetMethod("Interact");
            interact.Invoke(square, new object[] { progression });
            interact.Invoke(square, new object[] { progression });
            Assert.That(Read<IEnumerable>(service, "UtilisedQueue"), Is.EqualTo(new[] { squareId }));
            Assert.That(Ids(), Is.EqualTo(new[] { trainingId }));
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator KnowledgeSharingAndUtilisation()
        {
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            string trainingId = Read<string>(training, "InstanceId");
            string squareId = Read<string>(square, "InstanceId");
            object[] Queue(string name) => Read<IEnumerable>(service, name).Cast<object>().ToArray();
            string[] Ids(string name) => Queue(name).Select(record =>
                (string)record.GetType().GetProperty("InstanceId").GetValue(record)).ToArray();
            bool Share(Component source) => (bool)service.GetType().GetMethod("TryContribute").Invoke(service, new object[] { source });

            foreach (string name in new[] { "CurrentQueue", "SacrificedQueue", "UtilisedQueue", "SystemQueue", "ContributionHistory" })
                Assert.That(Queue(name), Is.Empty);
            SetRadius(perception, 0.5f);
            yield return MoveTo(training.transform.position);
            Assert.That(Perceived(perception), Has.Member(training));
            Assert.That(Queue("SystemQueue"), Is.Empty);
            Assert.That(Share(null), Is.False);
            yield return PressE();
            InspectionButton("Decline").onClick.Invoke();
            Assert.That(Queue("UtilisedQueue"), Is.Empty);
            Assert.That(Queue("ContributionHistory"), Is.Empty);
            Assert.That(TryAccept(training), Is.True);
            Assert.That(Queue("UtilisedQueue"), Is.Empty);
            training.GetType().GetMethod("Interact").Invoke(training, new object[] { _player.GetComponent("PlayerProgression") });
            Assert.That(Queue("UtilisedQueue"), Is.EqualTo(new[] { trainingId }));
            Assert.That(Queue("SystemQueue"), Is.Empty);
            Assert.That(Queue("ContributionHistory"), Is.Empty);

            yield return MoveTo(square.transform.position);
            Assert.That(Share(perception), Is.True);
            Assert.That(Ids("SystemQueue"), Is.EqualTo(new[] { squareId }));
            var first = Queue("ContributionHistory").Single();
            var location = first.GetType().GetProperty("PlayerLocation").GetValue(first);
            var snapshot = Read<IEnumerable>(service, "SystemQueue");
            Assert.That(((IList)snapshot).IsReadOnly, Is.True);
            service.GetType().GetMethod("RetainContributions").Invoke(service, null);
            Assert.That(Ids("CurrentQueue"), Is.EqualTo(new[] { squareId }));
            Assert.That(Queue("SacrificedQueue"), Is.Empty);
            Assert.That(Share(perception), Is.True);
            Assert.That(Ids("SystemQueue"), Is.EqualTo(new[] { squareId }));
            Assert.That(Queue("ContributionHistory").Length, Is.EqualTo(2));
            yield return MoveTo(training.transform.position);
            Assert.That(first.GetType().GetProperty("PlayerLocation").GetValue(first), Is.EqualTo(location));
            Assert.That(Share(perception), Is.True);
            Assert.That(Ids("SystemQueue"), Is.EqualTo(new[] { squareId }));
            Assert.That(TryAccept(square), Is.True);
            square.GetType().GetMethod("Interact").Invoke(square, new object[] { _player.GetComponent("PlayerProgression") });
            Assert.That(Queue("UtilisedQueue"), Is.EqualTo(new[] { squareId, trainingId }.OrderBy(id => id, StringComparer.Ordinal)));
            Assert.That(Queue("SystemQueue"), Is.Empty);
            Assert.That(Queue("CurrentQueue"), Is.Empty);
            Assert.That(Queue("SacrificedQueue"), Is.Empty);
            Assert.That(snapshot.Cast<object>().Count(), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator KnowledgeMergesAuthorizedObservers()
        {
            var service = GameObject.Find("System Knowledge").GetComponent("SystemKnowledgeService");
            var perception = _player.GetComponent("PlayerPerception");
            var extra = new GameObject("Test observer");
            var observer = extra.AddComponent(perception.GetType());
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var sourceField = perception.GetType().GetField("_knowledgeSourceId", flags);
            sourceField.SetValue(observer, "test-observer");
            var share = service.GetType().GetMethod("TryContribute");
            try
            {
                SetRadius(perception, 1000f);
                SetRadius(observer, 1000f);
                yield return WaitForPerception();
                Assert.That(share.Invoke(service, new object[] { observer }), Is.False);
                var sources = Array.CreateInstance(perception.GetType(), 2);
                sources.SetValue(perception, 0);
                sources.SetValue(observer, 1);
                service.GetType().GetField("_authorizedSources", flags).SetValue(service, sources);
                sourceField.SetValue(observer, "");
                Assert.That(share.Invoke(service, new object[] { observer }), Is.False);
                sourceField.SetValue(observer, "test-observer");
                Assert.That(share.Invoke(service, new object[] { perception }), Is.True);
                service.GetType().GetMethod("RetainContributions").Invoke(service, null);
                Assert.That(share.Invoke(service, new object[] { observer }), Is.True);
                var records = Read<IEnumerable>(service, "SystemQueue").Cast<object>().ToArray();
                var ids = records.Select(record => (string)record.GetType().GetProperty("InstanceId").GetValue(record)).ToArray();
                Assert.That(ids.Length, Is.GreaterThan(5));
                Assert.That(ids, Is.EqualTo(ids.Distinct().OrderBy(id => id, StringComparer.Ordinal)));
                Assert.That(records.All(record => (string)record.GetType().GetProperty("SourceId")
                    .GetValue(record) == "test-observer"), Is.True);
                Assert.That(records.Select(record => record.GetType().GetProperty("DefinitionId").GetValue(record))
                    .Distinct().Count(), Is.LessThan(records.Length));
                var unavailable = service.GetType().GetMethod("TryMarkUnavailable");
                Assert.That(unavailable.Invoke(service, new object[] { "" }), Is.False);
                Assert.That(unavailable.Invoke(service, new object[] { "unknown" }), Is.False);
                Assert.That(unavailable.Invoke(service, new object[] { ids[0] }), Is.True);
                Assert.That(unavailable.Invoke(service, new object[] { ids[0] }), Is.False);
                Assert.That(share.Invoke(service, new object[] { observer }), Is.True);
                Assert.That(Read<IEnumerable>(service, "SystemQueue").Cast<object>().Count(), Is.EqualTo(ids.Length - 1));
            }
            finally
            {
                UnityEngine.Object.Destroy(extra);
            }
        }

        [UnityTest]
        public IEnumerator EligibilityEvaluatorHandlesIndependentAndCombinedRequirements()
        {
            var capabilities = _player.GetComponent("PlayerCapabilities");
            var progression = _player.GetComponent("PlayerProgression");
            var service = _player.GetComponent("PlayerUpgradeService");
            var assembly = capabilities.GetType().Assembly;
            var requirementsType = assembly.GetType("TaskReccoGame.Objectives.ObjectiveCapabilityRequirements");
            var evaluator = assembly.GetType("TaskReccoGame.Objectives.ObjectiveEligibilityEvaluator");
            var evaluate = evaluator.GetMethod("Evaluate", new[] { capabilities.GetType(), requirementsType });
            var requirement = Activator.CreateInstance(requirementsType);
            bool Eligible() {
                var result = evaluate.Invoke(null, new[] { (object)capabilities, requirement });
                return (bool)result.GetType().GetProperty("IsEligible").GetValue(result);
            }
            void Require(string field, int level) =>
                requirementsType.GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(requirement, level);
            Assert.That(Eligible(), Is.True);
            Require("_combatLevel", -1);
            Assert.That(Eligible(), Is.False);
            Require("_combatLevel", 2);
            Require("_armourLevel", 2);
            Assert.That(Eligible(), Is.False);
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 120 });
            var purchase = service.GetType().GetMethod("TryPurchase");
            var capabilityType = purchase.GetParameters()[0].ParameterType;
            object combat = Enum.Parse(capabilityType, "Combat");
            object armour = Enum.Parse(capabilityType, "Armour");
            Assert.That(purchase.Invoke(service, new object[] { combat, 1, null }), Is.True);
            Assert.That(Eligible(), Is.False);
            Assert.That(purchase.Invoke(service, new object[] { armour, 1, null }), Is.True);
            Assert.That(Eligible(), Is.True);
            Assert.That(purchase.Invoke(service, new object[] { combat, 2, null }), Is.True);
            Assert.That(Eligible(), Is.True);
            Assert.That(Read<int>(progression, "Coins"), Is.Zero);
            Assert.That(Accepted(), Is.Empty);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AdvancedObjectivesRejectDirectAcceptanceUntilUpgraded()
        {
            var collection = Objective("GatherCrystalShards");
            var combat = Objective("ClearRedSlimes");
            var delivery = Objective("UrgentTownDelivery");
            var progression = _player.GetComponent("PlayerProgression");
            var service = _player.GetComponent("PlayerUpgradeService");
            var purchase = service.GetType().GetMethod("TryPurchase");
            var capabilityType = purchase.GetParameters()[0].ParameterType;
            foreach (var objective in new[] { collection, combat, delivery })
                Assert.That(TryAccept(objective), Is.False);
            var crystals = collection.GetComponentsInChildren<Component>()
                .Where(item => item != null && item.GetType().Name == "CollectibleResource").ToArray();
            var enemies = combat.GetComponentsInChildren<Component>()
                .Where(item => item != null && item.GetType().Name == "EnemyHealth").ToArray();
            var pickup = Read<Component>(delivery, "Pickup");
            var drop = Read<Component>(delivery, "DropOff");
            Assert.That(crystals.All(item => item.GetComponent<SpriteRenderer>().enabled), Is.True);
            Assert.That(enemies.All(item => item.GetComponent<SpriteRenderer>().enabled), Is.True);
            foreach (var target in crystals.Concat(enemies).Concat(new[] { collection, combat, delivery, drop }))
                Assert.That(Physics2D.OverlapCircleAll(target.transform.position, 0.3f, LayerMask.GetMask("Default"))
                    .Any(collider => !collider.isTrigger), Is.False, target.name);
            foreach (var enemy in enemies)
                Assert.That(enemy.GetType().GetMethod("TryDamage").Invoke(enemy, new object[] { progression, 100 }), Is.False);
            yield return MoveTo(crystals[0].transform.position);
            yield return PressE();
            Assert.That(Read<bool>(crystals[0], "IsCollected"), Is.False);
            yield return MoveTo(pickup.transform.position);
            yield return PressE();
            Assert.That(Read<object>(delivery, "DeliveryStage").ToString(), Is.EqualTo("AwaitingPickup"));
            InspectionButton("Decline").onClick.Invoke();
            yield return MoveTo(collection.transform.position);
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(collection));
            Assert.That(Perceived(_player.GetComponent("PlayerPerception")), Has.Member(collection));
            Assert.That(InspectionButton("Accept").interactable, Is.False);
            InspectionButton("Accept").onClick.Invoke();
            Assert.That(Accepted(), Is.Empty);
            InspectionButton("Decline").onClick.Invoke();
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 70 });
            foreach (string type in new[] { "Gathering", "Combat", "Movement" })
                Assert.That(purchase.Invoke(service, new object[] { Enum.Parse(capabilityType, type), 1, null }), Is.True);
            Assert.That(Accepted(), Is.Empty);
            yield return WaitForPerception();
            yield return InspectAndAccept(collection);
            Assert.That(TryAccept(collection), Is.False);
            foreach (var objective in new[] { combat, delivery })
            {
                Assert.That(TryAccept(objective), Is.True);
                Assert.That(TryAccept(objective), Is.False);
            }
            Assert.That(Accepted().Length, Is.EqualTo(3));
            Assert.That(crystals.Length, Is.EqualTo(4));
            Assert.That(crystals.Select(item => Read<string>(item, "ResourceId")).Distinct().Count(), Is.EqualTo(4));
            foreach (var crystal in crystals)
            {
                Assert.That(crystal.GetComponent<SpriteRenderer>().enabled, Is.True);
                yield return MoveTo(crystal.transform.position);
                yield return PressE();
                Assert.That(Read<bool>(crystal, "IsCollected"), Is.True);
            }
            Assert.That(Read<int>(collection, "CollectionProgress"), Is.EqualTo(4));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(45));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(70));
            Assert.That(TryAccept(collection), Is.False);
            Assert.That(enemies.Length, Is.EqualTo(3));
            foreach (var enemy in enemies)
            {
                Assert.That(Read<int>(enemy, "MaxHealth"), Is.EqualTo(5));
                var hit = enemy.GetType().GetMethod("TryDamage");
                for (int i = 0; i < 3; i++)
                    Assert.That(hit.Invoke(enemy, new object[] { progression, Read<int>(_player.GetComponent("PlayerCombat"), "EffectiveDamage") }), Is.True);
                Assert.That(hit.Invoke(enemy, new object[] { progression, Read<int>(_player.GetComponent("PlayerCombat"), "EffectiveDamage") }), Is.False);
            }
            Assert.That(Read<int>(combat, "DefeatProgress"), Is.EqualTo(3));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(100));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(160));
            yield return MoveTo(pickup.transform.position);
            yield return PressE();
            Assert.That(Read<Vector2>(delivery, "TrackingDestination"), Is.EqualTo((Vector2)drop.transform.position));
            yield return MoveTo(drop.transform.position);
            yield return PressE();
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(140));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(225));
            Assert.That(Accepted(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator UpgradePurchasesAreValidatedAndApplyStats()
        {
            var capabilities = _player.GetComponent("PlayerCapabilities");
            var service = _player.GetComponent("PlayerUpgradeService");
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(capabilities, Is.Not.Null);
            Assert.That(service, Is.Not.Null);
            var getLevel = capabilities.GetType().GetMethod("GetLevel");
            var purchase = service.GetType().GetMethod("TryPurchase");
            var type = getLevel.GetParameters()[0].ParameterType;
            object movement = System.Enum.Parse(type, "Movement");
            object combat = System.Enum.Parse(type, "Combat");
            object gathering = System.Enum.Parse(type, "Gathering");
            foreach (var category in new[] { movement, combat, gathering })
                Assert.That(getLevel.Invoke(capabilities, new[] { category }), Is.EqualTo(1));
            var meets = capabilities.GetType().GetMethod("MeetsRequirement");
            Assert.That(meets.Invoke(capabilities, new object[] { movement, 1 }), Is.True);
            Assert.That(meets.Invoke(capabilities, new object[] { gathering, 2 }), Is.False);
            int changes = 0;
            capabilities.GetType().GetEvent("Changed").AddEventHandler(capabilities, (Action)(() => changes++));
            Assert.That(Buy(System.Enum.ToObject(type, 99), 1), Is.False);
            Assert.That(Buy(movement, 1), Is.False);
            Assert.That(changes, Is.Zero);
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 210 });
            progression.GetType().GetMethod("AddScore").Invoke(progression, new object[] { 40 });
            var mover = _player.GetComponent("PlayerMovement");
            var fighter = _player.GetComponent("PlayerCombat");
            var speed = mover.GetType().GetProperty("EffectiveSpeed");
            var damage = fighter.GetType().GetProperty("EffectiveDamage");
            float baseline = (float)speed.GetValue(mover);
            Assert.That(Buy(movement, 1), Is.True);
            Assert.That(Coins(), Is.EqualTo(190));
            Assert.That((float)speed.GetValue(mover), Is.EqualTo(baseline * 1.15f).Within(0.001f));
            Assert.That(Buy(movement, 1), Is.False);
            Assert.That(Buy(movement, 2), Is.True);
            Assert.That((float)speed.GetValue(mover), Is.EqualTo(baseline * 1.30f).Within(0.001f));
            Assert.That(Buy(movement, 3), Is.False);
            Assert.That(damage.GetValue(fighter), Is.EqualTo(1));
            Assert.That(Buy(combat, 1), Is.True);
            Assert.That(damage.GetValue(fighter), Is.EqualTo(2));
            var objective = Objective("ClearForestSlimes");
            var enemies = objective.GetComponentsInChildren<Component>()
                .Where(component => component != null && component.GetType().Name == "EnemyHealth").ToArray();
            foreach (var enemy in enemies)
                SetPrivate(enemy.GetComponent("EnemyBehaviour"), "_detectionRadius", 0f);
            yield return MoveTo(objective.transform.position);
            yield return InspectAndAccept(objective);
            yield return Face(Key.D);
            yield return MoveTo((Vector2)enemies[0].transform.position + Vector2.left * 0.6f);
            yield return Swing();
            Assert.That(Read<int>(enemies[0], "CurrentHealth"), Is.EqualTo(1));
            Assert.That(Read<int>(objective, "DefeatProgress"), Is.Zero);
            Assert.That(Buy(combat, 2), Is.True);
            Assert.That(damage.GetValue(fighter), Is.EqualTo(3));
            yield return MoveTo((Vector2)enemies[1].transform.position + Vector2.left * 0.6f);
            yield return Swing();
            Assert.That(Read<int>(enemies[1], "CurrentHealth"), Is.Zero);
            Assert.That(Read<int>(objective, "DefeatProgress"), Is.EqualTo(1));
            yield return Swing();
            Assert.That(Read<int>(objective, "DefeatProgress"), Is.EqualTo(1));
            Assert.That(Buy(gathering, 1), Is.True);
            Assert.That(Buy(gathering, 2), Is.True);
            Assert.That(changes, Is.EqualTo(6));
            Assert.That(meets.Invoke(capabilities, new object[] { gathering, 3 }), Is.True);
            Assert.That(Coins(), Is.Zero);
            Assert.That(progression.GetType().GetProperty("Score").GetValue(progression), Is.EqualTo(40));
            yield return null;

            int Coins() => (int)progression.GetType().GetProperty("Coins").GetValue(progression);
            bool Buy(object category, int level) => (bool)purchase.Invoke(service, new object[] { category, level, null });
        }

        [UnityTest]
        public IEnumerator BlacksmithBootsUpgradeAndEscapeCloses()
        {
            var station = GameObject.Find("Blacksmith");
            Assert.That(station, Is.Not.Null);
            var interaction = _player.GetComponent("PlayerInteraction");
            var open = interaction.GetType().GetProperty("UpgradesOpen");
            yield return PressE();
            Assert.That(open.GetValue(interaction), Is.False);
            Assert.That(GameObject.Find("Travelling Merchant"), Is.Null);
            yield return MoveTo(new Vector2(-1.5f, 9.5f) + Vector2.right * 0.5f);
            yield return PressE();
            Assert.That(open.GetValue(interaction), Is.False, "The gate knight must not open a merchant interface.");
            yield return MoveTo((Vector2)station.transform.position + Vector2.right * 0.65f);
            Assert.That(Vector2.Distance(_player.transform.position, station.transform.position), Is.LessThan(0.8f));
            Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Interaction Prompt/Text"), Is.EqualTo("E - Talk to Blacksmith"));
            yield return PressE();
            Assert.That(open.GetValue(interaction), Is.True);
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(progression.GetType().GetProperty("Coins").GetValue(progression), Is.Zero);
            var panel = GameObject.Find("Gameplay HUD").transform.Find("Upgrade Modal/Panel");
            var buttons = panel.GetComponentsInChildren<Button>();
            Assert.That(buttons.Length, Is.EqualTo(4));
            Assert.That(HudText(panel, "Title"), Is.EqualTo("Blacksmith"));
            Assert.That(HudText(panel, "Gathering"), Does.Contain("Boots"));
            buttons[2].onClick.Invoke();
            Assert.That(HudText(panel, "Feedback"), Does.Contain("Insufficient Coins"));
            var combat = _player.GetComponent("PlayerCombat");
            int attacks = Read<int>(combat, "AttackCount");
            yield return Swing();
            Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(attacks));
            yield return PressE();
            Assert.That(open.GetValue(interaction), Is.True);
            var mover = _player.GetComponent("PlayerMovement");
            float baseSpeed = Read<float>(mover, "EffectiveSpeed");
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 60 });
            buttons[2].onClick.Invoke();
            Assert.That(HudText(panel, "Coins"), Is.EqualTo("Coins: 40"));
            Assert.That(Read<float>(mover, "EffectiveSpeed"), Is.EqualTo(baseSpeed * 1.15f).Within(0.001f));
            Assert.That(HudText(panel, "Gathering"), Does.Contain("Level 2 / 3"));
            buttons[2].onClick.Invoke();
            Assert.That(HudText(panel, "Coins"), Is.EqualTo("Coins: 0"));
            Assert.That(Read<float>(mover, "EffectiveSpeed"), Is.EqualTo(baseSpeed * 1.30f).Within(0.001f));
            Assert.That(HudText(panel, "Gathering"), Does.Contain("MAX LEVEL"));
            Assert.That(buttons[2].interactable, Is.False);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(open.GetValue(interaction), Is.False);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }
        [UnityTest]
        public IEnumerator MerchantsOfferOnlyTheirOwnUpgradesAndArmourPreservesMissingHealth()
        {
            Assert.That(GameObject.Find("Adventurer Upgrade Station"), Is.Null);
            foreach (string name in new[] { "Blacksmith", "Herbalist" })
            {
                var npc = GameObject.Find(name);
                Assert.That(npc, Is.Not.Null);
                Assert.That(npc.transform.parent.name, Is.EqualTo("npcs"));
                Assert.That(npc.GetComponent<SpriteRenderer>(), Is.Null);
                var hits = Physics2D.OverlapCircleAll(npc.transform.position, 0.2f);
                Assert.That(hits.Any(hit => !hit.isTrigger && !hit.transform.IsChildOf(npc.transform)), Is.False,
                    $"{name} overlaps a blocking collider.");
            }
            var interaction = _player.GetComponent("PlayerInteraction");
            var service = _player.GetComponent("PlayerUpgradeService");
            var capabilities = _player.GetComponent("PlayerCapabilities");
            var progression = _player.GetComponent("PlayerProgression");
            var health = _player.GetComponent("PlayerHealth");
            var combat = _player.GetComponent("PlayerCombat");
            var getLevel = capabilities.GetType().GetMethod("GetLevel");
            var category = getLevel.GetParameters()[0].ParameterType;
            object armour = Enum.Parse(category, "Armour");
            object movement = Enum.Parse(category, "Movement");
            object sword = Enum.Parse(category, "Combat");
            object gathering = Enum.Parse(category, "Gathering");
            var purchase = service.GetType().GetMethod("TryPurchaseFromMerchant");
            Assert.That(getLevel.Invoke(capabilities, new[] { armour }), Is.EqualTo(1));
            Assert.That(Read<int>(health, "MaxHealth"), Is.EqualTo(5));
            Assert.That(health.GetType().GetMethod("TryDamage").Invoke(health, new object[] { 2, (Vector2)_player.transform.position + Vector2.right }), Is.True);
            yield return new WaitForSeconds(0.8f);
            progression.GetType().GetMethod("AddCoins").Invoke(progression, new object[] { 210 });
            progression.GetType().GetMethod("AddScore").Invoke(progression, new object[] { 40 });
            var panel = GameObject.Find("Gameplay HUD").transform.Find("Upgrade Modal/Panel");

            var blacksmith = GameObject.Find("Blacksmith");
            Assert.That(blacksmith, Is.Not.Null);
            yield return MoveTo((Vector2)blacksmith.transform.position + Vector2.right * 0.65f);
            yield return PressE();
            Assert.That(Read<bool>(interaction, "UpgradesOpen"), Is.True);
            Assert.That(HudText(panel, "Title"), Is.EqualTo("Blacksmith"));
            Assert.That(HudText(panel, "Movement"), Does.Contain("Sword"));
            Assert.That(HudText(panel, "Combat"), Does.Contain("Armour"));
            var buttons = panel.GetComponentsInChildren<Button>();
            Assert.That(buttons.Length, Is.EqualTo(4));
            Assert.That(HudText(panel, "Gathering"), Does.Contain("Boots"));
            var merchant = blacksmith.GetComponent("UpgradeMerchant");
            Assert.That(purchase.Invoke(service, new[] { (object)merchant, gathering, 1, null }), Is.False);
            buttons[1].onClick.Invoke();
            Assert.That(Read<int>(health, "MaxHealth"), Is.EqualTo(6));
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(4));
            Assert.That(Read<int>(combat, "EffectiveDamage"), Is.EqualTo(1));
            Assert.That(getLevel.Invoke(capabilities, new[] { sword }), Is.EqualTo(1));
            Assert.That(purchase.Invoke(service, new[] { (object)merchant, armour, 1, null }), Is.False);
            buttons[1].onClick.Invoke();
            Assert.That(Read<int>(health, "MaxHealth"), Is.EqualTo(7));
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(5));
            Assert.That(buttons[1].interactable, Is.False);
            buttons[0].onClick.Invoke();
            Assert.That(Read<int>(combat, "EffectiveDamage"), Is.EqualTo(2));
            Assert.That(Read<int>(health, "MaxHealth"), Is.EqualTo(7));
            buttons[3].onClick.Invoke();
            Assert.That(Read<bool>(interaction, "UpgradesOpen"), Is.False);
            yield return null;

            var herbalist = GameObject.Find("Herbalist");
            Assert.That(herbalist, Is.Not.Null);
            yield return MoveTo((Vector2)herbalist.transform.position + Vector2.right * 0.65f);
            yield return PressE();
            Assert.That(Read<bool>(interaction, "UpgradesOpen"), Is.True);
            Assert.That(HudText(panel, "Title"), Is.EqualTo("Herbalist"));
            Assert.That(HudText(panel, "Movement"), Does.Contain("Gathering Tools"));
            Assert.That(panel.GetComponentsInChildren<Button>().Length, Is.EqualTo(2));
            int coins = Read<int>(progression, "Coins");
            buttons[1].onClick.Invoke();
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(coins));
            Assert.That(purchase.Invoke(service, new[] { (object)merchant, armour, 3, null }), Is.False);
            Assert.That(purchase.Invoke(service, new[] { (object)herbalist.GetComponent("UpgradeMerchant"), movement, 1, null }), Is.False);
            panel.GetComponentsInChildren<Button>()[0].onClick.Invoke();
            Assert.That(getLevel.Invoke(capabilities, new[] { gathering }), Is.EqualTo(2));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(70));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(40));
        }
        [UnityTest]
        public IEnumerator ECompletesTheMarkerOnceAndLeavingRangePreservesCompletion()
        {
            var marker = GameObject.Find("Objectives/TrainingMarker");
            Assert.That(marker, Is.Not.Null);
            var renderer = marker.GetComponent<SpriteRenderer>();
            var objective = marker.GetComponent("WorldObjective");
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(renderer, Is.Not.Null);
            Assert.That(objective, Is.Not.Null);
            Assert.That(progression, Is.Not.Null);

            Color initialColor = renderer.color;
            float nearX = marker.transform.position.x - 0.65f;
            float farX = marker.transform.position.x - 1.5f;

            Assert.That(_player.transform.position.x, Is.LessThan(farX));
            yield return PressE();
            AssertOutcome("Available", 0, 0, initialColor);

            yield return WalkUntil(Key.D, () => _player.transform.position.x >= nearX);
            AssertOutcome("Available", 0, 0, initialColor);

            yield return InspectAndAccept(objective);
            AssertOutcome("Available", 0, 0, initialColor);
            yield return PressE();
            AssertOutcome("Completed", 10, 20, Color.gray);
            Assert.That(renderer.color, Is.Not.EqualTo(initialColor));

            yield return PressE();
            AssertOutcome("Completed", 10, 20, Color.gray);

            yield return WalkUntil(Key.A, () => _player.transform.position.x <= farX);
            AssertOutcome("Completed", 10, 20, Color.gray);
            yield return WalkUntil(Key.D, () => _player.transform.position.x >= nearX);
            yield return PressE();
            AssertOutcome("Completed", 10, 20, Color.gray);

            void AssertOutcome(string state, int coins, int score, Color color)
            {
                // Gameplay scripts live in Assembly-CSharp, which test asmdefs cannot reference.
                Assert.That(objective.GetType().GetProperty("State").GetValue(objective).ToString(), Is.EqualTo(state));
                Assert.That(progression.GetType().GetProperty("Coins").GetValue(progression), Is.EqualTo(coins));
                Assert.That(progression.GetType().GetProperty("Score").GetValue(progression), Is.EqualTo(score));
                Assert.That(renderer.color, Is.EqualTo(color));
            }
        }

        [UnityTest]
        public IEnumerator PlayerWalksAndAnimatesAgainstRiverCollision()
        {
            var riverObject = GameObject.Find("Environment/BaseMap/floor/river");
            Assert.That(riverObject, Is.Not.Null);
            var river = riverObject.GetComponent<BoxCollider2D>();
            var body = _player.GetComponent<Rigidbody2D>();
            var collider = _player.GetComponent<Collider2D>();
            var animator = _player.GetComponent<Animator>();
            float bankY = river.bounds.max.y;

            body.position += new Vector2(river.bounds.center.x - collider.bounds.center.x,
                bankY + 0.4f - collider.bounds.min.y);
            yield return new WaitForFixedUpdate();
            float startY = body.position.y;

            SetKeys(Key.S);
            yield return new WaitForSeconds(0.5f);
            Assert.That(body.position.y, Is.LessThan(startY - 0.25f));
            Assert.That(collider.bounds.min.y, Is.EqualTo(bankY).Within(0.05f));
            Assert.That(animator.GetFloat("MoveY"), Is.EqualTo(-1f));
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"), Is.True);

            SetKeys();
            yield return new WaitForSeconds(0.25f);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            Assert.That(animator.GetFloat("MoveY"), Is.EqualTo(-1f));
            Vector3 cameraPosition = UnityEngine.Camera.main.transform.position;
            Assert.That(cameraPosition.x, Is.EqualTo(_player.transform.position.x).Within(0.01f));
            Assert.That(cameraPosition.y, Is.EqualTo(_player.transform.position.y).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator PerceptionTracksRangeRadiusAndObjectiveLifecycle()
        {
            var perception = _player.GetComponent("PlayerPerception");
            Assert.That(perception, Is.Not.Null);
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            var meadow = Objective("EastMeadowMarker");
            var west = Objective("WestLaneMarker");
            var south = Objective("SouthBridgeMarker");
            var objectives = new[] { training, square, meadow, west, south };

            Assert.That(objectives.Select(objective => Read<string>(objective, "InstanceId")).Distinct().Count(),
                Is.EqualTo(5));
            Assert.That(objectives.Select(objective => Read<ScriptableObject>(objective, "Definition")).Distinct().Count(),
                Is.EqualTo(1));
            var delivery = Objective("DeliverMerchantParcel");
            CollectionAssert.AreEquivalent(new[] { training, square, meadow, delivery, Objective("UrgentTownDelivery") }, Perceived(perception));
            foreach (var objective in objectives)
            {
                Assert.That(objective.GetComponent<SpriteRenderer>().enabled,
                    Is.EqualTo(Perceived(perception).Contains(objective)), objective.name);
                Assert.That(Read<bool>(objective, "IsAvailable"), Is.True);
            }
            AssertRewards(0);

            yield return MoveTo(west.transform.position);
            Assert.That(Perceived(perception), Has.Member(west));
            Assert.That(Perceived(perception), Has.No.Member(training));
            Assert.That(west.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);

            yield return MoveTo(Vector2.zero);
            Assert.That(Perceived(perception), Has.Member(training));
            Assert.That(Perceived(perception), Has.No.Member(west));
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(west.GetComponent<SpriteRenderer>().enabled, Is.False);

            SetRadius(perception, 15f);
            yield return WaitForPerception();
            CollectionAssert.AreEquivalent(objectives.Append(delivery).Append(Objective("UrgentTownDelivery")), Perceived(perception));

            var observer = new GameObject("Independent Perception");
            observer.transform.position = south.transform.position;
            var secondPerception = observer.AddComponent(perception.GetType());
            SetRadius(secondPerception, 1f);
            yield return WaitForPerception();
            CollectionAssert.AreEquivalent(new[] { south }, Perceived(secondPerception));
            CollectionAssert.AreEquivalent(objectives.Append(delivery).Append(Objective("UrgentTownDelivery")), Perceived(perception));
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.True);
            UnityEngine.Object.Destroy(observer);

            ((Behaviour)west).enabled = false;
            yield return WaitForPerception();
            Assert.That(Perceived(perception), Has.No.Member(west));
            Assert.That(west.GetComponent<SpriteRenderer>().enabled, Is.False);
            ((Behaviour)west).enabled = true;
            yield return WaitForPerception();
            Assert.That(Perceived(perception), Has.Member(west));
            Assert.That(west.GetComponent<SpriteRenderer>().enabled, Is.True);
            UnityEngine.Object.Destroy(west.gameObject);
            yield return WaitForPerception();
            CollectionAssert.AreEquivalent(new[] { training, square, meadow, south, delivery, Objective("UrgentTownDelivery") }, Perceived(perception));
            AssertRewards(0);

            SetRadius(perception, 10f);
            yield return WaitForPerception();
            Assert.That(south.GetComponent<SpriteRenderer>().enabled, Is.False);
            // The world lifecycle can complete a hidden objective independently of player input.
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(TryAccept(south), Is.True);
            south.GetType().GetMethod("Interact").Invoke(south, new object[] { progression });
            Assert.That(Read<object>(south, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(south.GetComponent<SpriteRenderer>().enabled, Is.False);
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator InteractionRequiresBothRangesAndCompletesNearestAvailableOnly()
        {
            var perception = _player.GetComponent("PlayerPerception");
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            Assert.That(TryAccept(training), Is.True);
            Assert.That(TryAccept(square), Is.True);
            Assert.That(Perceived(perception), Has.Member(training));
            yield return PressE();
            AssertRewards(0);
            Assert.That(Inspected(), Is.Null);

            // A trigger can overlap the query while its objective centre remains out of range.
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.9f);
            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(0);
            Assert.That(Inspected(), Is.Null);

            SetRadius(perception, 0.25f);
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.5f);
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.False);
            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(0);
            Assert.That(Inspected(), Is.Null);

            SetRadius(perception, 10f);
            var extraCollider = new GameObject("Additional Square Trigger");
            extraCollider.transform.SetParent(square.transform, false);
            extraCollider.layer = square.gameObject.layer;
            extraCollider.AddComponent<CircleCollider2D>().isTrigger = true;
            yield return MoveTo((Vector2)square.transform.position + Vector2.left * 0.6f);

            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            Assert.That(Read<object>(square, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(Perceived(perception), Has.Member(square));
            Assert.That(Perceived(perception, "PerceivedAvailableObjectives"), Has.No.Member(square));
            AssertRewards(1);

            yield return PressE();
            Assert.That(Read<object>(training, "State").ToString(), Is.EqualTo("Completed"));
            AssertRewards(2);
            yield return PressE();
            AssertRewards(2);

            yield return MoveTo(new Vector2(-12f, -6f));
            Assert.That(Perceived(perception), Has.No.Member(square));
            Assert.That(square.GetComponent<SpriteRenderer>().enabled, Is.False);
            yield return MoveTo(square.transform.position);
            Assert.That(square.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(square.GetComponent<SpriteRenderer>().color, Is.EqualTo(Color.gray));
            Assert.That(Read<object>(square, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(Perceived(perception, "PerceivedAvailableObjectives"), Has.No.Member(square));

            foreach (string name in new[] { "EastMeadowMarker", "WestLaneMarker", "SouthBridgeMarker" })
            {
                var objective = Objective(name);
                Assert.That(Read<bool>(objective, "IsAvailable"), Is.True);
                yield return MoveTo(objective.transform.position);
                yield return InspectAndAccept(objective);
                yield return PressE();
                Assert.That(Read<object>(objective, "State").ToString(), Is.EqualTo("Completed"));
            }
            AssertRewards(5);
        }

        [UnityTest]
        public IEnumerator EqualDistanceUsesOrdinalInstanceId()
        {
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            training.transform.position = new Vector2(2f, -1f);
            square.transform.position = new Vector2(3f, -1f);
            yield return MoveTo(new Vector2(2.5f, -1f));
            Physics2D.SyncTransforms();
            yield return InspectAndAccept(square);
            Assert.That(TryAccept(training), Is.True);
            yield return PressE();
            Assert.That(Read<object>(square, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator CollectionUsesLocalResourcePositionsAndRewardsOnlyTheFinalHerb()
        {
            var objective = Objective("GatherMedicinalHerbs");
            var marker = objective.GetComponent<SpriteRenderer>();
            var herbs = Enumerable.Range(1, 3)
                .Select(index => objective.transform.Find($"Herb{index:00}").GetComponent("CollectibleResource"))
                .ToArray();
            var perception = _player.GetComponent("PlayerPerception");
            var progression = _player.GetComponent("PlayerProgression");
            var prompt = GameObject.Find("Gameplay HUD").transform.Find("Interaction Prompt");
            int completions = 0;
            Action<Component> onCompleted = completed =>
            {
                Assert.That(completed, Is.SameAs(objective));
                Assert.That(Read<bool>(herbs[2], "IsCollected"), Is.True);
                completions++;
            };
            var completedEvent = objective.GetType().GetEvent("Completed");
            completedEvent.AddEventHandler(objective, Delegate.CreateDelegate(
                completedEvent.EventHandlerType, onCompleted.Target, onCompleted.Method));

            Assert.That(Read<int>(objective, "RequiredQuantity"), Is.EqualTo(3));
            Assert.That(herbs.Select(herb => Read<string>(herb, "ResourceId")).Distinct().Count(), Is.EqualTo(3));
            Assert.That(herbs.All(herb => Read<Component>(herb, "Objective") == objective), Is.True);
            Assert.That(marker.enabled, Is.False);
            Assert.That(herbs.All(Visible), Is.True);
            Assert.That(Perceived(perception), Has.No.Member(objective));
            AssertOutcome(0);

            SetRadius(perception, 0.25f);
            yield return MoveTo(herbs[0].transform.position);
            Assert.That(Visible(herbs[0]), Is.True);
            Assert.That(marker.enabled, Is.False);
            Assert.That(Perceived(perception), Has.No.Member(objective));
            Assert.That(Accepted(), Is.Empty);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            yield return PressE();
            Assert.That(Inspected(), Is.Null);
            AssertOutcome(0);

            SetRadius(perception, 10f);
            yield return MoveTo(objective.transform.position);
            Assert.That(marker.enabled, Is.True);
            Assert.That(herbs.All(Visible), Is.True);
            yield return InspectAndAccept(objective);
            yield return PressE();
            AssertOutcome(0);

            // These centres are 0.9 units apart, but the trigger overlaps the query.
            var firstPosition = (Vector2)herbs[0].transform.position;
            yield return MoveTo(firstPosition + Vector2.up * 0.9f);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            yield return PressE();
            AssertOutcome(0);

            SetRadius(perception, 0.25f);
            yield return MoveTo(firstPosition + Vector2.up * 0.5f);
            Assert.That(Visible(herbs[0]), Is.True);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            yield return PressE();
            AssertOutcome(0);
            yield return MoveTo(firstPosition);
            Assert.That(Visible(herbs[0]), Is.True);
            Assert.That(marker.enabled, Is.False);
            Assert.That(Visible(herbs[1]), Is.True);
            AssertOutcome(0);

            SetRadius(perception, 10f);
            var extraCollider = new GameObject("Additional Herb Trigger");
            extraCollider.transform.SetParent(herbs[0].transform, false);
            extraCollider.layer = herbs[0].gameObject.layer;
            extraCollider.AddComponent<CircleCollider2D>().isTrigger = true;
            yield return MoveTo(firstPosition + Vector2.right * 0.5f);
            yield return PressE();
            AssertOutcome(1);
            Assert.That(Read<bool>(herbs[0], "IsCollected"), Is.True);
            Assert.That(Visible(herbs[0]), Is.False);
            Assert.That(Visible(herbs[1]), Is.True);

            yield return MoveTo(firstPosition);
            yield return PressE();
            AssertOutcome(1);
            yield return MoveTo(new Vector2(0.12f, -1.27f));
            Assert.That(Visible(herbs[0]), Is.False);
            Assert.That(herbs.Skip(1).All(Visible), Is.True);
            Assert.That(marker.enabled, Is.False);
            Assert.That(Accepted(), Has.Member(objective));
            AssertOutcome(1);
            yield return MoveTo(firstPosition + Vector2.right * 0.4f);
            Assert.That(Visible(herbs[0]), Is.False);
            Assert.That(Visible(herbs[1]), Is.True);
            yield return PressE();
            AssertOutcome(2);

            yield return MoveTo(herbs[2].transform.position);
            yield return PressE();
            AssertOutcome(3);
            Assert.That(herbs.All(herb => !Visible(herb)), Is.True);
            Assert.That(marker.color, Is.EqualTo(Color.gray));
            yield return PressE();
            yield return MoveTo(new Vector2(0.12f, -1.27f));
            yield return MoveTo(objective.transform.position);
            yield return PressE();
            AssertOutcome(3);
            Assert.That(marker.enabled, Is.True);
            Assert.That(marker.color, Is.EqualTo(Color.gray));
            Assert.That(herbs.All(herb => !Visible(herb)), Is.True);

            void AssertOutcome(int progress)
            {
                bool complete = progress == 3;
                Assert.That(Read<int>(objective, "CollectionProgress"), Is.EqualTo(progress));
                Assert.That(Read<bool>(objective, "IsAvailable"), Is.EqualTo(!complete));
                Assert.That(Read<object>(objective, "State").ToString(),
                    Is.EqualTo(complete ? "Completed" : "Available"));
                Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(complete ? 15 : 0));
                Assert.That(Read<int>(progression, "Score"), Is.EqualTo(complete ? 30 : 0));
                Assert.That(completions, Is.EqualTo(complete ? 1 : 0));
            }

            static bool Visible(Component herb) => herb.GetComponent<SpriteRenderer>().enabled;
        }

        [UnityTest]
        public IEnumerator CompletedInteractionObjectiveDoesNotBlockNearbyHerb()
        {
            var training = Objective("TrainingMarker");
            var collection = Objective("GatherMedicinalHerbs");
            var herb = collection.transform.Find("Herb01");
            Assert.That(TryAccept(training), Is.True);
            Assert.That(TryAccept(collection), Is.True);
            training.transform.position = herb.position + Vector3.up * 0.4f;
            Physics2D.SyncTransforms();
            yield return MoveTo(training.transform.position);

            yield return PressE();
            AssertRewards(1);
            Assert.That(Read<int>(collection, "CollectionProgress"), Is.Zero);

            yield return PressE();
            AssertRewards(1);
            Assert.That(Read<int>(collection, "CollectionProgress"), Is.EqualTo(1));
            Assert.That(Read<bool>(herb.GetComponent("CollectibleResource"), "IsCollected"), Is.True);
        }

        [UnityTest]
        public IEnumerator HudShowsBalancesAndTransientTrainingCompletion()
        {
            var hud = GameObject.Find("Gameplay HUD").transform;
            var prompt = hud.Find("Interaction Prompt");
            var notice = hud.Find("Notification");
            var training = Objective("TrainingMarker");
            var perception = _player.GetComponent("PlayerPerception");

            Assert.That(HudText(hud, "Balances/Coins"), Is.EqualTo("Coins  0"));
            Assert.That(HudText(hud, "Balances/Score"), Is.EqualTo("Score  0"));
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            Assert.That(notice.gameObject.activeInHierarchy, Is.False);

            SetRadius(perception, 0.25f);
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.5f);
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);

            SetRadius(perception, 10f);
            yield return WaitForPerception();
            Assert.That(prompt.gameObject.activeInHierarchy, Is.True);
            Assert.That(HudText(hud, "Interaction Prompt/Text"), Is.EqualTo("E — Inspect objective"));

            yield return InspectAndAccept(training);
            Assert.That(HudText(hud, "Interaction Prompt/Text"), Is.EqualTo("E — Complete objective"));
            yield return PressE();
            Assert.That(HudText(hud, "Balances/Coins"), Is.EqualTo("Coins  10"));
            Assert.That(HudText(hud, "Balances/Score"), Is.EqualTo("Score  20"));
            Assert.That(prompt.gameObject.activeInHierarchy, Is.False);
            Assert.That(notice.gameObject.activeInHierarchy, Is.True);
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("+10 Coins, +20 Score"));

            var hudView = hud.GetComponent("GameplayHud");
            var expiry = hudView.GetType().GetField("_notificationExpiresAt",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            float originalExpiry = (float)expiry.GetValue(hudView);
            yield return PressE();
            Assert.That(expiry.GetValue(hudView), Is.EqualTo(originalExpiry));
            yield return new WaitForSecondsRealtime(3.1f);
            Assert.That(notice.gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest]
        public IEnumerator HudRetainsAcceptedCollectionProgressOutsidePerceptionAndShowsFinalRewards()
        {
            var hud = GameObject.Find("Gameplay HUD").transform;
            var tracker = hud.Find("Active Objectives");
            var collection = Objective("GatherMedicinalHerbs");
            var first = collection.transform.Find("Herb01");
            var second = collection.transform.Find("Herb02");
            var third = collection.transform.Find("Herb03");

            yield return MoveTo(collection.transform.position);
            Assert.That(tracker.gameObject.activeInHierarchy, Is.False);
            yield return InspectAndAccept(collection);
            var row = ActiveRows().GetChild(0);
            var fill = (RectTransform)row.Find("Progress Bar/Fill");
            Assert.That(HudText(row, "Name"), Is.EqualTo("Gather Medicinal Herbs"));
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Collect medicinal herbs: 0/3"));
            Assert.That(fill.anchorMax.x, Is.Zero);

            yield return MoveTo(first.position);
            Assert.That(HudText(hud, "Interaction Prompt/Text"), Is.EqualTo("E — Collect herb"));
            yield return PressE();
            Assert.That(hud.Find("Interaction Prompt").gameObject.activeInHierarchy, Is.False);
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Collect medicinal herbs: 1/3"));
            Assert.That(fill.anchorMax.x, Is.EqualTo(1f / 3f));
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("(1/3)"));
            Assert.That(HudText(hud, "Balances/Coins"), Is.EqualTo("Coins  0"));
            Assert.That(HudText(hud, "Balances/Score"), Is.EqualTo("Score  0"));

            yield return MoveTo(new Vector2(-28f, -4f));
            Assert.That(tracker.gameObject.activeInHierarchy, Is.True);
            Assert.That(collection.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Collect medicinal herbs: 1/3"));
            yield return MoveTo(collection.transform.position);
            Assert.That(tracker.gameObject.activeInHierarchy, Is.True);
            Assert.That(collection.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Collect medicinal herbs: 1/3"));

            yield return MoveTo(second.position);
            yield return PressE();
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Collect medicinal herbs: 2/3"));
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("(2/3)"));
            yield return MoveTo(third.position);
            yield return PressE();
            Assert.That(Read<int>(collection, "CollectionProgress"), Is.EqualTo(3));
            Assert.That(ActiveRows().childCount, Is.Zero);
            Assert.That(tracker.gameObject.activeInHierarchy, Is.False);
            Assert.That(HudText(hud, "Balances/Coins"), Is.EqualTo("Coins  15"));
            Assert.That(HudText(hud, "Balances/Score"), Is.EqualTo("Score  30"));
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("Gather Medicinal Herbs").And.Contain("+15 Coins, +30 Score"));
        }

        [UnityTest]
        public IEnumerator HudPromptMatchesTheWinningTargetWhileAcceptedParentIsUnperceived()
        {
            var hud = GameObject.Find("Gameplay HUD").transform;
            var collection = Objective("GatherMedicinalHerbs");
            var firstHerb = collection.transform.Find("Herb01");
            var training = Objective("TrainingMarker");
            var perception = _player.GetComponent("PlayerPerception");

            Assert.That(TryAccept(collection), Is.True);
            Assert.That(TryAccept(training), Is.True);
            training.transform.position = firstHerb.position + Vector3.up * 0.5f;
            SetRadius(perception, 0.6f);
            Physics2D.SyncTransforms();
            yield return MoveTo(firstHerb.position);
            Assert.That(HudText(hud, "Interaction Prompt/Text"), Is.EqualTo("E — Collect herb"));
            Assert.That(collection.GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(HudText(ActiveRows().GetChild(0), "Name"), Is.EqualTo("Gather Medicinal Herbs"));
            Assert.That(ActiveRows().GetChild(1).Find("Progress Bar").gameObject.activeInHierarchy, Is.False);

            yield return PressE();
            Assert.That(Read<int>(collection, "CollectionProgress"), Is.EqualTo(1));
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            Assert.That(HudText(hud, "Interaction Prompt/Text"), Is.EqualTo("E — Complete objective"));
            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.False);
            Assert.That(hud.Find("Interaction Prompt").gameObject.activeInHierarchy, Is.False);
            Assert.That(ActiveRows().childCount, Is.EqualTo(1));
            Assert.That(HudText(ActiveRows().GetChild(0), "Instruction"), Is.EqualTo("Collect medicinal herbs: 1/3"));
        }

        [UnityTest]
        public IEnumerator InspectionDeclineEscapeAndAcceptanceKeepWorldStateIndependent()
        {
            var training = Objective("TrainingMarker");
            var hud = GameObject.Find("Gameplay HUD").transform;
            var inspection = hud.Find("Objective Inspection");
            var uiInput = EventSystem.current.GetComponent<InputSystemUIInputModule>();
            Assert.That(uiInput.leftClick.action.enabled, Is.True);
            Assert.That(ActiveRows().childCount, Is.Zero);
            Assert.That(hud.Find("Active Objectives").gameObject.activeInHierarchy, Is.False);
            yield return MoveTo(training.transform.position);
            Assert.That(ActiveRows().childCount, Is.Zero);

            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(training));
            Assert.That(inspection.gameObject.activeInHierarchy, Is.True);
            Assert.That(HudText(inspection, "Panel/Name"), Is.EqualTo("Inspect Training Marker"));
            Assert.That(HudText(inspection, "Panel/Details"), Does.Contain("Interaction").And.Contain("Easy").And.Contain("10 Coins, 20 Score"));
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(training));
            Assert.That(ActiveRows().childCount, Is.Zero);
            AssertRewards(0);
            InspectionButton("Decline").onClick.Invoke();
            Assert.That(Inspected(), Is.Null);
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);

            yield return PressE();
            SetKeys(Key.Escape);
            yield return null;
            yield return null;
            SetKeys();
            Assert.That(inspection.gameObject.activeInHierarchy, Is.False);
            Assert.That(ActiveRows().childCount, Is.Zero);

            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.5f);
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(training));
            SetRadius(_player.GetComponent("PlayerPerception"), 0.25f);
            InspectionButton("Accept").onClick.Invoke();
            Assert.That(Inspected(), Is.Null);
            Assert.That(ActiveRows().childCount, Is.Zero);

            SetRadius(_player.GetComponent("PlayerPerception"), 10f);
            yield return MoveTo(training.transform.position);
            yield return InspectAndAccept(training);
            Assert.That(TryAccept(training), Is.False);
            Assert.That(ActiveRows().childCount, Is.EqualTo(1));
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            var otherPlayer = new GameObject("Independent active objectives");
            var otherActive = otherPlayer.AddComponent(_player.GetComponent("PlayerActiveObjectives").GetType());
            Assert.That(otherActive.GetType().GetMethod("TryAccept").Invoke(otherActive, new object[] { training }), Is.True);
            Assert.That(ActiveRows().childCount, Is.EqualTo(1));
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("Objective accepted"));
            AssertRewards(0);
            yield return PressE();
            Assert.That(TryAccept(training), Is.False);
            Assert.That(ActiveRows().childCount, Is.Zero);
            Assert.That(Read<IEnumerable>(otherActive, "Objectives").Cast<Component>(), Is.Empty);
            UnityEngine.Object.Destroy(otherPlayer);
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator MultipleObjectivesKeepAcceptanceOrderAndOnlyCompletedOrUnavailableRowsLeave()
        {
            var training = Objective("TrainingMarker");
            var square = Objective("SquareMarker");
            var collection = Objective("GatherMedicinalHerbs");
            yield return MoveTo(training.transform.position);
            yield return InspectAndAccept(training);
            var row = ActiveRows().GetChild(0);
            Assert.That(HudText(row, "Navigation/Distance"), Is.EqualTo("At destination"));

            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 2f);
            Assert.That(HudText(row, "Navigation/Distance"), Is.EqualTo("Distance: 2.0 units"));
            Assert.That(Vector3.Dot(row.Find("Navigation/Direction").up, Vector3.right), Is.GreaterThan(0.99f));

            yield return MoveTo(square.transform.position);
            yield return InspectAndAccept(square);
            yield return MoveTo(collection.transform.position);
            yield return InspectAndAccept(collection);
            CollectionAssert.AreEqual(new[] { training, square, collection }, Accepted());
            CollectionAssert.AreEqual(new[] { "Inspect Training Marker", "Inspect Square Marker", "Gather Medicinal Herbs" },
                ActiveRows().Cast<Transform>().Select(entry => HudText(entry, "Name")).ToArray());
            Assert.That(ActiveRows().GetChild(0), Is.SameAs(row));
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.False);
            AssertRewards(0);

            yield return MoveTo(square.transform.position);
            yield return PressE();
            CollectionAssert.AreEqual(new[] { training, collection }, Accepted());
            CollectionAssert.AreEqual(new[] { "Inspect Training Marker", "Gather Medicinal Herbs" },
                ActiveRows().Cast<Transform>().Select(entry => HudText(entry, "Name")).ToArray());
            Assert.That(ActiveRows().GetChild(0), Is.SameAs(row));
            ((Behaviour)collection).enabled = false;
            yield return WaitForPerception();
            CollectionAssert.AreEqual(new[] { training }, Accepted());
            Assert.That(ActiveRows().childCount, Is.EqualTo(1));
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator TrackerBoundsAndScrollsAFullObjectiveList()
        {
            foreach (string name in new[] { "TrainingMarker", "SquareMarker", "EastMeadowMarker",
                         "WestLaneMarker", "SouthBridgeMarker", "GatherMedicinalHerbs" })
            {
                Assert.That(TryAccept(Objective(name)), Is.True);
            }

            yield return WaitForPerception();
            Canvas.ForceUpdateCanvases();
            var content = (RectTransform)ActiveRows();
            var viewport = (RectTransform)content.parent;
            Assert.That(content.childCount, Is.EqualTo(6));
            Assert.That(viewport.rect.height, Is.InRange(1f, 470f));
            Assert.That(content.rect.height, Is.GreaterThan(viewport.rect.height));
            Assert.That(viewport.GetComponent<ScrollRect>().vertical, Is.True);
            var above = (RectTransform)content.GetChild(0);
            for (int i = 1; i < content.childCount; i++)
            {
                var below = (RectTransform)content.GetChild(i);
                float aboveBottom = above.anchoredPosition.y - above.pivot.y * above.rect.height;
                float belowTop = below.anchoredPosition.y + (1f - below.pivot.y) * below.rect.height;
                Assert.That(aboveBottom, Is.GreaterThan(belowTop));
                above = below;
            }
        }

        [UnityTest]
        public IEnumerator DeliveryRequiresAcceptancePickupAndFinalDropOff()
        {
            var objective = Objective("DeliverMerchantParcel");
            var pickup = objective.transform.Find("Pickup");
            var dropOff = objective.transform.Find("DropOff");
            var requestMarker = objective.transform.Find("Request Marker").GetComponent<SpriteRenderer>();
            var destinationArrow = dropOff.GetComponent<SpriteRenderer>();
            var groundParcel = pickup.GetComponent<SpriteRenderer>();
            var carriedParcel = _player.transform.Find("Carried Parcel").GetComponent<SpriteRenderer>();
            var animator = _player.GetComponent<Animator>();
            var normalController = animator.runtimeAnimatorController;
            Assert.That(carriedParcel.enabled, Is.False);
            Assert.That(objective.transform.position, Is.EqualTo(pickup.position));
            Assert.That(requestMarker.transform.position.x, Is.EqualTo(pickup.position.x));
            Assert.That(requestMarker.transform.position.y, Is.GreaterThan(pickup.position.y));
            Assert.That(destinationArrow.sprite.pivot, Is.EqualTo(new Vector2(8f, 0f)));
            var perception = _player.GetComponent("PlayerPerception");
            var hud = GameObject.Find("Gameplay HUD").transform;
            var progression = _player.GetComponent("PlayerProgression");
            int completions = 0;
            var completed = objective.GetType().GetEvent("Completed");
            Action<Component> onCompleted = _ => completions++;
            completed.AddEventHandler(objective, Delegate.CreateDelegate(completed.EventHandlerType,
                onCompleted.Target, onCompleted.Method));

            yield return MoveTo(dropOff.position);
            Assert.That(requestMarker.enabled, Is.False);
            Assert.That(pickup.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(destinationArrow.enabled, Is.False);
            yield return PressE();
            yield return MoveTo(pickup.position);
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(objective));
            InspectionButton("Decline").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(Accepted(), Is.Empty);
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("AwaitingPickup"));

            yield return MoveTo(objective.transform.position);
            Assert.That(Perceived(perception), Has.Member(objective));
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(objective));
            InspectionButton("Decline").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(Accepted(), Is.Empty);
            yield return InspectAndAccept(objective);
            Assert.That(TryAccept(objective), Is.False);
            Assert.That(TryAccept(Objective("TrainingMarker")), Is.True);
            Assert.That(TryAccept(Objective("GatherMedicinalHerbs")), Is.True);
            var row = ActiveRows().GetChild(0);
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Pick up parcel at Town Square"));
            Assert.That(Read<Vector2>(objective, "TrackingDestination"), Is.EqualTo((Vector2)pickup.position));
            AssertRewards(0);

            yield return MoveTo(dropOff.position);
            yield return PressE();
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("AwaitingPickup"));
            yield return MoveTo((Vector2)pickup.position + Vector2.down * 0.9f);
            yield return PressE();
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("AwaitingPickup"));
            SetRadius(perception, 0.25f);
            yield return MoveTo((Vector2)pickup.position + Vector2.down * 0.5f);
            yield return PressE();
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("AwaitingPickup"));
            SetRadius(perception, 10f);
            yield return MoveTo(pickup.position);
            yield return PressE();
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("CarryingParcel"));
            Assert.That(destinationArrow.enabled, Is.True);
            Assert.That(groundParcel.enabled, Is.False);
            Assert.That(carriedParcel.enabled, Is.True);
            Assert.That(carriedParcel.sprite, Is.SameAs(groundParcel.sprite));
            Assert.That(animator.runtimeAnimatorController, Is.TypeOf<AnimatorOverrideController>());
            Assert.That(HudText(row, "Instruction"), Is.EqualTo("Deliver parcel to West Lane"));
            Assert.That(Read<Vector2>(objective, "TrackingDestination"), Is.EqualTo((Vector2)dropOff.position));
            Assert.That(HudText(row, "Navigation/Distance"), Is.EqualTo("Distance: 14.0 units"));
            Assert.That(Vector3.Dot(row.Find("Navigation/Direction").up, Vector3.left), Is.GreaterThan(0.99f));
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("Parcel collected"));
            yield return PressE();
            AssertRewards(0);
            Assert.That(completions, Is.Zero);
            Vector3 carryOffset = carriedParcel.transform.position - _player.transform.position;
            SetKeys(Key.A);
            yield return new WaitForSeconds(0.3f);
            SetKeys();
            yield return WaitForPerception();
            Assert.That(carriedParcel.transform.position - _player.transform.position, Is.EqualTo(carryOffset));
            Assert.That(_player.GetComponent<SpriteRenderer>().sprite.name, Does.StartWith("carry_"));

            yield return MoveTo(dropOff.position);
            Assert.That(requestMarker.enabled, Is.False);
            Assert.That(Accepted(), Has.Member(objective));
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("CarryingParcel"));
            yield return PressE();
            Assert.That(destinationArrow.enabled, Is.False);
            Assert.That(carriedParcel.enabled, Is.False);
            Assert.That(groundParcel.enabled, Is.False);
            Assert.That(animator.runtimeAnimatorController, Is.SameAs(normalController));
            Assert.That(Read<object>(objective, "DeliveryStage").ToString(), Is.EqualTo("Delivered"));
            Assert.That(Read<object>(objective, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(20));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(35));
            Assert.That(completions, Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { Objective("TrainingMarker"), Objective("GatherMedicinalHerbs") }, Accepted());
            Assert.That(HudText(hud, "Notification/Text"), Does.Contain("+20 Coins, +35 Score"));
            yield return PressE();
            yield return MoveTo(pickup.position);
            yield return PressE();
            yield return MoveTo(objective.transform.position);
            Assert.That(requestMarker.color, Is.EqualTo(Color.gray));
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(20));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(35));
        }

        [UnityTest]
        public IEnumerator ObjectivePreviewShowsNearbyMarkersAndCompletedStatusWithoutAccepting()
        {
            var hud = GameObject.Find("Gameplay HUD").transform;
            var preview = hud.Find("Objective Preview");
            var view = hud.GetComponent("ObjectivePreviewView");
            var training = Objective("TrainingMarker");
            var perception = _player.GetComponent("PlayerPerception");

            Assert.That(preview.gameObject.activeInHierarchy, Is.False);
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 1.2f);
            Assert.That(preview.gameObject.activeInHierarchy, Is.True);
            Assert.That(Read<Component>(view, "PreviewedObjective"), Is.SameAs(training));
            Assert.That(HudText(preview, "Name"), Is.EqualTo("Inspect Training Marker"));
            Assert.That(HudText(preview, "Details"), Does.Contain("Interaction").And.Contain("Easy").And.Contain("10 Coins, 20 Score"));
            Assert.That(HudText(preview, "Status"), Is.EqualTo("Available"));
            Assert.That(hud.Find("Interaction Prompt").gameObject.activeInHierarchy, Is.False);
            yield return PressE();
            Assert.That(Inspected(), Is.Null);
            Assert.That(Accepted(), Is.Empty);
            AssertRewards(0);

            yield return MoveTo(training.transform.position);
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(training));
            Assert.That(preview.gameObject.activeInHierarchy, Is.False);
            InspectionButton("Decline").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(preview.gameObject.activeInHierarchy, Is.True);
            yield return InspectAndAccept(training);
            Assert.That(HudText(preview, "Status"), Is.EqualTo("Accepted"));
            yield return PressE();
            Assert.That(HudText(preview, "Status"), Is.EqualTo("Completed"));
            Assert.That(preview.gameObject.activeInHierarchy, Is.True);
            Assert.That(hud.Find("Interaction Prompt").gameObject.activeInHierarchy, Is.False);
            yield return PressE();
            AssertRewards(1);

            SetRadius(perception, 0.25f);
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.5f);
            Assert.That(preview.gameObject.activeInHierarchy, Is.False);
            SetRadius(perception, 10f);
            yield return MoveTo(new Vector2(-25f, -4f));
            Assert.That(preview.gameObject.activeInHierarchy, Is.False);
            yield return MoveTo(training.transform.position);
            Assert.That(HudText(preview, "Status"), Is.EqualTo("Completed"));

            var collection = Objective("GatherMedicinalHerbs");
            yield return MoveTo(collection.transform.position);
            Assert.That(Read<Component>(view, "PreviewedObjective"), Is.SameAs(collection));
            Assert.That(HudText(preview, "Details"), Does.Contain("Collection").And.Contain("15 Coins, 30 Score"));
            var delivery = Objective("DeliverMerchantParcel");
            yield return MoveTo(delivery.transform.position);
            Assert.That(Read<Component>(view, "PreviewedObjective"), Is.SameAs(delivery));
            Assert.That(HudText(preview, "Details"), Does.Contain("Town Square").And.Contain("West Lane").And.Contain("20 Coins, 35 Score"));
            Assert.That(HudText(preview, "Status"), Is.EqualTo("Available"));
            Assert.That(Accepted(), Is.Empty);
            AssertRewards(1);
        }

        [UnityTest]
        public IEnumerator CombatAttackUsesFourDirectionsAndOnePressPerSwing()
        {
            var combat = _player.GetComponent("PlayerCombat");
            var animator = _player.GetComponent<Animator>();
            Assert.That(combat, Is.Not.Null);
            foreach (var pair in new[]
            {
                (Key.W, Vector2.up, "AttackUp"), (Key.S, Vector2.down, "AttackDown"),
                (Key.A, Vector2.left, "AttackLeft"), (Key.D, Vector2.right, "AttackRight")
            })
            {
                yield return Face(pair.Item1);
                int before = Read<int>(combat, "AttackCount");
                SetKeys(Key.Space);
                yield return null;
                yield return null;
                Assert.That(Read<bool>(combat, "IsAttacking"), Is.True);
                Assert.That(Read<Vector2>(combat, "AttackDirection"), Is.EqualTo(pair.Item2));
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName(pair.Item3), Is.True);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    yield return new WaitForSeconds(0.16f);
                    CaptureCombatCamera($"refinement-{pair.Item3}");
                }
                yield return new WaitForSeconds(0.65f);
                Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(before + 1));
                Assert.That(Read<bool>(combat, "IsAttacking"), Is.False);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
                SetKeys();
                yield return null;
            }
            AssertRewards(0);
        }

        [UnityTest]
        public IEnumerator CombatEnemiesRequireAcceptanceAndDefeatsRewardOnlyFinalEnemy()
        {
            var objective = Objective("ClearForestSlimes");
            var combat = _player.GetComponent("PlayerCombat");
            var enemies = objective.GetComponentsInChildren<Component>()
                .Where(component => component != null && component.GetType().Name == "EnemyHealth").ToArray();
            Assert.That(enemies.Length, Is.EqualTo(3));
            Assert.That(enemies.Select(enemy => Read<string>(enemy, "InstanceId")).Distinct().Count(), Is.EqualTo(3));
            foreach (var enemy in enemies)
            {
                Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(3));
                // Isolate the original offensive progression regression from reciprocal combat.
                SetPrivate(enemy.GetComponent("EnemyBehaviour"), "_detectionRadius", 0f);
                Assert.That(enemy.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Idle"), Is.True);
            }

            yield return MoveTo(objective.transform.position);
            Assert.That(Perceived(_player.GetComponent("PlayerPerception")), Has.Member(objective));
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(objective));
            int attacks = Read<int>(combat, "AttackCount");
            yield return Swing();
            Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(attacks));
            InspectionButton("Decline").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(Accepted(), Is.Empty);

            yield return Face(Key.D);
            yield return MoveTo((Vector2)enemies[0].transform.position + Vector2.left * 0.65f);
            yield return Swing();
            Assert.That(Read<int>(enemies[0], "CurrentHealth"), Is.EqualTo(3));
            Assert.That(Read<int>(objective, "DefeatProgress"), Is.Zero);

            yield return MoveTo(objective.transform.position);
            yield return InspectAndAccept(objective);
            Assert.That(TryAccept(Objective("TrainingMarker")), Is.True);
            var row = ActiveRows().GetChild(0);
            Assert.That(HudText(row, "Instruction"), Does.Contain("0/3"));
            Assert.That(Read<Vector2>(objective, "TrackingDestination"), Is.EqualTo((Vector2)objective.transform.position));
            var progression = _player.GetComponent("PlayerProgression");
            var first = enemies[0];

            yield return Face(Key.D);
            yield return MoveTo((Vector2)first.transform.position + Vector2.left * 2f);
            yield return Swing();
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(3));
            yield return MoveTo((Vector2)first.transform.position + Vector2.right * 0.6f);
            yield return Swing();
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(3));

            var barrier = new GameObject("Melee test barrier");
            barrier.transform.position = first.transform.position + Vector3.left * 0.3f;
            barrier.AddComponent<BoxCollider2D>().size = new Vector2(0.1f, 2f);
            yield return MoveTo((Vector2)first.transform.position + Vector2.left * 0.65f);
            yield return Swing();
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(3));
            UnityEngine.Object.Destroy(barrier);
            yield return WaitForPerception();

            int defeats = 0;
            foreach (var enemy in enemies)
                enemy.GetType().GetEvent("Defeated").AddEventHandler(enemy, (Action)(() => defeats++));

            var extra = new GameObject("Extra enemy trigger") { layer = first.gameObject.layer };
            extra.transform.SetParent(first.transform, false);
            extra.AddComponent<CircleCollider2D>().isTrigger = true;
            yield return MoveTo((Vector2)first.transform.position + Vector2.left * 0.6f);
            SetKeys(Key.Space);
            yield return null;
            yield return null;
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(3), "Damage must wait for the active frame.");
            yield return new WaitForSeconds(0.21f);
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(2));
            Assert.That(Read<string>(first.GetComponent("EnemyBehaviour"), "AnimationState"), Is.EqualTo("Hurt"));
            Assert.That(first.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Hurt"), Is.True);
            SetKeys();
            yield return null;
            SetKeys(Key.Space);
            yield return null;
            SetKeys();
            yield return new WaitForSeconds(0.5f);
            Assert.That(Read<int>(first, "CurrentHealth"), Is.EqualTo(2));

            int completions = 0;
            var completed = objective.GetType().GetEvent("Completed");
            Action<Component> onCompleted = _ => completions++;
            completed.AddEventHandler(objective, Delegate.CreateDelegate(completed.EventHandlerType,
                onCompleted.Target, onCompleted.Method));

            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                while (Read<int>(enemy, "CurrentHealth") > 0)
                {
                    int before = Read<int>(enemy, "CurrentHealth");
                    yield return MoveTo((Vector2)enemy.transform.position + Vector2.left * 0.6f);
                    yield return Swing();
                    Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(before - 1));
                }
                Assert.That(Read<bool>(enemy, "IsDefeated"), Is.True);
                Assert.That(Read<string>(enemy.GetComponent("EnemyBehaviour"), "AnimationState"), Is.EqualTo("Death"));
                Assert.That(enemy.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Death"), Is.True);
                Assert.That(defeats, Is.EqualTo(i + 1));
                Assert.That((bool)enemy.GetType().GetMethod("TryDamage").Invoke(enemy, new object[] { progression, 1 }), Is.False);
                Assert.That(enemy.GetComponentsInChildren<Collider2D>().All(collider => !collider.enabled), Is.True);
                Assert.That(Read<int>(objective, "DefeatProgress"), Is.EqualTo(i + 1));
                if (i < enemies.Length - 1)
                {
                    Assert.That(HudText(row, "Instruction"), Does.Contain($"{i + 1}/3"));
                    yield return MoveTo(new Vector2(-25f, -4f));
                    Assert.That(Accepted(), Has.Member(objective));
                    Assert.That(objective.GetComponent<SpriteRenderer>().enabled, Is.False);
                    Assert.That(HudText(row, "Instruction"), Does.Contain($"{i + 1}/3"));
                    AssertRewards(0);
                }
            }

            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(30));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(50));
            Assert.That(completions, Is.EqualTo(1));
            CollectionAssert.AreEqual(new[] { Objective("TrainingMarker") }, Accepted());
            Assert.That(objective.GetComponent<SpriteRenderer>().color, Is.EqualTo(Color.gray));
            yield return MoveTo((Vector2)enemies[2].transform.position + Vector2.left * 0.6f);
            yield return Swing();
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(30));
            Assert.That(enemies.All(enemy => !enemy.GetComponent<SpriteRenderer>().enabled), Is.True);
        }

        [UnityTest]
        public IEnumerator CombatEnemyWandersAndAttackIsBlockedWhileCarryingParcel()
        {
            var enemy = Objective("ClearForestSlimes").transform.Find("Slime01");
            Vector3 initial = enemy.position;
            yield return new WaitForSeconds(1.05f);
            Assert.That(enemy.position, Is.Not.EqualTo(initial));
            Assert.That(Read<string>(enemy.GetComponent("EnemyBehaviour"), "AnimationState"), Is.EqualTo("Move"));
            Assert.That(enemy.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Move"), Is.True);
            var delivery = Objective("DeliverMerchantParcel");
            yield return MoveTo(delivery.transform.position);
            yield return InspectAndAccept(delivery);
            yield return PressE();
            Assert.That(Read<object>(delivery, "DeliveryStage").ToString(), Is.EqualTo("CarryingParcel"));
            var combat = _player.GetComponent("PlayerCombat");
            int previous = Read<int>(combat, "AttackCount");
            yield return Swing();
            Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(previous));
            Assert.That(_player.transform.Find("Carried Parcel").GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(_player.GetComponent<Animator>().runtimeAnimatorController, Is.TypeOf<AnimatorOverrideController>());
            AssertRewards(0);
        }

        [UnityTest]
        public IEnumerator RefinedEnemyChasesTelegraphsDodgesAndDealsOnlyOneHit()
        {
            var slime = Objective("ClearForestSlimes").transform.Find("Slime01");
            var behaviour = slime.GetComponent("EnemyBehaviour");
            var health = _player.GetComponent("PlayerHealth");
            var hud = GameObject.Find("Gameplay HUD").transform;
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(5));
            Assert.That(HudText(hud, "Balances/Health"), Is.EqualTo("HP: 5 / 5"));
            // Isolate one attacker while exercising the real AI and damage timing.
            foreach (var other in Objective("ClearForestSlimes").GetComponentsInChildren<Component>()
                         .Where(value => value != null && value.GetType().Name == "EnemyBehaviour" && value != behaviour))
                SetPrivate(other, "_detectionRadius", 0f);

            yield return MoveTo((Vector2)slime.position + Vector2.left * 3f);
            yield return new WaitForSeconds(0.15f);
            Assert.That(Read<object>(behaviour, "State").ToString(), Is.EqualTo("Chasing"));
            yield return WaitForEnemyState(behaviour, "TelegraphingAttack");
            Assert.That(slime.Find("Attack Warning").GetComponent<SpriteRenderer>().enabled, Is.True);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                CaptureCombatCamera("refinement-slime-telegraph");
                ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Logs/refinement-live-hud.png"));
            }
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(5));
            yield return MoveTo((Vector2)slime.position + Vector2.down * 2.5f);
            yield return new WaitForSeconds(0.78f);
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(5));
            Assert.That(Read<int>(behaviour, "HitCount"), Is.Zero);
            Assert.That(slime.Find("Attack Warning").GetComponent<SpriteRenderer>().enabled, Is.False);

            yield return MoveTo((Vector2)slime.position + Vector2.left * 0.8f);
            yield return WaitForEnemyState(behaviour, "TelegraphingAttack");
            yield return new WaitForSeconds(0.75f);
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(4));
            Assert.That(Read<int>(behaviour, "HitCount"), Is.EqualTo(1));
            Assert.That(Read<bool>(health, "IsInvulnerable"), Is.True);
            Assert.That(HudText(hud, "Balances/Health"), Is.EqualTo("HP: 4 / 5"));
            var damage = health.GetType().GetMethod("TryDamage");
            Assert.That((bool)damage.Invoke(health, new object[] { 1, (Vector2)slime.position }), Is.False);
            Assert.That(Read<int>(health, "CurrentHealth"), Is.EqualTo(4));

            yield return MoveTo(new Vector2(-25f, -4f));
            yield return WaitForEnemyState(behaviour, "ReturningToSpawn");
            Vector2 home = Read<Vector2>(behaviour, "SpawnPosition");
            yield return new WaitForSeconds(2.6f);
            Assert.That(Vector2.Distance(slime.position, home), Is.LessThan(1.1f));
        }

        [UnityTest]
        public IEnumerator PlayerDefeatBlocksCombatAndRetryRestoresScene()
        {
            var health = _player.GetComponent("PlayerHealth");
            var combat = _player.GetComponent("PlayerCombat");
            var damage = health.GetType().GetMethod("TryDamage");
            int defeats = 0;
            health.GetType().GetEvent("Defeated").AddEventHandler(health, (Action)(() => defeats++));
            Assert.That((bool)damage.Invoke(health, new object[] { 5, (Vector2)_player.transform.position + Vector2.right }), Is.True);
            Assert.That(Read<bool>(health, "IsDefeated"), Is.True);
            Assert.That(defeats, Is.EqualTo(1));
            Assert.That((bool)damage.Invoke(health, new object[] { 1, Vector2.zero }), Is.False);
            int before = Read<int>(combat, "AttackCount");
            yield return Swing();
            Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(before));
            yield return MoveTo(Objective("TrainingMarker").transform.position);
            yield return PressE();
            Assert.That(Inspected(), Is.Null);
            Assert.That(HudText(GameObject.Find("Gameplay HUD").transform, "Notification/Text"), Does.Contain("Press R"));
            SetKeys(Key.R);
            yield return null;
            yield return null;
            SetKeys();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_player != null && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return WaitForPerception();
            _player = GameObject.Find("Player");
            Assert.That(Read<int>(_player.GetComponent("PlayerHealth"), "CurrentHealth"), Is.EqualTo(5));
            Assert.That(Accepted(), Is.Empty);
            AssertRewards(0);
        }

        [UnityTest]
        public IEnumerator RefinedMeleeReachImpactAndKnockbackMatchConfirmedHits()
        {
            var objective = Objective("ClearForestSlimes");
            var enemy = objective.transform.Find("Slime01").GetComponent("EnemyHealth");
            var behaviour = enemy.GetComponent("EnemyBehaviour");
            var feedback = enemy.GetComponent("EnemyHitFeedback");
            var combat = _player.GetComponent("PlayerCombat");
            foreach (var item in objective.GetComponentsInChildren<Component>()
                         .Where(value => value != null && value.GetType().Name == "EnemyBehaviour"))
            {
                SetPrivate(item, "_detectionRadius", 0f);
                SetPrivate(item, "_speed", 0f);
            }
            Assert.That(TryAccept(objective), Is.True);
            yield return Face(Key.D);
            yield return MoveTo((Vector2)enemy.transform.position + Vector2.left * 1.7f);
            yield return Swing();
            Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(3));
            Assert.That(Read<int>(feedback, "FeedbackCount"), Is.Zero);
            yield return MoveTo((Vector2)enemy.transform.position + new Vector2(-1.1f, 0.75f));
            yield return Swing();
            Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(3));
            Assert.That(Read<int>(feedback, "FeedbackCount"), Is.Zero);

            Vector3 oldPosition = enemy.transform.position;
            yield return MoveTo((Vector2)oldPosition + Vector2.left * 1.3f);
            SetKeys(Key.Space);
            yield return null;
            yield return null;
            SetKeys();
            yield return new WaitForSeconds(0.22f);
            Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(2));
            Assert.That(Read<int>(feedback, "FeedbackCount"), Is.EqualTo(1));
            Assert.That(Read<int>(combat, "ConfirmedHitCount"), Is.EqualTo(1));
            Assert.That(enemy.transform.Find("Damage Number").GetComponent<Behaviour>().enabled, Is.True);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                CaptureCombatCamera("refinement-hit-feedback");
            yield return new WaitForSeconds(0.45f);
            Assert.That(enemy.transform.position.x, Is.GreaterThan(oldPosition.x));
            Assert.That(enemy.transform.Find("Damage Number").GetComponent<Behaviour>().enabled, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_player.GetComponent<Animator>().speed, Is.EqualTo(1f));
            Assert.That(Read<bool>(combat, "IsAttacking"), Is.False);
        }

        [UnityTest]
        public IEnumerator RefinedWanderingIsSeededAndMovesWithinHomeArea()
        {
            var slime = Objective("ClearForestSlimes").transform.Find("Slime01");
            var behaviour = slime.GetComponent("EnemyBehaviour");
            Vector2 home = Read<Vector2>(behaviour, "SpawnPosition");
            yield return WaitForEnemyState(behaviour, "Wandering");
            Vector2 firstDestination = (Vector2)behaviour.GetType().GetField("_destination",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(behaviour);
            Assert.That(Vector2.Distance(firstDestination, home), Is.InRange(0.2f, 0.66f));

            var positions = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForSeconds(0.25f);
                positions.Add(slime.position);
            }
            Assert.That(positions.Max(value => value.x) - positions.Min(value => value.x), Is.GreaterThan(0.05f));
            Assert.That(positions.Max(value => value.y) - positions.Min(value => value.y), Is.GreaterThan(0.05f));
            Assert.That(positions.All(value => Vector2.Distance(value, home) <= 0.68f), Is.True);

            yield return SceneManager.LoadSceneAsync("SampleScene");
            _player = GameObject.Find("Player");
            behaviour = Objective("ClearForestSlimes").transform.Find("Slime01").GetComponent("EnemyBehaviour");
            yield return WaitForEnemyState(behaviour, "Wandering");
            Vector2 repeated = (Vector2)behaviour.GetType().GetField("_destination",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(behaviour);
            Assert.That(repeated, Is.EqualTo(firstDestination));
        }

        [UnityTest]
        public IEnumerator RefinedKnockbackCannotCrossWallAndCooldownPreventsExtraSwing()
        {
            var objective = Objective("ClearForestSlimes");
            var enemy = objective.transform.Find("Slime01").GetComponent("EnemyHealth");
            var combat = _player.GetComponent("PlayerCombat");
            foreach (var item in objective.GetComponentsInChildren<Component>()
                         .Where(value => value != null && value.GetType().Name == "EnemyBehaviour"))
            {
                SetPrivate(item, "_detectionRadius", 0f);
                SetPrivate(item, "_speed", 0f);
            }
            Assert.That(TryAccept(objective), Is.True);
            var wall = new GameObject("Knockback test wall");
            Vector2 initial = enemy.transform.position;
            wall.transform.position = initial + Vector2.right * 0.46f;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.1f, 2f);
            yield return Face(Key.D);
            yield return MoveTo(initial + Vector2.left * 1.1f);
            int attacks = Read<int>(combat, "AttackCount");
            SetKeys(Key.Space);
            yield return null;
            yield return null;
            SetKeys();
            yield return new WaitUntil(() => !Read<bool>(combat, "IsAttacking"));
            Assert.That(Read<int>(enemy, "CurrentHealth"), Is.EqualTo(2));
            Assert.That(enemy.transform.position.x, Is.GreaterThanOrEqualTo(initial.x));
            Assert.That(enemy.transform.position.x, Is.LessThan(initial.x + 0.15f));
            SetKeys(Key.Space);
            yield return null;
            yield return null;
            SetKeys();
            Assert.That(Read<int>(combat, "AttackCount"), Is.EqualTo(attacks + 1));
            yield return new WaitForSeconds(0.5f);
            UnityEngine.Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator RefinedChaseDoesNotPassThroughBlockingWall()
        {
            var objective = Objective("ClearForestSlimes");
            var slime = objective.transform.Find("Slime01");
            var behaviour = slime.GetComponent("EnemyBehaviour");
            foreach (var other in objective.GetComponentsInChildren<Component>()
                         .Where(value => value != null && value.GetType().Name == "EnemyBehaviour" && value != behaviour))
                SetPrivate(other, "_detectionRadius", 0f);
            yield return MoveTo((Vector2)slime.position + Vector2.left * 3f);
            yield return WaitForEnemyState(behaviour, "Chasing");
            var barrier = new GameObject("Chase test wall");
            barrier.transform.position = slime.position + Vector3.left * 0.85f;
            barrier.AddComponent<BoxCollider2D>().size = new Vector2(0.1f, 2f);
            float wallX = barrier.transform.position.x;
            yield return new WaitForSeconds(0.8f);
            Assert.That(slime.position.x, Is.GreaterThan(wallX + 0.3f));
            Assert.That(Read<string>(behaviour, "AnimationState"), Is.EqualTo("Idle"));
            UnityEngine.Object.Destroy(barrier);
            yield return new WaitForSeconds(0.5f);
            Assert.That(slime.position.x, Is.LessThan(wallX));
        }

        private static void CaptureCombatCamera(string name)
        {
            var camera = UnityEngine.Camera.main;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousSize = camera.orthographicSize;
            var output = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.orthographicSize = 3.5f;
                camera.targetTexture = output;
                camera.Render();
                RenderTexture.active = output;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes($"Logs/{name}.png", pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.orthographicSize = previousSize;
                RenderTexture.active = previousActive;
                output.Release();
                UnityEngine.Object.Destroy(output);
                UnityEngine.Object.Destroy(pixels);
            }
        }

        private static void SetPrivate(Component component, string name, object value)
        {
            component.GetType().GetField(name, System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).SetValue(component, value);
        }

        private static IEnumerator WaitForEnemyState(Component behaviour, string expected)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Read<object>(behaviour, "State").ToString() != expected && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Read<object>(behaviour, "State").ToString(), Is.EqualTo(expected));
        }

        private IEnumerator Face(Key key)
        {
            SetKeys(key);
            yield return null;
            yield return null;
            SetKeys();
            yield return null;
        }

        private IEnumerator Swing()
        {
            SetKeys(Key.Space);
            yield return null;
            yield return null;
            SetKeys();
            yield return new WaitForSeconds(0.58f);
        }

        private Component[] Accepted() =>
            Read<IEnumerable>(_player.GetComponent("PlayerActiveObjectives"), "Objectives").Cast<Component>().ToArray();

        private bool TryAccept(Component objective)
        {
            var active = _player.GetComponent("PlayerActiveObjectives");
            return (bool)active.GetType().GetMethod("TryAccept").Invoke(active, new object[] { objective });
        }

        private Component Inspected() => Read<Component>(_player.GetComponent("PlayerInteraction"), "InspectedObjective");

        private static Transform ActiveRows() =>
            GameObject.Find("Gameplay HUD").transform.Find("Active Objectives/Viewport/Entries");

        private static Button InspectionButton(string name) =>
            GameObject.Find("Gameplay HUD").transform.Find($"Objective Inspection/Panel/Actions/{name}").GetComponent<Button>();

        private IEnumerator InspectAndAccept(Component objective)
        {
            yield return PressE();
            Assert.That(Inspected(), Is.SameAs(objective));
            InspectionButton("Accept").onClick.Invoke();
            yield return WaitForPerception();
            Assert.That(Inspected(), Is.Null);
            Assert.That(Accepted(), Has.Member(objective));
        }

        private static string HudText(Transform parent, string path) =>
            Read<string>(parent.Find(path).GetComponent("TextMeshProUGUI"), "text");

        private static Component Objective(string name)
        {
            var marker = GameObject.Find($"Objectives/{name}");
            Assert.That(marker, Is.Not.Null, name);
            var objective = marker.GetComponent("WorldObjective");
            Assert.That(objective, Is.Not.Null, name);
            return objective;
        }

        private static T Read<T>(Component target, string property)
        {
            return (T)target.GetType().GetProperty(property).GetValue(target);
        }

        private static Component[] Perceived(Component perception, string property = "PerceivedObjectives")
        {
            return Read<IEnumerable>(perception, property).Cast<Component>().ToArray();
        }

        private static void SetRadius(Component perception, float radius)
        {
            perception.GetType().GetProperty("Radius").SetValue(perception, radius);
        }

        private void AssertRewards(int completedCount)
        {
            var progression = _player.GetComponent("PlayerProgression");
            Assert.That(Read<int>(progression, "Coins"), Is.EqualTo(completedCount * 10));
            Assert.That(Read<int>(progression, "Score"), Is.EqualTo(completedCount * 20));
        }

        private IEnumerator MoveTo(Vector2 position)
        {
            _player.GetComponent<Rigidbody2D>().position = position;
            yield return new WaitForFixedUpdate();
            yield return WaitForPerception();
        }

        private static IEnumerator WaitForPerception()
        {
            yield return null;
            yield return null;
        }

        private IEnumerator PressE()
        {
            SetKeys(Key.E);
            yield return null;
            yield return null;
            SetKeys();
            yield return null;
        }

        private IEnumerator WalkUntil(Key direction, Func<bool> reached)
        {
            SetKeys(direction);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!reached() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            SetKeys();
            Assert.That(reached(), Is.True, $"Player failed to reach the target while holding {direction}.");
            yield return null;
        }

        private void SetKeys(params Key[] keys)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
        }
    }
}


