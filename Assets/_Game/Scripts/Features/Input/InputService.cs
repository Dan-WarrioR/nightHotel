using System;
using NightHotel.Input;
using UnityEngine;

namespace NightHotel.Features.Input
{
    public sealed class InputService : IDisposable
    {
        private enum InputMode
        {
            None,
            Gameplay,
            UI
        }

        public MainInputMap Actions { get; } = new MainInputMap();
        public bool IsOverlayOpen { get; private set; }

        private InputMode _requestedMode;

        public void EnableGameplay()
        {
            SetRequestedMode(InputMode.Gameplay);
        }

        public void EnableUI()
        {
            SetRequestedMode(InputMode.UI);
        }

        public void DisableGameplayAndUI()
        {
            SetRequestedMode(InputMode.None);
        }

        public void SetOverlayOpen(bool isOpen)
        {
            IsOverlayOpen = isOpen;
            ApplyMode();
        }

        public void Dispose()
        {
            Actions.Disable();
            Actions.Dispose();
            SetCursorLocked(false);
        }

        private void SetRequestedMode(InputMode mode)
        {
            _requestedMode = mode;
            ApplyMode();
        }

        private void ApplyMode()
        {
            InputMode mode = IsOverlayOpen ? InputMode.UI : _requestedMode;

            switch (mode)
            {
                case InputMode.Gameplay:
                    Actions.UI.Disable();
                    Actions.Player.Enable();
                    SetCursorLocked(true);
                    break;
                case InputMode.UI:
                    Actions.Player.Disable();
                    Actions.UI.Enable();
                    SetCursorLocked(false);
                    break;
                case InputMode.None:
                    Actions.Player.Disable();
                    Actions.UI.Disable();
                    SetCursorLocked(true);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
            }
        }

        private static void SetCursorLocked(bool isLocked)
        {
            Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !isLocked;
        }
    }
}
