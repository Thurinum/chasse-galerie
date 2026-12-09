using System.Collections;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(DestinationGoal))]
    public sealed class DestinationVictory : MonoBehaviour
    {
        [Inject] private DestinationConfig _config;
        [Inject] private TimeOfDayController _timeOfDay;
        [Inject] private GameLoopService _loop;
        [Inject] private PlayerCharacter _player;

        [SerializeField] private Transform space;
        [SerializeField] private Transform canoe;

        private DestinationGoal _goal;
        private CanoeDriver _driver;
        private PlayerEjection _ejection;
        private Coroutine _routine;

        private void Awake()
        {
            _goal = GetComponent<DestinationGoal>();

            if (canoe == null)
                return;

            _driver = canoe.GetComponent<CanoeDriver>();
            _ejection = canoe.GetComponentInChildren<PlayerEjection>(true);
        }

        private void OnEnable()
        {
            _goal.Reached += OnReached;
        }

        private void OnDisable()
        {
            _goal.Reached -= OnReached;
        }

        private void OnReached()
        {
            if (_routine != null)
                return;

            _routine = StartCoroutine(FloatToSpace());
        }

        private IEnumerator FloatToSpace()
        {
            if (_loop != null)
                _loop.NotifyGoalReached();

            if (_driver != null)
                _driver.enabled = false;

            if (_ejection != null)
                _ejection.enabled = false;

            var player = _player != null ? _player.transform : null;

            if (player != null)
                player.SetParent(null, true);

            var start = player != null ? player.position : transform.position;
            var end = space != null ? space.position : start + Vector3.up * 7000f;
            var duration = Mathf.Max(0.1f, _config.VictoryFloatSeconds);

            var startHour = _timeOfDay != null ? _timeOfDay.Hour : 0f;
            var nightHour = Mathf.Repeat(_config.VictoryNightHour, 24f);
            var hourDelta = Mathf.Repeat(nightHour - startHour + 12f, 24f) - 12f;

            if (_player != null)
                _player.ForceLookUp(80f, duration);

            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;

                var t = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - Mathf.Pow(1f - t, 3f);

                if (player != null)
                    player.position = Vector3.Lerp(start, end, eased);

                if (_timeOfDay != null)
                    _timeOfDay.SetTimeOfDay(startHour + hourDelta * eased);

                yield return null;
            }

            if (player != null)
                player.position = end;

            if (_timeOfDay != null)
                _timeOfDay.SetTimeOfDay(nightHour);
        }
    }
}
