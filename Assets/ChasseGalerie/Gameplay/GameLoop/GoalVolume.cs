using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class GoalVolume : MonoBehaviour
    {
        [SerializeField] private bool requiresHeadInside = true;

        [Inject] private IPlayerCharacter _player;
        [Inject] private GameLoopService _loop;

        private Collider _volume;

        public bool Reached { get; private set; }

        private void Awake()
        {
            _volume = GetComponent<Collider>();

            if (_volume != null)
                _volume.isTrigger = true;
        }

        private void Update()
        {
            if (Reached || _volume == null || _loop == null)
                return;

            var point = requiresHeadInside && _player != null ? _player.Head.position : transform.position;

            if (!_volume.bounds.Contains(point))
                return;

            Reached = true;
            _loop.NotifyGoalReached();
        }
    }
}
