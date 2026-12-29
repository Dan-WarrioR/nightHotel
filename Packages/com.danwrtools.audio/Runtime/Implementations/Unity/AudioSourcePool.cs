using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class AudioSourcePool : IDisposable
    {
        private const string RootName = "[Audio]";
        private const string SourceName = "Voice";

        private readonly Transform _root;
        private readonly Stack<AudioSource> _freeSources = new();
        private bool _isDisposed;

        public AudioSourcePool()
        {
            var rootObject = new GameObject(RootName);
            Object.DontDestroyOnLoad(rootObject);
            _root = rootObject.transform;
        }

        public AudioSource Rent()
        {
            Debug.Assert(!_isDisposed, "Cannot rent an audio source from a disposed pool.");
            while (_freeSources.Count > 0)
            {
                var pooled = _freeSources.Pop();
                if (pooled)
                {
                    return pooled;
                }
            }

            var sourceObject = new GameObject(SourceName);
            sourceObject.transform.SetParent(_root, false);
            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        public void Return(AudioSource source)
        {
            if (_isDisposed || !source)
            {
                return;
            }

            source.Stop();
            source.clip = null;
            _freeSources.Push(source);
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _freeSources.Clear();
            if (_root)
            {
                Object.Destroy(_root.gameObject);
            }
        }
    }
}
