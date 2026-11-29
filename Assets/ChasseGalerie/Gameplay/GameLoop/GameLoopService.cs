using System;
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
        [SerializeField] private GoalVolume goalVolume;
        [SerializeField] private TimeOfDayController timeOfDay;
        [SerializeField] private CanoeCrashSequence crashSequence;

        private GameLoopConfig _config;
        private float _elapsed;

        public GameLoopState State { get; private set; } = GameLoopState.Idle;
        public float Progress { get; private set; }

        public event Action<float> ClockUpdated;
        public event Action<GameLoopState> StateChanged;

        [Inject]
        private void Construct(GameLoopConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            if (_config != null)
                return;

            Debug.LogWarning("[GameLoopService] No GameLoopConfig bound, using defaults.");
            _config = ScriptableObject.CreateInstance<GameLoopConfig>();
        }

        private void Start()
        {
            Begin();
        }

        public void Begin()
        {
            _elapsed = 0f;
            Progress = 0f;

            if (timeOfDay != null)
                timeOfDay.SetTimeOfDay(_config.StartHour);

            SetState(GameLoopState.Running);
            ClockUpdated?.Invoke(0f);
        }

        private void Update()
        {
            if (State != GameLoopState.Running)
                return;

            _elapsed += Time.deltaTime;
            Progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _config.ClockDurationSeconds));

            var hour = Mathf.Lerp(_config.StartHour, _config.DeadlineHour, Progress);

            if (timeOfDay != null)
                timeOfDay.SetTimeOfDay(hour);

            ClockUpdated?.Invoke(Progress);

            if (Progress >= 1f)
                ResolveDeadline();
        }

        public void NotifyGoalReached()
        {
            if (State == GameLoopState.Running)
                SetState(GameLoopState.Completed);
        }

        private void ResolveDeadline()
        {
            if (goalVolume != null && goalVolume.Reached)
            {
                SetState(GameLoopState.Completed);
                return;
            }

            SetState(GameLoopState.Lost);

            if (crashSequence != null)
                crashSequence.Begin();
        }

        private void SetState(GameLoopState state)
        {
            if (State == state)
                return;

            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
