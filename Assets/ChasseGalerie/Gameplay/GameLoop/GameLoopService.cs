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
        [SerializeField] GoalVolume goalVolume;
        [SerializeField] TimeOfDayController timeOfDay;
        [SerializeField] CanoeCrashSequence crashSequence;

        GameLoopConfig _config;
        GameLoopState _state = GameLoopState.Idle;
        float _elapsed;
        float _progress;

        public GameLoopState State => _state;
        public float Progress => _progress;
        public event Action<float> ClockUpdated;
        public event Action<GameLoopState> StateChanged;

        [Inject]
        void Construct(GameLoopConfig config)
        {
            _config = config;
        }

        void Awake()
        {
            if (_config == null)
            {
                Debug.LogWarning("[GameLoopService] No GameLoopConfig bound, using defaults.");
                _config = ScriptableObject.CreateInstance<GameLoopConfig>();
            }
        }

        void Start()
        {
            Begin();
        }

        public void Begin()
        {
            _elapsed = 0f;
            _progress = 0f;

            if (timeOfDay != null)
                timeOfDay.SetTimeOfDay(_config.StartHour);

            SetState(GameLoopState.Running);
            ClockUpdated?.Invoke(0f);
        }

        void Update()
        {
            if (_state != GameLoopState.Running)
                return;

            _elapsed += Time.deltaTime;
            _progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _config.ClockDurationSeconds));

            var hour = Mathf.Lerp(_config.StartHour, _config.DeadlineHour, _progress);

            if (timeOfDay != null)
                timeOfDay.SetTimeOfDay(hour);

            ClockUpdated?.Invoke(_progress);

            if (_progress >= 1f)
                ResolveDeadline();
        }

        public void NotifyGoalReached()
        {
            if (_state == GameLoopState.Running)
                SetState(GameLoopState.Completed);
        }

        void ResolveDeadline()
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

        void SetState(GameLoopState state)
        {
            if (_state == state)
                return;

            _state = state;
            StateChanged?.Invoke(state);
        }
    }
}
