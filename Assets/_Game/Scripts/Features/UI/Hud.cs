using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UIElements;

namespace NightHotel.Features.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class Hud : MonoBehaviour
    {
        private const string CrosshairElementName = "crosshair";

        [SerializeField, Required, FoldoutGroup("References")] private UIDocument document;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;

        private Crosshair _crosshair;

#if UNITY_EDITOR
        private void OnValidate()
        {
            document ??= GetComponent<UIDocument>();
        }
#endif

        private void OnEnable()
        {
            _crosshair = new Crosshair(document.rootVisualElement.Q(CrosshairElementName), eventBus);
        }

        private void OnDisable()
        {
            _crosshair.Dispose();
            _crosshair = null;
        }
    }
}
