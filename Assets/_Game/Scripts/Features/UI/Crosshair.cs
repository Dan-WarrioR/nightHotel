using System;
using NightHotel.GameData.Tags;
using UnityEngine.UIElements;

namespace NightHotel.Features.UI
{
    public sealed class Crosshair : IDisposable
    {
        private const string FocusedClassName = "crosshair--focused";

        private readonly VisualElement _element;
        private readonly GameTagEventBusAsset _eventBus;

        public Crosshair(VisualElement element, GameTagEventBusAsset eventBus)
        {
            _element = element ?? throw new ArgumentNullException(nameof(element));
            _eventBus = eventBus;
            _eventBus.AddListener(GameTag.Interaction_Focus_Started, OnFocusStarted);
            _eventBus.AddListener(GameTag.Interaction_Focus_Ended, OnFocusEnded);
        }

        public void Dispose()
        {
            _eventBus.RemoveListener(GameTag.Interaction_Focus_Started, OnFocusStarted);
            _eventBus.RemoveListener(GameTag.Interaction_Focus_Ended, OnFocusEnded);
        }

        private void OnFocusStarted()
        {
            _element.AddToClassList(FocusedClassName);
        }

        private void OnFocusEnded()
        {
            _element.RemoveFromClassList(FocusedClassName);
        }
    }
}
