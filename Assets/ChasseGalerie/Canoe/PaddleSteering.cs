using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    [DefaultExecutionOrder(100)]
    public sealed class PaddleSteering : MonoBehaviour
    {
        [SerializeField] Oar leftOar;
        [SerializeField] Oar rightOar;

        ICanoeMotion _canoe;
        PaddleMotionConfig _motion;

        [Inject]
        void Construct(ICanoeMotion canoe, PaddleMotionConfig motion)
        {
            _canoe = canoe;
            _motion = motion;
        }

        void Awake()
        {
            if (leftOar == null)
                leftOar = GameObject.Find("Canoe/Oar_L").GetComponent<Oar>();
            if (rightOar == null)
                rightOar = GameObject.Find("Canoe/Oar_R").GetComponent<Oar>();
        }

        void FixedUpdate()
        {
            if (leftOar == null || rightOar == null)
                return;

            var left = leftOar.StrokeForce;
            var right = rightOar.StrokeForce;

            if (left <= 0f && right <= 0f)
                return;

            if (left > 0f && right > 0f)
            {
                var smaller = Mathf.Min(left, right);
                var larger = Mathf.Max(left, right);

                if (smaller >= larger * _motion.TurnTolerance)
                    return;
            }

            var net = left - right;

            if (Mathf.Abs(net) < 0.001f)
                return;

            _canoe.ApplyTorque(_canoe.Body.transform.up * (net * _motion.SteerArm));
        }
    }
}
