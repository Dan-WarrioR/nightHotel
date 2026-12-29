using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.ProjectTools.Characters
{
    public sealed class HumanoidPoseWindow : EditorWindow
    {
        private enum MuscleGroup
        {
            Body,
            Head,
            LeftLeg,
            RightLeg,
            LeftArm,
            RightArm,
            LeftFingers,
            RightFingers,
        }

        private const string MenuPath = "Night Hotel/Humanoid Pose";
        private const string WindowTitle = "Humanoid Pose";
        private const string ContainerName = "HumanoidPosePreview";
        private const string UndoName = "Edit Humanoid Pose";
        private const string RootPositionPrefix = "RootT.";
        private const string RootRotationPrefix = "RootQ.";
        private const float DefaultClipLength = 1f;
        private const float MinMuscle = -1f;
        private const float MaxMuscle = 1f;
        private const float MaxRootOffset = 1.5f;
        private const float MaxRootAngle = 180f;
        private static readonly string[] AxisNames = { "x", "y", "z", "w", };
        private static readonly string[] HandSides = { "Left", "Right", };
        private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little", };
        private static readonly MuscleGroup[] EditableGroups =
        {
            MuscleGroup.Body,
            MuscleGroup.Head,
            MuscleGroup.LeftLeg,
            MuscleGroup.RightLeg,
            MuscleGroup.LeftArm,
            MuscleGroup.RightArm,
            MuscleGroup.LeftFingers,
            MuscleGroup.RightFingers,
        };

        [SerializeField] private GameObject character;
        [SerializeField] private AnimationClip clip;
        [SerializeField] private Transform anchor;
        [SerializeField] private Vector2 scrollPosition;
        [SerializeField] private List<MuscleGroup> expandedGroups = new();

        private float[] _muscles = Array.Empty<float>();
        private Vector3 _rootPosition;
        private Vector3 _rootEuler;
        private GameObject _container;
        private GameObject _previewSource;
        private HumanPoseHandler _poseHandler;
        private HumanPose _pose;
        private SkinnedMeshRenderer[] _renderers = Array.Empty<SkinnedMeshRenderer>();
        private Mesh[] _bakedMeshes = Array.Empty<Mesh>();
        private Matrix4x4[] _bakedMatrices = Array.Empty<Matrix4x4>();
        private Animator _previewAnimator;
        private readonly List<MeshRenderer> _attachments = new();
        private readonly List<Matrix4x4> _attachmentMatrices = new();
        private bool _isPoseBaked;
        private bool _isKeyframedClip;
        private GameObject _hiddenAnchor;

        [MenuItem(MenuPath)]
        private static void Open()
        {
            GetWindow<HumanoidPoseWindow>(WindowTitle);
        }

        private void OnEnable()
        {
            _muscles = new float[HumanTrait.MuscleCount];
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            Undo.undoRedoPerformed += OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload += ClearPreview;
            ReadClip();
            RebuildPose();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Undo.undoRedoPerformed -= OnUndoRedo;
            AssemblyReloadEvents.beforeAssemblyReload -= ClearPreview;
            ClearPreview();
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            character = (GameObject)EditorGUILayout.ObjectField("Character", character, typeof(GameObject), false);
            clip = (AnimationClip)EditorGUILayout.ObjectField("Clip", clip, typeof(AnimationClip), false);
            anchor = (Transform)EditorGUILayout.ObjectField("Pose At", anchor, typeof(Transform), true);
            if (EditorGUI.EndChangeCheck())
            {
                ReadClip();
                RebuildPose();
            }

            if (!clip || !character)
            {
                EditorGUILayout.HelpBox("Pick a humanoid character prefab, a muscle clip and the transform the character stands at.", MessageType.Info);
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Edit the pose outside Play mode.", MessageType.Warning);
                return;
            }

            if (_isKeyframedClip)
            {
                EditorGUILayout.HelpBox("This clip is animated with several keys. The window only edits single-pose clips, so it would flatten this one.", MessageType.Warning);
                return;
            }

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            DrawRoot();
            foreach (var group in EditableGroups)
            {
                DrawMuscleGroup(group);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawRoot()
        {
            EditorGUILayout.LabelField("Root", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            var position = new Vector3(
                EditorGUILayout.Slider("Position X", _rootPosition.x, -MaxRootOffset, MaxRootOffset),
                EditorGUILayout.Slider("Position Y", _rootPosition.y, -MaxRootOffset, MaxRootOffset),
                EditorGUILayout.Slider("Position Z", _rootPosition.z, -MaxRootOffset, MaxRootOffset));
            var euler = new Vector3(
                EditorGUILayout.Slider("Pitch", _rootEuler.x, -MaxRootAngle, MaxRootAngle),
                EditorGUILayout.Slider("Yaw", _rootEuler.y, -MaxRootAngle, MaxRootAngle),
                EditorGUILayout.Slider("Roll", _rootEuler.z, -MaxRootAngle, MaxRootAngle));
            if (!EditorGUI.EndChangeCheck())
            {
                return;
            }

            Undo.RecordObject(clip, UndoName);
            if (position != _rootPosition)
            {
                _rootPosition = position;
                for (int axis = 0; axis < 3; axis++)
                {
                    WriteConstant(RootPositionPrefix + AxisNames[axis], _rootPosition[axis]);
                }
            }

            if (euler != _rootEuler)
            {
                _rootEuler = euler;
                var rotation = Quaternion.Euler(_rootEuler);
                for (int axis = 0; axis < 4; axis++)
                {
                    WriteConstant(RootRotationPrefix + AxisNames[axis], rotation[axis]);
                }
            }

            RebuildPose();
        }

        private void DrawMuscleGroup(MuscleGroup group)
        {
            bool isExpanded = expandedGroups.Contains(group);
            bool shouldExpand = EditorGUILayout.Foldout(isExpanded, ObjectNames.NicifyVariableName(group.ToString()), true);
            if (shouldExpand != isExpanded)
            {
                if (shouldExpand)
                {
                    expandedGroups.Add(group);
                }
                else
                {
                    expandedGroups.Remove(group);
                }
            }

            if (!shouldExpand)
            {
                return;
            }

            EditorGUI.indentLevel++;
            for (int muscleIndex = 0; muscleIndex < HumanTrait.MuscleCount; muscleIndex++)
            {
                if (GetGroup(muscleIndex) != group)
                {
                    continue;
                }

                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.Slider(HumanTrait.MuscleName[muscleIndex], _muscles[muscleIndex], MinMuscle, MaxMuscle);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(clip, UndoName);
                    _muscles[muscleIndex] = value;
                    WriteConstant(ToCurveAttribute(HumanTrait.MuscleName[muscleIndex]), value);
                    RebuildPose();
                }
            }

            EditorGUI.indentLevel--;
        }

        private static MuscleGroup GetGroup(int muscleIndex)
        {
            var bone = (HumanBodyBones)HumanTrait.BoneFromMuscle(muscleIndex);
            return bone switch
            {
                HumanBodyBones.Hips or HumanBodyBones.Spine or HumanBodyBones.Chest or HumanBodyBones.UpperChest => MuscleGroup.Body,
                HumanBodyBones.Neck or HumanBodyBones.Head or HumanBodyBones.LeftEye or HumanBodyBones.RightEye or HumanBodyBones.Jaw => MuscleGroup.Head,
                HumanBodyBones.LeftUpperLeg or HumanBodyBones.LeftLowerLeg or HumanBodyBones.LeftFoot or HumanBodyBones.LeftToes => MuscleGroup.LeftLeg,
                HumanBodyBones.RightUpperLeg or HumanBodyBones.RightLowerLeg or HumanBodyBones.RightFoot or HumanBodyBones.RightToes => MuscleGroup.RightLeg,
                HumanBodyBones.LeftShoulder or HumanBodyBones.LeftUpperArm or HumanBodyBones.LeftLowerArm or HumanBodyBones.LeftHand => MuscleGroup.LeftArm,
                HumanBodyBones.RightShoulder or HumanBodyBones.RightUpperArm or HumanBodyBones.RightLowerArm or HumanBodyBones.RightHand => MuscleGroup.RightArm,
                >= HumanBodyBones.LeftThumbProximal and <= HumanBodyBones.LeftLittleDistal => MuscleGroup.LeftFingers,
                _ => MuscleGroup.RightFingers,
            };
        }

        private void ReadClip()
        {
            Array.Clear(_muscles, 0, _muscles.Length);
            _rootPosition = Vector3.zero;
            _rootEuler = Vector3.zero;
            _isKeyframedClip = false;
            if (!clip)
            {
                return;
            }

            _isKeyframedClip = IsKeyframed(clip);

            for (int muscleIndex = 0; muscleIndex < HumanTrait.MuscleCount; muscleIndex++)
            {
                _muscles[muscleIndex] = ReadConstant(ToCurveAttribute(HumanTrait.MuscleName[muscleIndex]), 0f);
            }

            for (int axis = 0; axis < 3; axis++)
            {
                _rootPosition[axis] = ReadConstant(RootPositionPrefix + AxisNames[axis], 0f);
            }

            var rotation = new Quaternion(
                ReadConstant(RootRotationPrefix + AxisNames[0], 0f),
                ReadConstant(RootRotationPrefix + AxisNames[1], 0f),
                ReadConstant(RootRotationPrefix + AxisNames[2], 0f),
                ReadConstant(RootRotationPrefix + AxisNames[3], 1f));
            _rootEuler = NormalizeEuler(rotation.normalized.eulerAngles);
        }

        private static bool IsKeyframed(AnimationClip source)
        {
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                var keys = AnimationUtility.GetEditorCurve(source, binding).keys;
                for (int keyIndex = 1; keyIndex < keys.Length; keyIndex++)
                {
                    if (!Mathf.Approximately(keys[keyIndex].value, keys[0].value))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static Vector3 NormalizeEuler(Vector3 euler)
        {
            return new Vector3(Mathf.DeltaAngle(0f, euler.x), Mathf.DeltaAngle(0f, euler.y), Mathf.DeltaAngle(0f, euler.z));
        }

        private float ReadConstant(string attribute, float fallback)
        {
            var curve = AnimationUtility.GetEditorCurve(clip, CreateBinding(attribute));
            return curve != null && curve.length > 0 ? curve.Evaluate(0f) : fallback;
        }

        private void WriteConstant(string attribute, float value)
        {
            float length = clip.length > 0f ? clip.length : DefaultClipLength;
            AnimationUtility.SetEditorCurve(clip, CreateBinding(attribute), AnimationCurve.Constant(0f, length, value));
        }

        private static string ToCurveAttribute(string muscleName)
        {
            foreach (string side in HandSides)
            {
                foreach (string finger in FingerNames)
                {
                    string prefix = side + " " + finger + " ";
                    if (muscleName.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        return side + "Hand." + finger + "." + muscleName.Substring(prefix.Length);
                    }
                }
            }

            return muscleName;
        }

        private static EditorCurveBinding CreateBinding(string attribute)
        {
            return EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), attribute);
        }

        private void OnUndoRedo()
        {
            ReadClip();
            RebuildPose();
            Repaint();
        }

        private void RebuildPose()
        {
            _isPoseBaked = false;
            if (clip && anchor && PreparePreview())
            {
                _pose.bodyPosition = _rootPosition;
                _pose.bodyRotation = Quaternion.Euler(_rootEuler);
                Array.Copy(_muscles, _pose.muscles, _muscles.Length);
                _poseHandler.SetHumanPose(ref _pose);
                for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
                {
                    var skinnedRenderer = _renderers[rendererIndex];
                    skinnedRenderer.BakeMesh(_bakedMeshes[rendererIndex], true);
                    var rendererTransform = skinnedRenderer.transform;
                    _bakedMatrices[rendererIndex] = Matrix4x4.TRS(rendererTransform.position, rendererTransform.rotation, Vector3.one);
                }

                CollectAttachments();
                _isPoseBaked = true;
                HideAnchor(anchor.gameObject);
            }
            else
            {
                ShowAnchor();
            }

            SceneView.RepaintAll();
        }

        private void HideAnchor(GameObject target)
        {
            if (_hiddenAnchor == target)
            {
                return;
            }

            ShowAnchor();
            SceneVisibilityManager.instance.Hide(target, true);
            _hiddenAnchor = target;
        }

        private void ShowAnchor()
        {
            if (_hiddenAnchor)
            {
                SceneVisibilityManager.instance.Show(_hiddenAnchor, true);
            }

            _hiddenAnchor = null;
        }

        private bool PreparePreview()
        {
            if (_container && _previewSource == character)
            {
                return true;
            }

            ClearPreview();
            var sourceAnimator = character.GetComponentInChildren<Animator>(true);
            if (!sourceAnimator || !sourceAnimator.avatar || !sourceAnimator.avatar.isHuman)
            {
                return false;
            }

            _container = new GameObject(ContainerName)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            _container.SetActive(false);
            var instance = Instantiate(character, _container.transform);
            foreach (var child in instance.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = instance.GetComponentInChildren<Animator>(true);
            var previewModel = animator.transform;
            _previewAnimator = animator;
            _previewSource = character;
            _poseHandler = new HumanPoseHandler(animator.avatar, previewModel);
            _pose = new HumanPose();
            _poseHandler.GetHumanPose(ref _pose);
            var renderers = new List<SkinnedMeshRenderer>();
            foreach (var skinnedRenderer in previewModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinnedRenderer.sharedMesh)
                {
                    renderers.Add(skinnedRenderer);
                }
            }

            _renderers = renderers.ToArray();
            _bakedMeshes = new Mesh[_renderers.Length];
            _bakedMatrices = new Matrix4x4[_renderers.Length];
            for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
            {
                _bakedMeshes[rendererIndex] = new Mesh
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
            }

            return true;
        }

        private void CollectAttachments()
        {
            _attachments.Clear();
            _attachmentMatrices.Clear();
            var anchorAnimator = anchor.GetComponentInChildren<Animator>(true);
            if (!anchorAnimator || !anchorAnimator.avatar || !anchorAnimator.avatar.isHuman)
            {
                return;
            }

            var bonesByTransform = new Dictionary<Transform, HumanBodyBones>();
            for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
            {
                var boneTransform = anchorAnimator.GetBoneTransform(bone);
                if (boneTransform)
                {
                    bonesByTransform[boneTransform] = bone;
                }
            }

            foreach (var meshRenderer in anchor.GetComponentsInChildren<MeshRenderer>(true))
            {
                var bone = meshRenderer.transform.parent;
                while (bone && !bonesByTransform.ContainsKey(bone))
                {
                    bone = bone.parent;
                }

                var previewBone = bone ? _previewAnimator.GetBoneTransform(bonesByTransform[bone]) : null;
                if (!previewBone || !meshRenderer.TryGetComponent(out MeshFilter meshFilter) || !meshFilter.sharedMesh)
                {
                    continue;
                }

                _attachments.Add(meshRenderer);
                _attachmentMatrices.Add(previewBone.localToWorldMatrix * bone.worldToLocalMatrix * meshRenderer.localToWorldMatrix);
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderCamera)
        {
            if (!_isPoseBaked || !anchor || renderCamera.cameraType != CameraType.SceneView)
            {
                return;
            }

            var anchorMatrix = Matrix4x4.TRS(anchor.position, Quaternion.Euler(0f, anchor.eulerAngles.y, 0f), Vector3.one);
            for (int attachmentIndex = 0; attachmentIndex < _attachments.Count; attachmentIndex++)
            {
                var meshRenderer = _attachments[attachmentIndex];
                if (!meshRenderer || !meshRenderer.TryGetComponent(out MeshFilter meshFilter))
                {
                    continue;
                }

                var materials = meshRenderer.sharedMaterials;
                var mesh = meshFilter.sharedMesh;
                int subMeshCount = Mathf.Min(mesh.subMeshCount, materials.Length);
                for (int subMeshIndex = 0; subMeshIndex < subMeshCount; subMeshIndex++)
                {
                    if (materials[subMeshIndex])
                    {
                        Graphics.DrawMesh(mesh, anchorMatrix * _attachmentMatrices[attachmentIndex], materials[subMeshIndex], meshRenderer.gameObject.layer, renderCamera, subMeshIndex);
                    }
                }
            }

            for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
            {
                var skinnedRenderer = _renderers[rendererIndex];
                var materials = skinnedRenderer.sharedMaterials;
                var matrix = anchorMatrix * _bakedMatrices[rendererIndex];
                var bakedMesh = _bakedMeshes[rendererIndex];
                int subMeshCount = Mathf.Min(bakedMesh.subMeshCount, materials.Length);
                for (int subMeshIndex = 0; subMeshIndex < subMeshCount; subMeshIndex++)
                {
                    if (materials[subMeshIndex])
                    {
                        Graphics.DrawMesh(bakedMesh, matrix, materials[subMeshIndex], skinnedRenderer.gameObject.layer, renderCamera, subMeshIndex);
                    }
                }
            }
        }

        private void ClearPreview()
        {
            foreach (var bakedMesh in _bakedMeshes)
            {
                if (bakedMesh)
                {
                    DestroyImmediate(bakedMesh);
                }
            }

            if (_container)
            {
                DestroyImmediate(_container);
            }

            ShowAnchor();
            _poseHandler?.Dispose();
            _poseHandler = null;
            _previewAnimator = null;
            _attachments.Clear();
            _attachmentMatrices.Clear();
            _container = null;
            _previewSource = null;
            _renderers = Array.Empty<SkinnedMeshRenderer>();
            _bakedMeshes = Array.Empty<Mesh>();
            _bakedMatrices = Array.Empty<Matrix4x4>();
            _isPoseBaked = false;
        }
    }
}
