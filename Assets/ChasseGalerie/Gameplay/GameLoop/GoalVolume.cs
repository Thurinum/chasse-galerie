using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class GoalVolume : MonoBehaviour
    {
        [SerializeField] bool requiresHeadInside = true;

        [Inject] IPlayerCharacter _player;
        [Inject] GameLoopService _loop;

        Collider _volume;

        public bool Reached { get; private set; }

        void Awake()
        {
            _volume = GetComponent<Collider>();
            if (_volume != null)
                _volume.isTrigger = true;
        }

        void Update()
        {
            if (Reached || _volume == null || _loop == null)
                return;

            var point = requiresHeadInside && _player != null ? _player.Head.position : transform.position;

            if (_volume.bounds.Contains(point))
            {
                Reached = true;
                _loop.NotifyGoalReached();
            }
        }
    }
}
