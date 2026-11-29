using NightHotel.Features.Rendering;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    [DisallowMultipleComponent]
    public sealed class InteractionOutline : MonoBehaviour, IInteractionFocusListener
    {
        [SerializeField, Required, FoldoutGroup("References")] private Renderer[] renderers = System.Array.Empty<Renderer>();

        private uint _outlineMask;
        private bool _isOutlined;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (renderers.Length == 0)
            {
                renderers = GetComponentsInChildren<Renderer>();
            }
        }
#endif

        public void OnFocusStarted()
        {
            SetOutlined(true);
        }

        public void OnFocusEnded()
        {
            SetOutlined(false);
        }

        private void Awake()
        {
            _outlineMask = OutlineRendererFeature.GetRenderingLayerMask();
        }

        private void OnDisable()
        {
            SetOutlined(false);
        }

        private void SetOutlined(bool isOutlined)
        {
            if (_isOutlined == isOutlined)
            {
                return;
            }

            _isOutlined = isOutlined;
            foreach (Renderer outlinedRenderer in renderers)
            {
                if (outlinedRenderer == null)
                {
                    continue;
                }

                outlinedRenderer.renderingLayerMask = isOutlined
                    ? outlinedRenderer.renderingLayerMask | _outlineMask
                    : outlinedRenderer.renderingLayerMask & ~_outlineMask;
            }

            if (isOutlined)
            {
                OutlineRendererFeature.AddActiveOutline();
            }
            else
            {
                OutlineRendererFeature.RemoveActiveOutline();
            }
        }
    }
}
