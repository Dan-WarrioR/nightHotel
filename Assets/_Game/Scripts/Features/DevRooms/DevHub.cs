using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core;
using NightHotel.Features.Characters;
using NightHotel.Features.SceneManagement;
using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms
{
    public sealed class DevHub : MonoBehaviour
    {
        [Serializable]
        public sealed class Room
        {
            [SerializeField] private string name;
            [SerializeField] private SceneReference scene;

            public string Name => name;
            public SceneReference Scene => scene;
        }

        [SerializeField, Required, FoldoutGroup("References")] private CharacterController playerController;
        [SerializeField, Required, FoldoutGroup("References")] private Character player;
        [SerializeField, Required, FoldoutGroup("References")] private Transform hubSpawn;
        [SerializeField] private List<Room> rooms = new();

        public IReadOnlyList<Room> Rooms => rooms;
        public Character Player => player;

        private SceneLoader _sceneLoader;
        private DevHubLink _link;
        private Room _currentRoom;
        private DevTeleportPad _returnPad;
        private bool _isTravelling;

        [Inject]
        public void Construct(SceneLoader sceneLoader, DevHubLink link)
        {
            _sceneLoader = sceneLoader;
            _link = link;
            _link.Attach(this);
        }

        public bool TryEnterRoom(string roomName)
        {
            foreach (var room in rooms)
            {
                if (string.Equals(room.Name, roomName, StringComparison.OrdinalIgnoreCase))
                {
                    TravelAsync(room, destroyCancellationToken).Forget();
                    return true;
                }
            }

            return false;
        }

        public void ReturnToHub()
        {
            TravelAsync(null, destroyCancellationToken).Forget();
        }

        public void RegisterReturnPad(DevTeleportPad returnPad)
        {
            _returnPad = returnPad;
            if (_isTravelling || _currentRoom != null)
            {
                return;
            }

            foreach (var room in rooms)
            {
                if (room.Scene.ScenePath == returnPad.gameObject.scene.path)
                {
                    _currentRoom = room;
                    PlacePlayerOnReturnPad();
                    return;
                }
            }
        }

        public void UnregisterReturnPad(DevTeleportPad returnPad)
        {
            if (_returnPad == returnPad)
            {
                _returnPad = null;
            }
        }

        private void OnDestroy()
        {
            if (_link != null)
            {
                _link.Detach(this);
            }
        }

        private async UniTaskVoid TravelAsync(Room targetRoom, CancellationToken cancellationToken)
        {
            if (_isTravelling || targetRoom == _currentRoom)
            {
                return;
            }

            _isTravelling = true;
            try
            {
                if (_currentRoom != null)
                {
                    Teleport(hubSpawn.position);
                    var leftRoom = _currentRoom;
                    _currentRoom = null;
                    await _sceneLoader.UnloadAsync(leftRoom.Scene, cancellationToken);
                }

                if (targetRoom == null)
                {
                    return;
                }

                await _sceneLoader.LoadAdditiveAsync(targetRoom.Scene, cancellationToken);
                _currentRoom = targetRoom;
                PlacePlayerOnReturnPad();
            }
            finally
            {
                _isTravelling = false;
            }
        }

        private void PlacePlayerOnReturnPad()
        {
            Debug.Assert(_returnPad, $"Dev room {_currentRoom.Name} has no return pad.", this);
            _returnPad.Disarm();
            Teleport(_returnPad.transform.position);
        }

        private void Teleport(Vector3 position)
        {
            playerController.enabled = false;
            playerController.transform.position = position;
            playerController.enabled = true;
        }
    }
}
