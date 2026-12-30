using NightHotel.GameData.DialogueSystem;
using UnityEditor;
using UnityEngine.UIElements;

namespace NightHotel.Features.DialogueSystem.Editor
{
    [CustomEditor(typeof(Dialogue))]
    public sealed class DialogueInspector : UnityEditor.Editor
    {
        private const float ButtonHeight = 30f;

        public override VisualElement CreateInspectorGUI()
        {
            var dialogue = (Dialogue)target;
            var root = new VisualElement();
            var openButton = new Button(() => DialogueGraphWindow.Open(dialogue))
            {
                text = "Open Dialogue Graph",
            };
            openButton.style.height = ButtonHeight;
            root.Add(openButton);
            return root;
        }
    }
}
