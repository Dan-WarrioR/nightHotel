using UniVRM10;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightHotel.Features.Rendering.Mirrors
{
    public sealed class ReflectionCamera
    {
        private readonly Camera _camera;
        private readonly UniversalRenderPipeline.SingleCameraRequest _renderRequest = new();
        private readonly int _firstPersonOnlyMask;

        public ReflectionCamera(Camera camera)
        {
            _camera = camera;
            _camera.enabled = false;
            _firstPersonOnlyMask = 1 << Vrm10FirstPersonLayerSettings.GetFirstPersonOnlyLayer(null);
        }

        public void Render(Camera viewerCamera, PlanarMirror mirror, RenderTexture target)
        {
            AlignToMirror(viewerCamera, mirror);
            _camera.targetTexture = target;
            _renderRequest.destination = target;
            GL.invertCulling = true;
            try
            {
                RenderPipeline.SubmitRenderRequest(_camera, _renderRequest);
            }
            finally
            {
                GL.invertCulling = false;
                _camera.targetTexture = null;
                _renderRequest.destination = null;
            }
        }

        private void AlignToMirror(Camera viewerCamera, PlanarMirror mirror)
        {
            PlaceAtReflectedViewpoint(viewerCamera.transform, mirror);
            CopyLens(viewerCamera);
            _camera.cullingMask = mirror.ReflectedLayers & ~_firstPersonOnlyMask;
            _camera.worldToCameraMatrix = viewerCamera.worldToCameraMatrix * mirror.ReflectionMatrix;
            ClipAtMirrorSurface(viewerCamera, mirror);
        }

        private void PlaceAtReflectedViewpoint(Transform viewerTransform, PlanarMirror mirror)
        {
            Vector3 planePosition = mirror.PlanePosition;
            Vector3 planeNormal = mirror.PlaneNormal;
            Vector3 reflectedPosition = planePosition + Vector3.Reflect(viewerTransform.position - planePosition, planeNormal);
            Vector3 reflectedForward = Vector3.Reflect(viewerTransform.forward, planeNormal);
            Vector3 reflectedUp = Vector3.Reflect(viewerTransform.up, planeNormal);
            _camera.transform.SetPositionAndRotation(reflectedPosition, Quaternion.LookRotation(reflectedForward, reflectedUp));
        }

        private void CopyLens(Camera viewerCamera)
        {
            _camera.fieldOfView = viewerCamera.fieldOfView;
            _camera.nearClipPlane = viewerCamera.nearClipPlane;
            _camera.farClipPlane = viewerCamera.farClipPlane;
            _camera.aspect = viewerCamera.aspect;
        }

        private void ClipAtMirrorSurface(Camera viewerCamera, PlanarMirror mirror)
        {
            Vector3 planeNormal = mirror.PlaneNormal;
            var clipPlane = new Plane(planeNormal, mirror.PlanePosition + planeNormal * mirror.ClipPlaneOffset);
            Plane cameraSpacePlane = _camera.worldToCameraMatrix.TransformPlane(clipPlane);
            Vector3 cameraSpaceNormal = cameraSpacePlane.normal;

            _camera.projectionMatrix = viewerCamera.projectionMatrix;
            _camera.cullingMatrix = viewerCamera.projectionMatrix * _camera.worldToCameraMatrix;
            _camera.projectionMatrix = _camera.CalculateObliqueMatrix(
                new Vector4(cameraSpaceNormal.x, cameraSpaceNormal.y, cameraSpaceNormal.z, cameraSpacePlane.distance));
        }
    }
}
