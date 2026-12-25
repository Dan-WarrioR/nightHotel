using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UniGLTF;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NightHotel.Features.Characters
{
    [ExecuteAlways]
    [RequireComponent(typeof(Vrm10Instance))]
    public sealed class CharacterFirstPersonView : MonoBehaviour
    {
#if UNITY_EDITOR
        private readonly struct EditorPreviewRenderer
        {
            public EditorPreviewRenderer(Renderer renderer, int runtimeLayer, bool hasShadowCopy)
            {
                Renderer = renderer;
                RuntimeLayer = runtimeLayer;
                HasShadowCopy = hasShadowCopy;
            }

            public Renderer Renderer { get; }
            public int RuntimeLayer { get; }
            public bool HasShadowCopy { get; }
        }

        private readonly struct HiddenRenderer
        {
            public HiddenRenderer(Renderer renderer)
            {
                Renderer = renderer;
                ShadowCastingMode = renderer.shadowCastingMode;
            }

            public Renderer Renderer { get; }
            public ShadowCastingMode ShadowCastingMode { get; }
        }
#endif

        private const string ShadowObjectPrefix = "_shadow_";

        [SerializeField, Required] private Vrm10Instance vrmInstance;

        private readonly List<Mesh> _headlessMeshes = new();
#if UNITY_EDITOR
        private readonly List<EditorPreviewRenderer> _editorPreviewRenderers = new();
        private readonly List<HiddenRenderer> _hiddenRenderers = new();
        private readonly List<Object> _editorPreviewObjects = new();
        private int _editorPreviewShadowLayer;
#endif

#if UNITY_EDITOR
        private void OnValidate()
        {
            vrmInstance ??= GetComponent<Vrm10Instance>();
        }
#endif

        private void Awake()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            SetupAsync().Forget();
        }

#if UNITY_EDITOR
        private void OnEnable()
        {
            if (Application.isPlaying || !gameObject.scene.IsValid())
            {
                return;
            }

            CreateEditorPreview();
            RenderPipelineManager.beginCameraRendering += ApplyEditorPreview;
            RenderPipelineManager.endCameraRendering += RestoreEditorPreview;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= ApplyEditorPreview;
            RenderPipelineManager.endCameraRendering -= RestoreEditorPreview;
            DestroyEditorPreview();
        }
#endif

        private void OnDestroy()
        {
            foreach (var headlessMesh in _headlessMeshes)
            {
                Destroy(headlessMesh);
            }
        }

        private async UniTaskVoid SetupAsync()
        {
            int firstPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetFirstPersonOnlyLayer(null);
            int thirdPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetThirdPersonOnlyLayer(null);
            var head = vrmInstance.Humanoid.Head;
            var awaitCaller = new ImmediateCaller();

            foreach (RendererFirstPersonFlags flags in vrmInstance.Vrm.FirstPerson.Renderers)
            {
                var targetRenderer = flags.GetRenderer(vrmInstance.transform);
                switch (flags.FirstPersonFlag)
                {
                    case FirstPersonType.thirdPersonOnly:
                        HideFromPlayerCamera(targetRenderer, thirdPersonOnlyLayer, firstPersonOnlyLayer);
                        break;
                    case FirstPersonType.firstPersonOnly:
                        targetRenderer.gameObject.layer = firstPersonOnlyLayer;
                        break;
                    case FirstPersonType.auto when targetRenderer is SkinnedMeshRenderer skinnedRenderer:
                        var headlessRenderer = await VRM10ObjectFirstPerson.CreateHeadlessMeshAsync(skinnedRenderer, head, awaitCaller);
                        if (headlessRenderer != null)
                        {
                            HideFromPlayerCamera(skinnedRenderer, thirdPersonOnlyLayer, firstPersonOnlyLayer);
                            headlessRenderer.gameObject.layer = firstPersonOnlyLayer;
                            headlessRenderer.transform.SetParent(skinnedRenderer.transform, false);
                            headlessRenderer.localBounds = skinnedRenderer.localBounds;
                            headlessRenderer.updateWhenOffscreen = skinnedRenderer.updateWhenOffscreen;
                            headlessRenderer.shadowCastingMode = ShadowCastingMode.Off;
                            headlessRenderer.enabled = true;
                            _headlessMeshes.Add(headlessRenderer.sharedMesh);
                        }

                        break;
                    case FirstPersonType.auto when targetRenderer.transform.IsChildOf(head):
                        HideFromPlayerCamera(targetRenderer, thirdPersonOnlyLayer, firstPersonOnlyLayer);
                        break;
                }
            }
        }

        private static void HideFromPlayerCamera(Renderer sourceRenderer, int thirdPersonOnlyLayer, int firstPersonOnlyLayer)
        {
            sourceRenderer.gameObject.layer = thirdPersonOnlyLayer;
            if (sourceRenderer.shadowCastingMode == ShadowCastingMode.Off)
            {
                return;
            }

            var shadowObject = new GameObject(ShadowObjectPrefix + sourceRenderer.name) { layer = firstPersonOnlyLayer };
            shadowObject.transform.SetParent(sourceRenderer.transform, false);
            Renderer shadowRenderer;
            if (sourceRenderer is SkinnedMeshRenderer sourceSkinnedRenderer)
            {
                var shadowSkinnedRenderer = shadowObject.AddComponent<SkinnedMeshRenderer>();
                shadowSkinnedRenderer.sharedMesh = sourceSkinnedRenderer.sharedMesh;
                shadowSkinnedRenderer.bones = sourceSkinnedRenderer.bones;
                shadowSkinnedRenderer.rootBone = sourceSkinnedRenderer.rootBone;
                shadowSkinnedRenderer.localBounds = sourceSkinnedRenderer.localBounds;
                shadowSkinnedRenderer.updateWhenOffscreen = sourceSkinnedRenderer.updateWhenOffscreen;
                shadowRenderer = shadowSkinnedRenderer;
            }
            else if (sourceRenderer.TryGetComponent(out MeshFilter sourceMeshFilter))
            {
                shadowObject.AddComponent<MeshFilter>().sharedMesh = sourceMeshFilter.sharedMesh;
                shadowRenderer = shadowObject.AddComponent<MeshRenderer>();
            }
            else
            {
                Destroy(shadowObject);
                return;
            }

            shadowRenderer.sharedMaterials = sourceRenderer.sharedMaterials;
            shadowRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

#if UNITY_EDITOR
        private void CreateEditorPreview()
        {
            int firstPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetFirstPersonOnlyLayer(null);
            int thirdPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetThirdPersonOnlyLayer(null);
            _editorPreviewShadowLayer = firstPersonOnlyLayer;
            var head = vrmInstance.Humanoid.Head;
            if (!head)
            {
                return;
            }

            var awaitCaller = new ImmediateCaller();
            foreach (RendererFirstPersonFlags flags in vrmInstance.Vrm.FirstPerson.Renderers)
            {
                var targetRenderer = flags.GetRenderer(vrmInstance.transform);
                if (!targetRenderer)
                {
                    continue;
                }

                switch (flags.FirstPersonFlag)
                {
                    case FirstPersonType.thirdPersonOnly:
                        _editorPreviewRenderers.Add(new EditorPreviewRenderer(targetRenderer, thirdPersonOnlyLayer, true));
                        break;
                    case FirstPersonType.firstPersonOnly:
                        _editorPreviewRenderers.Add(new EditorPreviewRenderer(targetRenderer, firstPersonOnlyLayer, false));
                        break;
                    case FirstPersonType.auto when targetRenderer is SkinnedMeshRenderer skinnedRenderer:
                        var headlessTask = VRM10ObjectFirstPerson.CreateHeadlessMeshAsync(skinnedRenderer, head, awaitCaller);
                        Debug.Assert(headlessTask.IsCompleted, "Headless mesh creation must finish synchronously with ImmediateCaller.", this);
                        var headlessRenderer = headlessTask.Result;
                        if (!headlessRenderer)
                        {
                            break;
                        }

                        var headlessObject = headlessRenderer.gameObject;
                        headlessObject.hideFlags = HideFlags.HideAndDontSave;
                        headlessObject.layer = firstPersonOnlyLayer;
                        headlessRenderer.sharedMesh.hideFlags = HideFlags.HideAndDontSave;
                        SceneManager.MoveGameObjectToScene(headlessObject, gameObject.scene);
                        headlessRenderer.updateWhenOffscreen = skinnedRenderer.updateWhenOffscreen;
                        headlessRenderer.shadowCastingMode = ShadowCastingMode.Off;
                        headlessRenderer.enabled = true;
                        _editorPreviewObjects.Add(headlessObject);
                        _editorPreviewObjects.Add(headlessRenderer.sharedMesh);
                        _editorPreviewRenderers.Add(new EditorPreviewRenderer(skinnedRenderer, thirdPersonOnlyLayer, true));
                        break;
                    case FirstPersonType.auto when targetRenderer.transform.IsChildOf(head):
                        _editorPreviewRenderers.Add(new EditorPreviewRenderer(targetRenderer, thirdPersonOnlyLayer, true));
                        break;
                }
            }
        }

        private void ApplyEditorPreview(ScriptableRenderContext context, Camera renderingCamera)
        {
            RestoreEditorPreview(context, renderingCamera);
            int cullingMask = renderingCamera.cullingMask;
            bool rendersShadowCopies = (cullingMask & (1 << _editorPreviewShadowLayer)) != 0;
            foreach (var preview in _editorPreviewRenderers)
            {
                if (!preview.Renderer || (cullingMask & (1 << preview.RuntimeLayer)) != 0)
                {
                    continue;
                }

                _hiddenRenderers.Add(new HiddenRenderer(preview.Renderer));
                if (preview.HasShadowCopy && rendersShadowCopies && preview.Renderer.shadowCastingMode != ShadowCastingMode.Off)
                {
                    preview.Renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else
                {
                    preview.Renderer.forceRenderingOff = true;
                }
            }
        }

        private void RestoreEditorPreview(ScriptableRenderContext context, Camera renderingCamera)
        {
            foreach (var hidden in _hiddenRenderers)
            {
                if (!hidden.Renderer)
                {
                    continue;
                }

                hidden.Renderer.shadowCastingMode = hidden.ShadowCastingMode;
                hidden.Renderer.forceRenderingOff = false;
            }

            _hiddenRenderers.Clear();
        }

        private void DestroyEditorPreview()
        {
            RestoreEditorPreview(default, null);
            _editorPreviewRenderers.Clear();
            foreach (var previewObject in _editorPreviewObjects)
            {
                if (previewObject)
                {
                    DestroyImmediate(previewObject);
                }
            }

            _editorPreviewObjects.Clear();
        }
#endif
    }
}
