using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NightHotel.Tests.EditMode.Characters
{
    public sealed class StoryCharacterAnimatorTests
    {
        private const string PrefabFolder = "Assets/_Game/Prefabs/Characters/";
        private const int BaseLayerIndex = 0;
        private const float FrameSeconds = 1f / 30f;
        private const float IdleSeconds = 90f;
        private const float BlendSeconds = 1f;
        private const float WalkSpeed = 0.6f;
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");

        private GameObject _character;
        private Animator _animator;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_character);
        }

        [TestCase("Yuki", "Glance", "Yawn")]
        [TestCase("Mira", "ApronAdjust")]
        public void IdleCharacterPlaysEveryGestureAndReturnsToIdle(string prefabName, params string[] gestures)
        {
            Spawn(prefabName);
            var pending = new HashSet<string>(gestures);
            bool isIdleAfterGestures = false;

            for (float time = 0f; time < IdleSeconds; time += FrameSeconds)
            {
                _animator.Update(FrameSeconds);
                var state = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);
                pending.RemoveWhere(gesture => state.IsName(gesture));
                isIdleAfterGestures |= pending.Count == 0 && state.IsName("Idle");
            }

            Assert.That(pending, Is.Empty, "Some gestures never played.");
            Assert.That(isIdleAfterGestures, Is.True, "The character did not return to idle.");
        }

        [TestCase("Yuki")]
        [TestCase("Mira")]
        public void CharacterWalksWhileMovingAndStopsAfterwards(string prefabName)
        {
            Spawn(prefabName);

            _animator.SetFloat(MoveZHash, WalkSpeed);
            Simulate(BlendSeconds);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).IsName("Walk"), Is.True, "Movement did not start the walk.");

            _animator.SetFloat(MoveZHash, 0f);
            Simulate(BlendSeconds);
            Assert.That(_animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).IsName("Idle"), Is.True, "Stopping did not return to idle.");
        }

        private void Spawn(string prefabName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}{prefabName}.prefab");
            Assert.That(prefab, Is.Not.Null, $"{prefabName} prefab is missing.");
            _character = Object.Instantiate(prefab);
            _animator = _character.GetComponent<Animator>();
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.Rebind();
        }

        private void Simulate(float seconds)
        {
            for (float time = 0f; time < seconds; time += FrameSeconds)
            {
                _animator.Update(FrameSeconds);
            }
        }
    }
}
