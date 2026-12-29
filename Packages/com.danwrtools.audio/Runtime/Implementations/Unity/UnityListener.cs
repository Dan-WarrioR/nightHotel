using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class UnityListener : IDisposable
    {
        private const string ListenerName = "[Audio Listener]";

        private readonly Transform _listener;
        private readonly List<Transform> _targets = new();
        private bool _isDisposed;

        public UnityListener()
        {
            var listenerObject = new GameObject(ListenerName, typeof(AudioListener));
            Object.DontDestroyOnLoad(listenerObject);
            _listener = listenerObject.transform;
        }

        public void AddTarget(Transform target)
        {
            _targets.Remove(target);
            _targets.Add(target);
            Follow();
        }

        public void RemoveTarget(Transform target)
        {
            _targets.Remove(target);
        }

        public void Follow()
        {
            if (_isDisposed || !_listener)
            {
                return;
            }

            for (int index = _targets.Count - 1; index >= 0; index--)
            {
                var target = _targets[index];
                if (target)
                {
                    _listener.SetPositionAndRotation(target.position, target.rotation);
                    return;
                }

                _targets.RemoveAt(index);
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _targets.Clear();
            if (_listener)
            {
                Object.Destroy(_listener.gameObject);
            }
        }
    }
}
