using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.Mirrors
{
    public sealed class ViewerCameraFinder
    {
        private const int InitialBufferSize = 4;

        private Camera[] _cameraBuffer = new Camera[InitialBufferSize];

        public Camera Find(Camera excludedCamera)
        {
            int cameraCount = Camera.allCamerasCount;
            if (_cameraBuffer.Length < cameraCount)
            {
                _cameraBuffer = new Camera[cameraCount];
            }

            Camera.GetAllCameras(_cameraBuffer);
            Camera viewerCamera = null;
            for (int index = 0; index < cameraCount; index++)
            {
                var camera = _cameraBuffer[index];
                _cameraBuffer[index] = null;
                if (camera != excludedCamera && IsScreenBaseCamera(camera) && (viewerCamera == null || camera.depth > viewerCamera.depth))
                {
                    viewerCamera = camera;
                }
            }

            return viewerCamera;
        }

        private static bool IsScreenBaseCamera(Camera camera)
        {
            return camera.cameraType == CameraType.Game
                && camera.targetTexture == null
                && camera.GetUniversalAdditionalCameraData().renderType == CameraRenderType.Base;
        }
    }
}
