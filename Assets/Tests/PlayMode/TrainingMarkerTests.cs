using System;
using System.Collections;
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
