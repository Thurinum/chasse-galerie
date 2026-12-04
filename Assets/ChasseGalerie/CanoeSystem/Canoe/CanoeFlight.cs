using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class CanoeFlight
    {
        [Inject] private CanoeFlightConfig _config;

        public void Tick(Rigidbody body, float dt)
        {
            var localVelocity = body.transform.InverseTransformDirection(body.linearVelocity);

            var drag = new Vector3(
                -localVelocity.x * Mathf.Abs(localVelocity.x) * _config.LateralDrag,
                -localVelocity.y * Mathf.Abs(localVelocity.y) * _config.VerticalDrag,
                -localVelocity.z * (Mathf.Abs(localVelocity.z) * _config.ForwardDrag + _config.ForwardLinearDrag));

            body.AddForce(body.transform.TransformDirection(drag), ForceMode.Acceleration);
            body.AddForce(Vector3.down * _config.Gravity, ForceMode.Acceleration);
        }
    }
}
