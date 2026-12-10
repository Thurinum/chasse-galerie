using UnityEngine;
using Zenject;

namespace ChasseGalerie
{
    public sealed class Alcoholism
    {
        [Inject] private AlcoholismConfig _config;

        private float _level;
        private float _smoothed;
        private float _wobble;
        private float _strokeNoise;
        private float _noiseSeed;
        private float _noiseTime;
    
        public float Level => _level;
        public float Smoothed => _smoothed;
        public bool IsDrunk => _level > 0.01f;

        public float StrokeMultiplier => (1f + _smoothed * _config.PaddleBoost) * (1f + _strokeNoise);
        public float SpeedLimitMultiplier => 1f + _smoothed * _config.SpeedLimitBoost;
        public float SteerAuthority => 1f - _smoothed * _config.SteerAuthorityLoss;
        public float SteerWobble => _wobble;

        public float Blur => _smoothed * _config.MaxBlur;
        public float Diplopia => _smoothed * _config.MaxDiplopia;
        public float Swirl => _smoothed * _config.MaxSwirl;
        public float Warp => _smoothed * _config.MaxWarp;

        public void Drink(float amount)
        {
            _level = Mathf.Clamp01(_level + amount);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f)
                return;

            _level = Mathf.MoveTowards(_level, 0f, _config.SoberRate * dt);

            float blend = 1f - Mathf.Exp(-_config.LevelSmoothing * dt);
            _smoothed = Mathf.Lerp(_smoothed, _level, blend);

            _noiseTime += dt * _config.WobbleFrequency;
            _noiseSeed += dt * 0.37f;

            var steerNoise = Mathf.PerlinNoise(_noiseTime, 3.71f) * 2f - 1f;
            var strokeNoise = Mathf.PerlinNoise(_noiseSeed, 11.13f) * 2f - 1f;

            _wobble = steerNoise * _config.SteerWobble * _smoothed;
            _strokeNoise = strokeNoise * _config.StrokeNoise * _smoothed;
        }
    }
}
