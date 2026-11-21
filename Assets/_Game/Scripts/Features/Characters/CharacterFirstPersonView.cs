using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UniGLTF;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Vrm10Instance))]
    public sealed class CharacterFirstPersonView : MonoBehaviour
    {
        private const string ShadowObjectPrefix = "_shadow_";

        [SerializeField, Required] private Vrm10Instance vrmInstance;

        private readonly List<Mesh> _headlessMeshes = new();

#if UNITY_EDITOR
        private void OnValidate()
        {
            vrmInstance ??= GetComponent<Vrm10Instance>();
        }
#endif

        private void Awake()
        {
            SetupAsync().Forget();
        }

        private void OnDestroy()
        {
            foreach (Mesh headlessMesh in _headlessMeshes)
            {
                Destroy(headlessMesh);
            }
        }

        private async UniTaskVoid SetupAsync()
        {
            int firstPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetFirstPersonOnlyLayer(null);
            int thirdPersonOnlyLayer = Vrm10FirstPersonLayerSettings.GetThirdPersonOnlyLayer(null);
            Transform head = vrmInstance.Humanoid.Head;
            var awaitCaller = new ImmediateCaller();

            foreach (RendererFirstPersonFlags flags in vrmInstance.Vrm.FirstPerson.Renderers)
            {
                Renderer targetRenderer = flags.GetRenderer(vrmInstance.transform);
                switch (flags.FirstPersonFlag)
                {
                    case FirstPersonType.thirdPersonOnly:
                        HideFromPlayerCamera(targetRenderer, thirdPersonOnlyLayer, firstPersonOnlyLayer);
                        break;
                    case FirstPersonType.firstPersonOnly:
                        targetRenderer.gameObject.layer = firstPersonOnlyLayer;
                        break;
                    case FirstPersonType.auto when targetRenderer is SkinnedMeshRenderer skinnedRenderer:
                        SkinnedMeshRenderer headlessRenderer = await VRM10ObjectFirstPerson.CreateHeadlessMeshAsync(skinnedRenderer, head, awaitCaller);
                        if (headlessRenderer != null)
                        {
                            HideFromPlayerCamera(skinnedRenderer, thirdPersonOnlyLayer, firstPersonOnlyLayer);
                            headlessRenderer.gameObject.layer = firstPersonOnlyLayer;
                            headlessRenderer.transform.SetParent(skinnedRenderer.transform, false);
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
    }
}