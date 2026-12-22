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
            CollectionAssert.AreEquivalent(new[] { training, square, meadow, delivery }, Perceived(perception));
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
            CollectionAssert.AreEquivalent(objectives.Append(delivery), Perceived(perception));

            var observer = new GameObject("Independent Perception");
            observer.transform.position = south.transform.position;
            var secondPerception = observer.AddComponent(perception.GetType());
            SetRadius(secondPerception, 1f);
            yield return WaitForPerception();
            CollectionAssert.AreEquivalent(new[] { south }, Perceived(secondPerception));
            CollectionAssert.AreEquivalent(objectives.Append(delivery), Perceived(perception));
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
            CollectionAssert.AreEquivalent(new[] { training, square, meadow, south, delivery }, Perceived(perception));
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
