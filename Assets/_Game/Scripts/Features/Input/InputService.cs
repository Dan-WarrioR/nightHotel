using System;
using NightHotel.Input;
using UnityEngine;

namespace NightHotel.Features.Input
{
    public sealed class InputService : IDisposable
    {
        public MainInputMap Actions { get; } = new MainInputMap();

        public void EnableGameplay()
        {
            Actions.UI.Disable();
            Actions.Player.Enable();
            SetCursorLocked(true);
        }

        public void EnableUI()
        {
            Actions.Player.Disable();
            Actions.UI.Enable();
            SetCursorLocked(false);
        }

        public void DisableGameplayAndUI()
        {
            Actions.Player.Disable();
            Actions.UI.Disable();
            SetCursorLocked(true);
        }

        public void Dispose()
        {
            Actions.Disable();
            Actions.Dispose();
            SetCursorLocked(false);
        }

        private static void SetCursorLocked(bool isLocked)
        {
            Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !isLocked;
        }
    }
}