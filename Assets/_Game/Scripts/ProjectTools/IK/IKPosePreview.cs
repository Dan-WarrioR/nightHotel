using System;
using System.Collections.Generic;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NightHotel.ProjectTools.IK
{
    [InitializeOnLoad]
    public static class IKPosePreview
    {
        private const int LimbCount = 4;
        private const float FullWeight = 1f;
        private const string ContainerName = "IKPosePreview";
        private static readonly Color GhostColor = new(0.3f, 0.8f, 1f, 0.35f);

        private static GameObject _container;
        private static GameObject _source;
        private static Transform _characterRoot;
        private static CharacterIK _characterIK;
        private static LimbFrame[] _frames;
        private static HumanPoseHandler _poseHandler;
        private static HumanPose _restPose;
        private static SkinnedMeshRenderer[] _renderers;
        private static Mesh[] _bakedMeshes;

        static IKPosePreview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawPreview(IKPose pose, GizmoType gizmoType)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || pose.StandPoint == null || !IsPoseSelected(pose) || !TryPrepare(IKPreviewSettings.instance.Character))
            {
                return;
            }

            _characterRoot.SetPositionAndRotation(pose.StandPoint.position, pose.StandPoint.rotation);
            _poseHandler.SetHumanPose(ref _restPose);
            Physics.SyncTransforms();
            foreach (var entry in pose.Entries)
            {
                var frame = _frames[(int)entry.Limb];
                if (entry.Target == null || frame == null)
                {
                    continue;
                }

                var goal = entry.Evaluate(IKTarget.At(entry.Target), new IKGoalContext(frame, pose), _characterIK.GetHintOffset(entry.Limb), FullWeight, FullWeight);
                IKLimbSolver.Solve(frame, goal, entry.HandPose, entry.WrapSurface, entry.Anchor);
            }

            DrawGhost();
        }

        private static bool IsPoseSelected(IKPose pose)
        {
            var selected = Selection.activeTransform;
            if (selected == null)
            {
                return false;
            }

            if (selected.IsChildOf(pose.transform) || selected == pose.StandPoint)
            {
                return true;
            }

            foreach (var entry in pose.Entries)
            {
                if (selected == entry.Target)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryPrepare(GameObject characterPrefab)
        {
            if (characterPrefab == null)
            {
                Clear();
                return false;
            }

            if (_container != null && _characterRoot != null && _source == characterPrefab)
            {
                return true;
            }

            Clear();
            var sourceIK = characterPrefab.GetComponentInChildren<CharacterIK>(true);
            var sourceAnimator = sourceIK != null ? sourceIK.GetComponent<Animator>() : null;
            if (sourceAnimator == null || sourceAnimator.avatar == null || !sourceAnimator.avatar.isHuman)
            {
                return false;
            }

            _container = new GameObject(ContainerName)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            _container.SetActive(false);
            var instance = Object.Instantiate(characterPrefab, _container.transform);
            foreach (var child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            _source = characterPrefab;
            _characterRoot = instance.transform;
            _characterIK = instance.GetComponentInChildren<CharacterIK>(true);
            var animator = _characterIK.GetComponent<Animator>();
            var getBone = CreateBoneLookup(animator);
            _frames = new LimbFrame[LimbCount];
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                LimbFrame.TryCreate(animator.transform, getBone, (AvatarIKGoal)limbIndex, out _frames[limbIndex]);
            }

            _poseHandler = new HumanPoseHandler(animator.avatar, animator.transform);
            _poseHandler.GetHumanPose(ref _restPose);
            Array.Clear(_restPose.muscles, 0, _restPose.muscles.Length);

            _renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _bakedMeshes = new Mesh[_renderers.Length];
            for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
            {
                _bakedMeshes[rendererIndex] = new Mesh
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            return true;
        }

        private static Func<HumanBodyBones, Transform> CreateBoneLookup(Animator animator)
        {
            var transformsByName = new Dictionary<string, Transform>();
            foreach (var child in animator.GetComponentsInChildren<Transform>(true))
            {
                transformsByName.TryAdd(child.name, child);
            }

            var bones = new Dictionary<HumanBodyBones, Transform>();
            foreach (HumanBone humanBone in animator.avatar.humanDescription.human)
            {
                int boneIndex = Array.IndexOf(HumanTrait.BoneName, humanBone.humanName);
                if (boneIndex >= 0 && boneIndex < (int)HumanBodyBones.LastBone && transformsByName.TryGetValue(humanBone.boneName, out var bone))
                {
                    bones[(HumanBodyBones)boneIndex] = bone;
                }
            }

            return humanBone => bones.TryGetValue(humanBone, out var bone) ? bone : null;
        }

        private static void DrawGhost()
        {
            Gizmos.color = GhostColor;
            for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
            {
                var skinnedRenderer = _renderers[rendererIndex];
                if (skinnedRenderer == null || skinnedRenderer.sharedMesh == null)
                {
                    continue;
                }

                var bakedMesh = _bakedMeshes[rendererIndex];
                skinnedRenderer.BakeMesh(bakedMesh, true);
                var rendererTransform = skinnedRenderer.transform;
                Gizmos.DrawMesh(bakedMesh, rendererTransform.position, rendererTransform.rotation, Vector3.one);
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                Clear();
            }
        }

        private static void Clear()
        {
            if (_bakedMeshes != null)
            {
                foreach (var bakedMesh in _bakedMeshes)
                {
                    if (bakedMesh != null)
                    {
                        Object.DestroyImmediate(bakedMesh);
                    }
                }
            }

            if (_container != null)
            {
                Object.DestroyImmediate(_container);
            }

            _poseHandler?.Dispose();
            _poseHandler = null;
            _container = null;
            _source = null;
            _characterRoot = null;
            _characterIK = null;
            _frames = null;
            _renderers = null;
            _bakedMeshes = null;
        }
    }
}
