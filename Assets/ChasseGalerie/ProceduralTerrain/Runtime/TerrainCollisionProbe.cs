using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [DefaultExecutionOrder(210)]
    public sealed class TerrainCollisionProbe : MonoBehaviour
    {
        public ProceduralTerrainWorld world;
        [Tooltip("Sample points in the probe's local space.")]
        public Vector3[] localPoints = { Vector3.zero };
        [Tooltip("Distance above the surface that still counts as contact.")]
        [Min(0f)] public float contactMargin;
        [Tooltip("Seconds between queries. Zero samples every frame.")]
        [Min(0f)] public float queryInterval;

        public event Action<TerrainContact> ContactEntered;
        public event Action<TerrainContact> ContactStayed;
        public event Action<TerrainContact> ContactExited;

        readonly List<ITerrainContactHandler> _handlers = new List<ITerrainContactHandler>();
        TerrainSurfaceSampler _sampler;
        Vector3[] _normals = Array.Empty<Vector3>();
        bool[] _inside = Array.Empty<bool>();
        bool _hasSampler;
        float _nextQueryTime;

        public bool IsTouching { get; private set; }
        public int ActiveContactCount { get; private set; }
        public int PointCount => localPoints != null ? localPoints.Length : 0;

        void Awake()
        {
            EnsureBuffers();
            RefreshHandlers();
        }

        void OnEnable()
        {
            EnsureBuffers();
            ClearContacts();
            _hasSampler = false;
            _nextQueryTime = 0f;
        }

        void OnDisable()
        {
            ClearContacts();
        }

        void OnValidate()
        {
            EnsureBuffers();
        }

        public void SetWorld(ProceduralTerrainWorld newWorld)
        {
            world = newWorld;
            _hasSampler = false;
            ClearContacts();
        }

        public void SetLocalPoints(Vector3[] points)
        {
            localPoints = points;
            EnsureBuffers();
            ClearContacts();
        }

        public void RefreshHandlers()
        {
            _handlers.Clear();
            var behaviours = GetComponentsInParent<MonoBehaviour>();
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is ITerrainContactHandler handler)
                    _handlers.Add(handler);
            }
        }

        void LateUpdate()
        {
            if (world == null || localPoints == null || localPoints.Length == 0)
                return;

            if (queryInterval > 0f && Time.time < _nextQueryTime)
                return;

            if (queryInterval > 0f)
                _nextQueryTime = Time.time + queryInterval;

            if (!_hasSampler)
            {
                _sampler = world.CreateSurfaceSampler();
                _hasSampler = true;
            }

            EnsureBuffers();
            var matrix = transform.localToWorldMatrix;
            var touchingAny = false;
            var activeContacts = 0;

            for (var i = 0; i < localPoints.Length; i++)
            {
                var localPoint = localPoints[i];
                var worldPoint = matrix.MultiplyPoint3x4(localPoint);
                var wasInside = _inside[i];
                var inside = _sampler.TrySampleHeight(worldPoint.x, worldPoint.z, out var height, out var coordinate) &&
                             worldPoint.y <= height + contactMargin;

                if (inside)
                {
                    touchingAny = true;
                    activeContacts++;

                    if (!wasInside)
                    {
                        var surface = _sampler.SampleSurface(worldPoint.x, worldPoint.z);
                        _normals[i] = surface.Normal;
                    }

                    _inside[i] = true;
                    var contact = new TerrainContact(
                        i,
                        localPoint,
                        worldPoint,
                        height,
                        height - worldPoint.y,
                        _normals[i],
                        coordinate);

                    if (wasInside)
                        RaiseStayed(contact);
                    else
                        RaiseEntered(contact);
                }
                else if (wasInside)
                {
                    _inside[i] = false;
                    var contact = new TerrainContact(
                        i,
                        localPoint,
                        worldPoint,
                        height,
                        height - worldPoint.y,
                        _normals[i],
                        coordinate);
                    RaiseExited(contact);
                }
            }

            IsTouching = touchingAny;
            ActiveContactCount = activeContacts;
        }

        void RaiseEntered(in TerrainContact contact)
        {
            ContactEntered?.Invoke(contact);

            for (var i = 0; i < _handlers.Count; i++)
                _handlers[i].OnTerrainContact(contact);
        }

        void RaiseStayed(in TerrainContact contact)
        {
            ContactStayed?.Invoke(contact);
        }

        void RaiseExited(in TerrainContact contact)
        {
            ContactExited?.Invoke(contact);
        }

        void EnsureBuffers()
        {
            if (localPoints == null || localPoints.Length == 0)
                localPoints = new[] { Vector3.zero };

            if (_inside == null || _inside.Length != localPoints.Length)
            {
                _inside = new bool[localPoints.Length];
                _normals = new Vector3[localPoints.Length];
            }
        }

        void ClearContacts()
        {
            if (_inside != null)
                Array.Clear(_inside, 0, _inside.Length);

            IsTouching = false;
            ActiveContactCount = 0;
        }

        void OnDrawGizmosSelected()
        {
            if (localPoints == null)
                return;

            var matrix = transform.localToWorldMatrix;
            Gizmos.color = Application.isPlaying && IsTouching
                ? new Color(1f, 0.25f, 0.2f, 0.9f)
                : new Color(0.3f, 0.9f, 1f, 0.6f);

            for (var i = 0; i < localPoints.Length; i++)
                Gizmos.DrawWireSphere(matrix.MultiplyPoint3x4(localPoints[i]), 0.15f);
        }
    }
}
