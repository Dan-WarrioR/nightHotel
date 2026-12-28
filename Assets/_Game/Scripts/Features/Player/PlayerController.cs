using System;
using NightHotel.Features.Characters;
using NightHotel.Features.Input;
using NightHotel.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace NightHotel.Features.Player
{
    public sealed class PlayerController : IStartable, ITickable, IDisposable
    {
        private const float MouseDegreesPerPixel = 0.1f;
        private const float GamepadDegreesPerSecond = 180f;

        private readonly InputService _inputService;
        private readonly Character _character;
        private readonly PlayerLink _playerLink;
        private Vector2 _moveInput;
        private Vector2 _lookInput;
        private bool _isLookFromPointer;

        public PlayerController(InputService inputService, Character character, PlayerLink playerLink)
        {
            _inputService = inputService;
            _character = character;
            _playerLink = playerLink;
        }

        public void Start()
        {
            _playerLink.Attach(_character);
            var playerActions = _inputService.Actions.Player;
            playerActions.Move.performed += OnMove;
            playerActions.Move.canceled += OnMove;
            playerActions.Look.performed += OnLook;
            playerActions.Look.canceled += OnLook;
            playerActions.Sprint.performed += OnSprint;
            playerActions.Sprint.canceled += OnSprint;
            playerActions.Crouch.performed += OnCrouch;
            playerActions.Interact.performed += OnInteract;
            playerActions.Flashlight.performed += OnFlashlight;
        }

        public void Tick()
        {
            ApplyLook();
            if (_inputService.Actions.Player.Move.enabled && !_character.Seating.IsSeated)
            {
                ApplyMoveDirection();
            }
        }

        public void Dispose()
        {
            _playerLink.Detach(_character);
            var playerActions = _inputService.Actions.Player;
            playerActions.Move.performed -= OnMove;
            playerActions.Move.canceled -= OnMove;
            playerActions.Look.performed -= OnLook;
            playerActions.Look.canceled -= OnLook;
            playerActions.Sprint.performed -= OnSprint;
            playerActions.Sprint.canceled -= OnSprint;
            playerActions.Crouch.performed -= OnCrouch;
            playerActions.Interact.performed -= OnInteract;
            playerActions.Flashlight.performed -= OnFlashlight;
        }

        private void OnMove(InputAction.CallbackContext context)
        {
            _moveInput = context.ReadValue<Vector2>();
        }

        private void OnLook(InputAction.CallbackContext context)
        {
            _lookInput = context.ReadValue<Vector2>();
            _isLookFromPointer = context.control?.device is Pointer;
        }

        private void OnSprint(InputAction.CallbackContext context)
        {
            _character.Movement.SetSprint(context.performed);
        }

        private void OnCrouch(InputAction.CallbackContext context)
        {
            if (_character.Seating.IsSeated)
            {
                return;
            }

            _character.Movement.ToggleCrouch();
        }

        private void OnInteract(InputAction.CallbackContext context)
        {
            if (_character.HeldItem.IsBusy)
            {
                return;
            }

            if (!_character.Interactor.TryInteract() && !_character.HeldItem.TryUse(_character))
            {
                _character.HeldItem.ReturnToRest();
            }
        }

        private void OnFlashlight(InputAction.CallbackContext context)
        {
            if (_character.TryGetFlashlight(out var flashlight))
            {
                flashlight.Toggle();
            }
        }

        private void ApplyLook()
        {
            if (_lookInput == Vector2.zero)
            {
                return;
            }

            Vector2 lookDegrees = _isLookFromPointer
                ? _lookInput * MouseDegreesPerPixel
                : _lookInput * (GamepadDegreesPerSecond * Time.deltaTime);
            _character.Look.AddRotation(lookDegrees.x, lookDegrees.y);
        }

        private void ApplyMoveDirection()
        {
            var characterTransform = _character.transform;
            _character.Movement.SetMoveDirection(characterTransform.right * _moveInput.x + characterTransform.forward * _moveInput.y);
        }
    }
}