using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(Collider))]
    public sealed class GoalVolume : MonoBehaviour
    {
        [Inject] private PlayerCharacter _player;
        [Inject] private GameLoopService _loop;

        [SerializeField] private bool requiresHeadInside = true;

        private Collider _volume;

        public bool Reached { get; private set; }

        private void Awake()
        {
            _volume = GetComponent<Collider>();
            _volume.isTrigger = true;
        }

        private void Update()
        {
            if (Reached)
                return;

            var point = requiresHeadInside ? _player.Head.position : transform.position;

            if (!_volume.bounds.Contains(point))
                return;

            Reached = true;
            _loop.NotifyGoalReached();
        }
    }
}
