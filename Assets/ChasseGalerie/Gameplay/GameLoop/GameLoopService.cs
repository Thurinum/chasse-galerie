using System;
using ChasseGalerie.Gameplay.Audio;
using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    public enum GameLoopState
    {
        Idle,
        Running,
        Lost,
        Completed
    }

    public sealed class GameLoopService : MonoBehaviour
    {
        [Inject] private GameLoopConfig _config;
        [Inject] private ChurchBellToll _churchBells;

        [SerializeField] private GoalVolume goalVolume;
        [SerializeField] private TimeOfDayController timeOfDay;
        [SerializeField] private CanoeCrashSequence crashSequence;

        private GameLoopState _state = GameLoopState.Idle;
        private float _elapsed;

        public float Progress { get; private set; }

        public bool Paused { get; set; }

        public event Action<float> ClockUpdated;

        private void Awake()
        {
            timeOfDay.TimeSeeked += SeekToHour;
        }

        private void OnDestroy()
        {
            if (timeOfDay != null)
                timeOfDay.TimeSeeked -= SeekToHour;
        }

        private void Start()
        {
            _elapsed = 0f;
            Progress = 0f;
            timeOfDay.SetTimeOfDay(_config.StartHour);
            _churchBells?.Toll();
            _state = GameLoopState.Running;
            ClockUpdated?.Invoke(0f);
        }

        private void Update()
        {
            if (_state != GameLoopState.Running)
                return;

            if (Paused)
                return;

            if (crashSequence != null && crashSequence.IsActive)
            {
                FinishRun(GameLoopState.Lost);
                return;
            }

            _elapsed += Time.deltaTime;
            Progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _config.ClockDurationSeconds));

            var hour = Mathf.Lerp(_config.StartHour, _config.DeadlineHour, Progress);
            timeOfDay.SetTimeOfDay(hour);

            ClockUpdated?.Invoke(Progress);

            if (Progress >= 1f)
                ResolveDeadline();
        }

        private void SeekToHour(float hour)
        {
            if (_state != GameLoopState.Running)
                return;

            var span = _config.DeadlineHour - _config.StartHour;

            if (Mathf.Abs(span) < 0.0001f)
                return;

            Progress = Mathf.Clamp01((hour - _config.StartHour) / span);
            _elapsed = Progress * Mathf.Max(0.1f, _config.ClockDurationSeconds);

            var activeHour = Mathf.Lerp(_config.StartHour, _config.DeadlineHour, Progress);

            if (!Mathf.Approximately(activeHour, hour))
                timeOfDay.SetTimeOfDay(activeHour);

            ClockUpdated?.Invoke(Progress);

            if (Progress >= 1f)
                ResolveDeadline();
        }

        public void NotifyGoalReached()
        {
            if (_state == GameLoopState.Running)
                FinishRun(GameLoopState.Completed);
        }

        private void ResolveDeadline()
        {
            if (goalVolume != null && goalVolume.Reached)
            {
                FinishRun(GameLoopState.Completed);
                return;
            }

            FinishRun(GameLoopState.Lost);
            crashSequence.Begin();
        }

        private void FinishRun(GameLoopState state)
        {
            _state = state;
            _churchBells?.Stop();
        }
    }
}
