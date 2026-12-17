using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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
            CollectionAssert.AreEquivalent(new[] { training, square, meadow }, Perceived(perception));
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
            CollectionAssert.AreEquivalent(objectives, Perceived(perception));

            var observer = new GameObject("Independent Perception");
            observer.transform.position = south.transform.position;
            var secondPerception = observer.AddComponent(perception.GetType());
            SetRadius(secondPerception, 1f);
            yield return WaitForPerception();
            CollectionAssert.AreEquivalent(new[] { south }, Perceived(secondPerception));
            CollectionAssert.AreEquivalent(objectives, Perceived(perception));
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
            CollectionAssert.AreEquivalent(new[] { training, square, meadow, south }, Perceived(perception));
            AssertRewards(0);

            SetRadius(perception, 10f);
            yield return WaitForPerception();
            Assert.That(south.GetComponent<SpriteRenderer>().enabled, Is.False);
            // The world lifecycle can complete a hidden objective independently of player input.
            var progression = _player.GetComponent("PlayerProgression");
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
            Assert.That(Perceived(perception), Has.Member(training));
            yield return PressE();
            AssertRewards(0);

            // A trigger can overlap the query while its objective centre remains out of range.
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.9f);
            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(0);

            SetRadius(perception, 0.25f);
            yield return MoveTo((Vector2)training.transform.position + Vector2.left * 0.5f);
            Assert.That(training.GetComponent<SpriteRenderer>().enabled, Is.False);
            yield return PressE();
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(0);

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
            yield return PressE();
            Assert.That(Read<object>(square, "State").ToString(), Is.EqualTo("Completed"));
            Assert.That(Read<bool>(training, "IsAvailable"), Is.True);
            AssertRewards(1);
        }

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
