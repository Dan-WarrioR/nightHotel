using UnityEngine;
using VContainer;

namespace NightHotel.Features.Rendering
{
    public sealed class Billboard : MonoBehaviour
    {
        private Transform _view;

        [Inject]
        public void Construct(Camera viewCamera)
        {
            _view = viewCamera.transform;
        }

        private void LateUpdate()
        {
            if (!_view)
            {
                return;
            }

            Vector3 awayFromView = Vector3.ProjectOnPlane(transform.position - _view.position, Vector3.up);
            if (awayFromView.sqrMagnitude > Mathf.Epsilon)
            {
                transform.rotation = Quaternion.LookRotation(awayFromView, Vector3.up);
            }
        }
    }
}
