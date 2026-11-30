using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainHorizon : IDisposable
    {
        readonly GameObject _gameObject;
        readonly MeshFilter _filter;
        readonly MeshRenderer _renderer;
        readonly Stopwatch _stopwatch = new Stopwatch();
        Material _material;

        Mesh _mesh;
        Vector3[] _vertices = Array.Empty<Vector3>();
        Vector2[] _uvs = Array.Empty<Vector2>();
        Vector3[] _normals = Array.Empty<Vector3>();
        Vector4[] _tangents = Array.Empty<Vector4>();
        int[] _triangles = Array.Empty<int>();
        float[] _cos = Array.Empty<float>();
        float[] _sin = Array.Empty<float>();
        float[] _inner = Array.Empty<float>();

        TerrainHeightField _field;
        int _centerX;
        int _centerZ;
        float _tileSize = 1f;
        float _outer;
        float _drop;
        int _angular;
        int _radial;
        int _ring;
        int _vertexIndex;
        bool _building;
        int _builtCenterX;
        int _builtCenterZ;
        bool _hasBuilt;

        public GameObject GameObject => _gameObject;
        public Mesh Mesh => _mesh;
        public bool IsBuilding => _building;
        public bool HasBuilt => _hasBuilt;

        public TerrainHorizon(Transform parent, Material material, int layer)
        {
            _gameObject = new GameObject("Terrain Horizon")
            {
                hideFlags = HideFlags.DontSave
            };
            _gameObject.transform.SetParent(parent, false);
            _gameObject.layer = layer;

            _filter = _gameObject.AddComponent<MeshFilter>();
            _renderer = _gameObject.AddComponent<MeshRenderer>();
            _material = CreateHorizonMaterial(material);
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _mesh = new Mesh
            {
                name = "Terrain Horizon Mesh",
                indexFormat = IndexFormat.UInt32,
                hideFlags = HideFlags.DontSave
            };
            _filter.sharedMesh = _mesh;
        }

        public void RequestRebuild(
            TerrainHeightField field,
            int centerX,
            int centerZ,
            float tileSize,
            int ringRadius,
            float outerRadius,
            int angularSegments,
            int radialSegments,
            float drop)
        {
            if (field == null || angularSegments < 3 || radialSegments < 1)
                return;

            if (_building && centerX == _centerX && centerZ == _centerZ)
                return;

            if (_hasBuilt && !_building && centerX == _builtCenterX && centerZ == _builtCenterZ)
                return;

            _field = field;
            _centerX = centerX;
            _centerZ = centerZ;
            _tileSize = Mathf.Max(1f, tileSize);
            _drop = drop;
            _angular = angularSegments;
            _radial = radialSegments;

            var squareRadius = (ringRadius + 0.5f) * tileSize;
            _outer = Mathf.Max(squareRadius * 1.25f, outerRadius);

            EnsureBuffers();
            ComputeRingShape(squareRadius);

            _ring = 0;
            _vertexIndex = 0;
            _building = true;
        }

        public void Step(float budgetMs)
        {
            if (!_building || _field == null)
                return;

            _stopwatch.Restart();

            do
            {
                FillRing(_ring);
                _ring++;
            }
            while (_ring <= _radial && _stopwatch.Elapsed.TotalMilliseconds < budgetMs);

            _stopwatch.Stop();

            if (_ring > _radial)
                Finish();
        }

        void FillRing(int ring)
        {
            var centerWorldX = (_centerX + 0.5f) * _tileSize;
            var centerWorldZ = (_centerZ + 0.5f) * _tileSize;
            var t = ring / (float)_radial;

            for (var a = 0; a < _angular; a++)
            {
                var radius = _inner[a] * Mathf.Pow(_outer / _inner[a], t);
                var x = _cos[a] * radius;
                var z = _sin[a] * radius;
                var worldX = centerWorldX + x;
                var worldZ = centerWorldZ + z;

                _vertices[_vertexIndex] = new Vector3(
                    x,
                    _field.SampleHeight(worldX, worldZ) - _drop,
                    z);
                _uvs[_vertexIndex] = new Vector2(worldX / _tileSize, worldZ / _tileSize);
                _vertexIndex++;
            }
        }

        void Finish()
        {
            BuildTriangles();
            BuildNormalsAndTangents();

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetNormals(_normals);
            _mesh.SetTangents(_tangents);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();

            _gameObject.transform.position = new Vector3(
                (_centerX + 0.5f) * _tileSize,
                0f,
                (_centerZ + 0.5f) * _tileSize);

            _building = false;
            _hasBuilt = true;
            _builtCenterX = _centerX;
            _builtCenterZ = _centerZ;
        }

        void BuildTriangles()
        {
            var index = 0;
            for (var ring = 0; ring < _radial; ring++)
            {
                var ringStart = ring * _angular;
                var nextRingStart = (ring + 1) * _angular;

                for (var a = 0; a < _angular; a++)
                {
                    var next = (a + 1) % _angular;
                    var innerCurrent = ringStart + a;
                    var innerNext = ringStart + next;
                    var outerCurrent = nextRingStart + a;
                    var outerNext = nextRingStart + next;

                    _triangles[index++] = innerCurrent;
                    _triangles[index++] = innerNext;
                    _triangles[index++] = outerCurrent;

                    _triangles[index++] = innerNext;
                    _triangles[index++] = outerNext;
                    _triangles[index++] = outerCurrent;
                }
            }
        }

        void BuildNormalsAndTangents()
        {
            for (var ring = 0; ring <= _radial; ring++)
            {
                var ringStart = ring * _angular;
                var previousRingStart = Mathf.Max(0, ring - 1) * _angular;
                var nextRingStart = Mathf.Min(_radial, ring + 1) * _angular;

                for (var a = 0; a < _angular; a++)
                {
                    var previous = (a - 1 + _angular) % _angular;
                    var next = (a + 1) % _angular;

                    var angular = _vertices[ringStart + next] - _vertices[ringStart + previous];
                    var radial = _vertices[nextRingStart + a] - _vertices[previousRingStart + a];

                    var normal = Vector3.Cross(angular, radial);
                    if (normal.sqrMagnitude < 1e-8f)
                        normal = Vector3.up;
                    else
                        normal.Normalize();

                    var tangent = new Vector3(1f, 0f, 0f) - normal * normal.x;
                    var tangentLength = tangent.sqrMagnitude;
                    if (tangentLength < 1e-6f)
                        tangent = Vector3.forward;
                    else
                        tangent *= 1f / Mathf.Sqrt(tangentLength);

                    var handedness = Vector3.Dot(Vector3.Cross(normal, tangent), Vector3.forward) < 0f
                        ? -1f
                        : 1f;

                    var index = ringStart + a;
                    _normals[index] = normal;
                    _tangents[index] = new Vector4(tangent.x, tangent.y, tangent.z, handedness);
                }
            }
        }

        void EnsureBuffers()
        {
            var vertexCount = _angular * (_radial + 1);
            if (_vertices.Length != vertexCount)
            {
                _vertices = new Vector3[vertexCount];
                _uvs = new Vector2[vertexCount];
                _normals = new Vector3[vertexCount];
                _tangents = new Vector4[vertexCount];
            }

            var triangleCount = _angular * _radial * 6;
            if (_triangles.Length != triangleCount)
                _triangles = new int[triangleCount];

            if (_cos.Length != _angular)
            {
                _cos = new float[_angular];
                _sin = new float[_angular];
                _inner = new float[_angular];
            }
        }

        void ComputeRingShape(float squareRadius)
        {
            var angleStep = Mathf.PI * 2f / _angular;

            for (var a = 0; a < _angular; a++)
            {
                var angle = a * angleStep;
                _cos[a] = Mathf.Cos(angle);
                _sin[a] = Mathf.Sin(angle);

                var square = squareRadius / Mathf.Max(Mathf.Abs(_cos[a]), Mathf.Abs(_sin[a]));
                _inner[a] = square * 0.99f;
            }
        }

        public void Dispose()
        {
            _building = false;

            if (_mesh != null)
            {
                DestroyObject(_mesh);
                _mesh = null;
            }

            if (_material != null)
            {
                DestroyObject(_material);
                _material = null;
            }

            if (_gameObject != null)
                DestroyObject(_gameObject);
        }

        static Material CreateHorizonMaterial(Material source)
        {
            if (source == null)
                return null;

            var material = new Material(source)
            {
                name = source.name + " (Horizon)",
                hideFlags = HideFlags.DontSave
            };

            material.SetFloat("_MainRoughness", 1f);
            material.SetFloat("_SlopeRoughness", 1f);
            material.SetFloat("_HighRoughness", 1f);
            material.SetFloat("_VariationRoughness", 1f);
            material.SetFloat("_NormalStrength", 0f);
            return material;
        }

        static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(obj);
            else
                UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
