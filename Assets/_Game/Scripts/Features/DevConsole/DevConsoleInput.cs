using DanWRTools.DevConsole;
using NightHotel.Features.Input;
using NightHotel.Input;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    [RequireComponent(typeof(DevConsoleView))]
    public sealed class DevConsoleInput : MonoBehaviour
    {
        [SerializeField, Required] private DevConsoleView view;

        private InputService _inputService;

#if UNITY_EDITOR
        private void OnValidate()
        {
            view ??= GetComponent<DevConsoleView>();
        }
#endif

        [Inject]
        public void Construct(InputService inputService, IObjectResolver resolver)
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }

            foreach (ConsoleCommandBase command in view.Console.Commands)
            {
                resolver.Inject(command);
            }

            _inputService = inputService;
            MainInputMap.ConsoleActions consoleActions = _inputService.Actions.Console;
            consoleActions.Toggle.performed += OnTogglePerformed;
            consoleActions.Enable();
            view.Opened += OnOpened;
            view.Closed += OnClosed;
        }

        private void OnDestroy()
        {
            if (_inputService == null)
            {
                return;
            }

            _inputService.Actions.Console.Toggle.performed -= OnTogglePerformed;
            view.Opened -= OnOpened;
            view.Closed -= OnClosed;
        }

        private void OnTogglePerformed(InputAction.CallbackContext context)
        {
            view.Toggle();
        }

        private void OnOpened()
        {
            _inputService.SetOverlayOpen(true);
        }

        private void OnClosed()
        {
            _inputService.SetOverlayOpen(false);
        }
    }
}
