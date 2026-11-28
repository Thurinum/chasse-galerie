using UnityEngine;

namespace ChasseGalerie
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Canoe : MonoBehaviour, ICanoeMotion
    {
        [SerializeField] Vector3 inertiaTensor = new(280f, 200f, 30f);

        Rigidbody _body;

        public Rigidbody Body => _body;


        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.inertiaTensor = inertiaTensor;
            _body.inertiaTensorRotation = Quaternion.identity;
        }

        public Vector3 GetPointVelocity(Vector3 worldPoint)
        {
            return _body.GetPointVelocity(worldPoint);
        }

        public void ApplyForce(Vector3 force, Vector3 worldPoint)
        {
            _body.AddForceAtPosition(force, worldPoint, ForceMode.Force);
        }
    }
}
