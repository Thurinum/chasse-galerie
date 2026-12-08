using ChasseGalerie.ProceduralTerrain;
using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    internal sealed class FlockPath
    {
        private const float TwoPi = Mathf.PI * 2f;

        private readonly Vector3[] _points;
        private readonly Vector3[] _tangents;
        private readonly float[] _distances;

        public Vector3 A => _points[0];
        public Vector3 C => _points[_points.Length - 1];
        public Vector3 B { get; }
        public float MissDistance { get; }
        public float Speed { get; }
        public bool IsDangerous { get; }
        public float Length => _distances[_distances.Length - 1];

        private FlockPath(Vector3[] points, Vector3 passPoint, float missDistance, float speed, bool dangerous)
        {
            _points = points;
            B = passPoint;
            MissDistance = missDistance;
            Speed = speed;
            IsDangerous = dangerous;
            _tangents = BuildTangents(points);
            _distances = BuildDistances(points);
        }

        public static FlockPath Create(FlockConfig config, Vector3 player, ProceduralTerrainWorld terrain, float viewYaw)
        {
            if (config == null)
                return null;

            var fogDistance = terrain != null ? terrain.FogCullDistance : config.FallbackFogDistance;
            fogDistance = Mathf.Max(50f, fogDistance);

            var halfExtent = fogDistance * Mathf.Max(1f, config.SpawnCubeScale) + Mathf.Max(0f, config.SpawnOvershoot);
            var minPitch = Mathf.Clamp(config.MinFlightPitch, 0f, 45f) * Mathf.Deg2Rad;
            var maxPitch = Mathf.Clamp(config.MaxFlightPitch, 1f, 45f) * Mathf.Deg2Rad;
            if (maxPitch < minPitch)
                maxPitch = minPitch;

            var spawnArc = Mathf.Clamp(config.SpawnArcDegrees, 0f, 360f) * Mathf.Deg2Rad;
            var fullCircle = spawnArc >= TwoPi - 0.001f;

            var playerClearance = terrain != null
                ? player.y - terrain.SampleWorldHeight(player.x, player.z)
                : Mathf.Max(0f, config.TerrainClearance);
            var clearance = Mathf.Max(2f, Mathf.Min(Mathf.Max(0f, config.TerrainClearance), playerClearance * 0.5f));

            if (terrain != null)
            {
                var verticalRoom = Mathf.Max(0f, playerClearance - clearance);
                var terrainPitchLimit = Mathf.Asin(Mathf.Clamp01(verticalRoom / Mathf.Max(1f, halfExtent)));
                maxPitch = Mathf.Min(maxPitch, terrainPitchLimit);
                minPitch = Mathf.Min(minPitch, maxPitch);
            }

            var sampleCount = Mathf.Clamp(config.PathSamples, 32, 512);

            for (var attempt = 0; attempt < 40; attempt++)
            {
                if (!TryBuildAffine(config, player, fogDistance, halfExtent, minPitch, maxPitch, viewYaw, spawnArc, fullCircle, out var a, out var c, out var passPoint, out var missDistance))
                    continue;

                var noise = CreateNoise(config);
                var points = new Vector3[sampleCount];
                var lift = new float[sampleCount];
                var requiredLift = new float[sampleCount];
                var graceRadius = Mathf.Max(1f, config.GraceRadius);
                var graceFade = Mathf.Max(1f, config.GraceFade);
                var valid = true;

                for (var i = 0; i < sampleCount; i++)
                {
                    var t = (float)i / (sampleCount - 1);
                    var affine = Vector3.LerpUnclamped(a, c, t);
                    var distanceToPlayer = Vector3.Distance(affine, player);
                    var envelope = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                        graceRadius,
                        graceRadius + graceFade,
                        distanceToPlayer));
                    var window = Mathf.Sin(Mathf.PI * t);
                    window *= window;
                    var point = affine + noise.Sample(t) * (envelope * window);
                    points[i] = point;

                    if (terrain == null)
                        continue;

                    var required = terrain.SampleWorldHeight(point.x, point.z) + clearance - point.y;
                    requiredLift[i] = Mathf.Max(0f, required);
                    if (requiredLift[i] > 0.01f && envelope < 0.999f)
                    {
                        valid = false;
                        break;
                    }
                }

                if (!valid)
                    continue;

                if (terrain != null)
                {
                    SmoothLift(requiredLift, lift);
                    for (var i = 0; i < sampleCount; i++)
                    {
                        var distanceToPlayer = Vector3.Distance(Vector3.LerpUnclamped(a, c, (float)i / (sampleCount - 1)), player);
                        var envelope = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                            graceRadius,
                            graceRadius + graceFade,
                            distanceToPlayer));
                        points[i].y += lift[i] * envelope;
                    }
                }

                var speed = Random.Range(
                    Mathf.Max(1f, config.SpeedMin),
                    Mathf.Max(config.SpeedMin + 0.01f, config.SpeedMax));

                return new FlockPath(
                    points,
                    passPoint,
                    missDistance,
                    speed,
                    missDistance <= Mathf.Max(0f, config.DangerousMissDistance));
            }

            return null;
        }

        public Vector3 SampleAtDistance(float distance)
        {
            if (_points.Length == 1)
                return _points[0];

            var index = FindSegment(distance);
            var segment = _distances[index + 1] - _distances[index];
            var t = segment > 0.0001f ? Mathf.Clamp01((distance - _distances[index]) / segment) : 0f;
            return Vector3.LerpUnclamped(_points[index], _points[index + 1], t);
        }

        public Vector3 TangentAtDistance(float distance)
        {
            if (_tangents.Length == 1)
                return Vector3.forward;

            var index = FindSegment(distance);
            var segment = _distances[index + 1] - _distances[index];
            var t = segment > 0.0001f ? Mathf.Clamp01((distance - _distances[index]) / segment) : 0f;
            var tangent = Vector3.LerpUnclamped(_tangents[index], _tangents[index + 1], t);
            if (tangent.sqrMagnitude > 0.0001f)
                return tangent.normalized;

            var fallback = _points[index + 1] - _points[index];
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }

        private int FindSegment(float distance)
        {
            var low = 0;
            var high = _distances.Length - 1;

            while (low + 1 < high)
            {
                var middle = (low + high) / 2;
                if (_distances[middle] <= distance)
                    low = middle;
                else
                    high = middle;
            }

            return Mathf.Clamp(low, 0, _distances.Length - 2);
        }

        private static bool TryBuildAffine(
            FlockConfig config,
            Vector3 player,
            float fogDistance,
            float halfExtent,
            float minPitch,
            float maxPitch,
            float viewYaw,
            float spawnArc,
            bool fullCircle,
            out Vector3 a,
            out Vector3 c,
            out Vector3 passPoint,
            out float missDistance)
        {
            a = default;
            c = default;
            passPoint = default;
            missDistance = SampleMissDistance(config);

            var spawnYaw = fullCircle
                ? Random.value * TwoPi
                : viewYaw + Random.Range(-spawnArc * 0.5f, spawnArc * 0.5f);
            var yaw = spawnYaw + Mathf.PI;
            var pitchMagnitude = Random.Range(minPitch, maxPitch);
            var pitch = Random.value < config.SpawnAboveBias ? -pitchMagnitude : pitchMagnitude;
            var direction = new Vector3(
                Mathf.Cos(pitch) * Mathf.Sin(yaw),
                Mathf.Sin(pitch),
                Mathf.Cos(pitch) * Mathf.Cos(yaw));

            var lateral = Vector3.Cross(Vector3.up, direction);
            if (lateral.sqrMagnitude < 0.0001f)
                lateral = Vector3.right;
            lateral.Normalize();

            var vertical = Vector3.Cross(direction, lateral).normalized;
            var missAngle = Random.value * TwoPi;
            var verticalSign = Random.value < config.MissAboveBias ? 1f : -1f;
            var verticalFraction = Mathf.Sin(missAngle) * verticalSign * Mathf.Clamp01(config.MissVerticalFraction);
            var horizontalSign = Mathf.Cos(missAngle) >= 0f ? 1f : -1f;
            var horizontalFraction = Mathf.Sqrt(Mathf.Max(0f, 1f - verticalFraction * verticalFraction));
            var missDirection = lateral * (horizontalSign * horizontalFraction) + vertical * verticalFraction;
            missDirection.Normalize();

            passPoint = player + missDirection * missDistance;

            var forwardExit = RayBoxExit(passPoint, direction, player, halfExtent);
            var backwardExit = RayBoxExit(passPoint, -direction, player, halfExtent);
            if (forwardExit <= 1f || backwardExit <= 1f)
                return false;

            var backwardJitter = Random.Range(0.99f, 1f);
            var forwardJitter = Random.Range(0.99f, 1f);
            a = passPoint - direction * (backwardExit * backwardJitter);
            c = passPoint + direction * (forwardExit * forwardJitter);

            var minSpawnDistance = fogDistance + 2f;
            if ((a - player).sqrMagnitude < minSpawnDistance * minSpawnDistance)
                return false;
            if ((c - player).sqrMagnitude < minSpawnDistance * minSpawnDistance)
                return false;

            return true;
        }

        private static float SampleMissDistance(FlockConfig config)
        {
            if (Random.value < Mathf.Clamp01(config.DirectHitChance))
                return 0f;

            var maximum = Mathf.Max(0.1f, config.MaxMissDistance);
            return Random.value * maximum;
        }

        private static void SmoothLift(float[] required, float[] lift)
        {
            for (var i = 0; i < required.Length; i++)
                lift[i] = required[i];

            for (var pass = 0; pass < 3; pass++)
            {
                for (var i = 1; i < lift.Length - 1; i++)
                    lift[i] = Mathf.Max(lift[i], Mathf.Max(lift[i - 1], lift[i + 1]) * 0.85f);
                for (var i = lift.Length - 2; i > 0; i--)
                    lift[i] = Mathf.Max(lift[i], Mathf.Max(lift[i - 1], lift[i + 1]) * 0.85f);
            }

            for (var pass = 0; pass < 4; pass++)
            {
                for (var i = 1; i < lift.Length - 1; i++)
                    lift[i] = (lift[i - 1] + lift[i] * 2f + lift[i + 1]) * 0.25f;
            }

            for (var i = 0; i < lift.Length; i++)
                lift[i] = Mathf.Max(lift[i], required[i]);
        }

        private static float RayBoxExit(Vector3 origin, Vector3 direction, Vector3 center, float halfExtent)
        {
            var relative = origin - center;
            var exit = float.PositiveInfinity;

            if (Mathf.Abs(direction.x) > 0.0001f)
                exit = Mathf.Min(exit, ((direction.x > 0f ? halfExtent : -halfExtent) - relative.x) / direction.x);
            if (Mathf.Abs(direction.y) > 0.0001f)
                exit = Mathf.Min(exit, ((direction.y > 0f ? halfExtent : -halfExtent) - relative.y) / direction.y);
            if (Mathf.Abs(direction.z) > 0.0001f)
                exit = Mathf.Min(exit, ((direction.z > 0f ? halfExtent : -halfExtent) - relative.z) / direction.z);

            return float.IsInfinity(exit) ? 0f : Mathf.Max(0f, exit);
        }

        private static PathNoise CreateNoise(FlockConfig config)
        {
            var minimum = Mathf.Max(0.05f, config.NoiseCyclesMin);
            var maximum = Mathf.Max(minimum + 0.05f, config.NoiseCyclesMax);
            var amplitude = Mathf.Max(0f, config.NoiseAmplitude);

            return new PathNoise
            {
                Amplitude = new Vector3(
                    amplitude * Random.Range(0.55f, 1f),
                    amplitude * Random.Range(0.55f, 1f),
                    amplitude * Random.Range(0.55f, 1f)),
                PrimaryCycles = new Vector3(
                    Random.Range(minimum, maximum),
                    Random.Range(minimum, maximum),
                    Random.Range(minimum, maximum)),
                SecondaryCycles = new Vector3(
                    Random.Range(minimum, maximum) * Random.Range(1.7f, 2.6f),
                    Random.Range(minimum, maximum) * Random.Range(1.7f, 2.6f),
                    Random.Range(minimum, maximum) * Random.Range(1.7f, 2.6f)),
                PrimaryPhase = new Vector3(Random.value, Random.value, Random.value),
                SecondaryPhase = new Vector3(Random.value, Random.value, Random.value)
            };
        }

        private static Vector3[] BuildTangents(Vector3[] points)
        {
            var tangents = new Vector3[points.Length];

            for (var i = 0; i < points.Length; i++)
            {
                Vector3 tangent;
                if (i == 0)
                    tangent = points[1] - points[0];
                else if (i == points.Length - 1)
                    tangent = points[i] - points[i - 1];
                else
                    tangent = points[i + 1] - points[i - 1];

                tangents[i] = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : Vector3.forward;
            }

            return tangents;
        }

        private static float[] BuildDistances(Vector3[] points)
        {
            var distances = new float[points.Length];
            for (var i = 1; i < points.Length; i++)
                distances[i] = distances[i - 1] + Vector3.Distance(points[i - 1], points[i]);

            return distances;
        }

        private struct PathNoise
        {
            public Vector3 Amplitude;
            public Vector3 PrimaryCycles;
            public Vector3 SecondaryCycles;
            public Vector3 PrimaryPhase;
            public Vector3 SecondaryPhase;

            public Vector3 Sample(float t)
            {
                var primary = new Vector3(
                    Mathf.Sin((PrimaryCycles.x * t + PrimaryPhase.x) * TwoPi),
                    Mathf.Sin((PrimaryCycles.y * t + PrimaryPhase.y) * TwoPi),
                    Mathf.Sin((PrimaryCycles.z * t + PrimaryPhase.z) * TwoPi));

                var secondary = new Vector3(
                    Mathf.Sin((SecondaryCycles.x * t + SecondaryPhase.x) * TwoPi),
                    Mathf.Sin((SecondaryCycles.y * t + SecondaryPhase.y) * TwoPi),
                    Mathf.Sin((SecondaryCycles.z * t + SecondaryPhase.z) * TwoPi));

                return Vector3.Scale(Amplitude, primary * 0.72f + secondary * 0.28f);
            }
        }
    }
}
