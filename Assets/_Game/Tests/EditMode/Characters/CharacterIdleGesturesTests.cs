using System.Collections.Generic;
using System.Linq;
using NightHotel.Features.Characters;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace NightHotel.Tests.EditMode.Characters
{
    public sealed class CharacterIdleGesturesTests
    {
        private const string PlayerPrefabPath = "Assets/_Game/Prefabs/Characters/PlayerCharacter.prefab";
        private const string HandsLayerName = "Hands";
        private const string IdleStateName = "Idle";
        private const string LocomotionStateName = "Locomotion";

        [Test]
        public void EveryGestureChainIsTaggedHumanoidStatesThatReturnToIdle()
        {
            var (gestures, controller) = LoadPlayer();
            var states = controller.layers[0].stateMachine.states.Select(child => child.state).ToList();
            Assert.That(gestures.DefaultSet, Is.Not.Null, "The player has no default idle gesture set.");
            Assert.That(gestures.DefaultSet.GestureStates, Is.Not.Empty);
            var gestureStates = AssetDatabase.FindAssets($"t:{nameof(IdleGestureSet)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<IdleGestureSet>(AssetDatabase.GUIDToAssetPath(guid)))
                .SelectMany(gestureSet => gestureSet.GestureStates)
                .Distinct();

            foreach (string gestureState in gestureStates)
            {
                var state = states.SingleOrDefault(candidate => candidate.name == gestureState);
                Assert.That(state, Is.Not.Null, $"{gestureState} is missing in {controller.name}.");
                var visited = new HashSet<AnimatorState>();

                while (state.name != IdleStateName)
                {
                    Assert.That(visited.Add(state), Is.True, $"{gestureState} loops through {state.name} and never returns to idle.");
                    Assert.That(state.tag, Is.EqualTo(CharacterIdleGestures.GestureTag), state.name);
                    var clip = state.motion as AnimationClip;
                    Assert.That(clip, Is.Not.Null, $"{state.name} has no clip.");
                    Assert.That(clip.humanMotion, Is.True, $"{clip.name} is not humanoid.");
                    Assert.That(state.transitions.Any(transition => transition.destinationState.name == LocomotionStateName && !transition.hasExitTime), Is.True, $"{state.name} cannot be interrupted by movement.");
                    var exitTransitions = state.transitions.Where(transition => transition.hasExitTime).ToList();
                    Assert.That(exitTransitions, Has.Count.EqualTo(1), $"{state.name} needs exactly one exit time transition.");
                    state = exitTransitions[0].destinationState;
                }
            }
        }

        [Test]
        public void ControllerHasTheHandsLayerThatGesturesFadeOut()
        {
            var (_, controller) = LoadPlayer();
            Assert.That(controller.layers.Any(layer => layer.name == HandsLayerName), Is.True);
        }

        private static (CharacterIdleGestures Gestures, AnimatorController Controller) LoadPlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var gestures = prefab.GetComponentInChildren<CharacterIdleGestures>(true);
            Assert.That(gestures, Is.Not.Null, "The player prefab has no idle gestures component.");
            return (gestures, (AnimatorController)gestures.GetComponent<Animator>().runtimeAnimatorController);
        }
    }
}
