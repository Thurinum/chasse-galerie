using System;
using System.Collections.Generic;
using UnityEngine;


namespace ChasseGalerie.ProceduralTerrain
{
    [DefaultExecutionOrder(200)]
    public sealed class TerrainPointHitDetector : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        [Min(0.01f)] public float radius = 1.5f;
        public bool detectOnlyObstacles = true;
        public TerrainPointType[] detectedTypes = { TerrainPointType.Obstacle };
        [Min(0f)] public float queryInterval = 0f;

        public event Action<TerrainPointHit> PointEnter;
        public event Action<TerrainPointHit> PointExit;

        readonly List<TerrainPointHit> _hits = new List<TerrainPointHit>();
        readonly Dictionary<TerrainPointKey, TerrainPointHit> _inside =
            new Dictionary<TerrainPointKey, TerrainPointHit>();
        readonly Dictionary<TerrainPointKey, TerrainPointHit> _nextInside =
            new Dictionary<TerrainPointKey, TerrainPointHit>();
        readonly List<ITerrainPointHitHandler> _handlers = new List<ITerrainPointHitHandler>();

        Vector3 _previousPosition;
        bool _hasPreviousPosition;
        float _nextQueryTime;

        void Awake()
        {
            RefreshHandlers();
        }

        void OnEnable()
        {
            if (world == null)
                world = FindFirstObjectByType<ProceduralTerrainWorld>();

            _hasPreviousPosition = false;
            _inside.Clear();
            _nextInside.Clear();
        }

        void OnDisable()
        {
            _inside.Clear();
            _nextInside.Clear();
            _hasPreviousPosition = false;
        }

        public void RefreshHandlers()
        {
            _handlers.Clear();
            var behaviours = GetComponentsInParent<MonoBehaviour>();
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is ITerrainPointHitHandler handler)
                    _handlers.Add(handler);
            }
        }

        void LateUpdate()
        {
            if (world == null)
                return;

            if (queryInterval > 0f && Time.time < _nextQueryTime)
                return;

            if (queryInterval > 0f)
                _nextQueryTime = Time.time + queryInterval;

            var currentPosition = transform.position;
            var previousPosition = _hasPreviousPosition ? _previousPosition : currentPosition;
            _previousPosition = currentPosition;
            _hasPreviousPosition = true;

            var min = Vector3.Min(previousPosition, currentPosition) - Vector3.one * radius;
            var max = Vector3.Max(previousPosition, currentPosition) + Vector3.one * radius;
            var queryBounds = new Bounds((min + max) * 0.5f, max - min);

            world.QueryPoints(queryBounds, _hits);
            _nextInside.Clear();

            for (var i = 0; i < _hits.Count; i++)
            {
                var hit = _hits[i];
                if (!Matches(hit.Type))
                    continue;

                if (!SweptSphereIntersects(previousPosition, currentPosition, radius, hit.WorldBounds))
                    continue;

                _nextInside[hit.Key] = hit;
                if (!_inside.ContainsKey(hit.Key))
                    RaiseEnter(hit);
            }

            foreach (var pair in _inside)
            {
                if (!_nextInside.ContainsKey(pair.Key))
                    RaiseExit(pair.Value);
            }

            _inside.Clear();
            foreach (var pair in _nextInside)
                _inside[pair.Key] = pair.Value;
            _nextInside.Clear();
        }

        bool Matches(TerrainPointType type)
        {
            if (!detectOnlyObstacles)
                return true;

            if (detectedTypes == null || detectedTypes.Length == 0)
                return type == TerrainPointType.Obstacle;

            for (var i = 0; i < detectedTypes.Length; i++)
            {
                if (detectedTypes[i] == type)
                    return true;
            }

            return false;
        }

        void RaiseEnter(TerrainPointHit hit)
        {
            PointEnter?.Invoke(hit);
            for (var i = 0; i < _handlers.Count; i++)
                _handlers[i].OnTerrainPointEnter(hit);
        }

        void RaiseExit(TerrainPointHit hit)
        {
            PointExit?.Invoke(hit);
            for (var i = 0; i < _handlers.Count; i++)
                _handlers[i].OnTerrainPointExit(hit);
        }

        static bool SweptSphereIntersects(Vector3 from, Vector3 to, float sphereRadius, Bounds bounds)
        {
            var expanded = bounds;
            expanded.Expand(sphereRadius * 2f);

            if (expanded.Contains(from) || expanded.Contains(to))
                return true;

            var direction = to - from;
            var tMin = 0f;
            var tMax = 1f;

            if (!IntersectAxis(from.x, direction.x, expanded.min.x, expanded.max.x, ref tMin, ref tMax))
                return false;
            if (!IntersectAxis(from.y, direction.y, expanded.min.y, expanded.max.y, ref tMin, ref tMax))
                return false;
            if (!IntersectAxis(from.z, direction.z, expanded.min.z, expanded.max.z, ref tMin, ref tMax))
                return false;

            return true;
        }

        static bool IntersectAxis(float origin, float direction, float min, float max, ref float tMin, ref float tMax)
        {
            if (Mathf.Abs(direction) < 0.00001f)
                return origin >= min && origin <= max;

            var inverse = 1f / direction;
            var t1 = (min - origin) * inverse;
            var t2 = (max - origin) * inverse;
            if (t1 > t2)
            {
                var swap = t1;
                t1 = t2;
                t2 = swap;
            }

            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            return tMin <= tMax;
        }
    }
}
