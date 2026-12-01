using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.ProceduralTerrain
{
    public sealed class TerrainMeshBuilder
    {
        const int VertexStride = 48;
        static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        sealed class BuildJob
        {
            public TerrainTile Tile;
            public int Resolution;
            public int Version;
            public Vector4 EdgeResolutions;
            public int VertexCount;
            public int IndexCount;
            public ComputeBuffer VertexBuffer;
            public ComputeBuffer IndexBuffer;
            public TerrainTessellationVertex[] Vertices;
            public uint[] Indices;
            public bool VerticesReady;
            public bool IndicesReady;
            public bool VertexRequestDone;
            public bool IndexRequestDone;
            public bool Failed;
            public bool Finished;
        }

        readonly ComputeShader _shader;
        readonly int _vertexKernel;
        readonly int _indexKernel;
        readonly int _maxInFlight;
        readonly Queue<TerrainTile> _queue = new Queue<TerrainTile>();
        readonly HashSet<TerrainTile> _queued = new HashSet<TerrainTile>();
        bool _disposed;

        public int InFlight { get; private set; }

        public TerrainMeshBuilder(ComputeShader shader, int maxInFlight)
        {
            _shader = shader;
            _maxInFlight = Mathf.Max(1, maxInFlight);
            if (_shader != null)
            {
                _vertexKernel = _shader.FindKernel("CSBuildVertices");
                _indexKernel = _shader.FindKernel("CSBuildIndices");
            }
        }

        public void Request(TerrainTile tile)
        {
            if (_disposed || _shader == null || tile == null || tile.IsDisposed || tile.HeightMap == null)
                return;

            if (tile.MeshBuildFailed || tile.BuildState != TerrainTileBuildState.Idle)
                return;

            if (tile.HasMesh && tile.MeshResolution == tile.DesiredMeshResolution &&
                tile.MeshEdgeResolutions == tile.EdgeResolutions)
                return;

            tile.BuildState = TerrainTileBuildState.Queued;
            _queued.Add(tile);
            _queue.Enqueue(tile);
        }

        public void Update()
        {
            if (_disposed || _shader == null)
                return;

            while (InFlight < _maxInFlight && _queue.Count > 0)
            {
                var tile = _queue.Dequeue();
                _queued.Remove(tile);

                if (tile == null || tile.IsDisposed || tile.HeightMap == null)
                    continue;

                var resolution = Mathf.Clamp(tile.DesiredMeshResolution, 4, tile.HeightMap.Segments);
                if (tile.HasMesh && tile.MeshResolution == resolution &&
                    tile.MeshEdgeResolutions == tile.EdgeResolutions)
                {
                    tile.BuildState = TerrainTileBuildState.Idle;
                    continue;
                }

                if (Application.isPlaying)
                    StartBuild(tile, resolution);
                else
                    BuildImmediate(tile, resolution);
            }
        }

        void StartBuild(TerrainTile tile, int resolution)
        {
            tile.BuildState = TerrainTileBuildState.Building;
            var side = resolution + 1;
            var vertexCount = side * side + 4 * side;
            var indexCount = resolution * resolution * 6 + 4 * resolution * 12;

            var job = new BuildJob
            {
                Tile = tile,
                Resolution = resolution,
                Version = tile.Version,
                EdgeResolutions = tile.EdgeResolutions,
                VertexCount = vertexCount,
                IndexCount = indexCount,
                VertexBuffer = new ComputeBuffer(vertexCount, VertexStride, ComputeBufferType.Structured),
                IndexBuffer = new ComputeBuffer(indexCount, 4, ComputeBufferType.Structured),
                Vertices = new TerrainTessellationVertex[vertexCount],
                Indices = new uint[indexCount]
            };

            InFlight++;
            Bind(job);
            _shader.Dispatch(_vertexKernel, (vertexCount + 63) / 64, 1, 1);
            _shader.Dispatch(_indexKernel, (indexCount + 63) / 64, 1, 1);

            AsyncGPUReadback.Request(job.VertexBuffer, request => OnVerticesReadback(job, request));
            AsyncGPUReadback.Request(job.IndexBuffer, request => OnIndicesReadback(job, request));
        }

        void Bind(BuildJob job)
        {
            var tile = job.Tile;
            _shader.SetTexture(_vertexKernel, "_HeightMap", tile.HeightMap.Texture);
            _shader.SetBuffer(_vertexKernel, "_Vertices", job.VertexBuffer);
            _shader.SetInt("_VertexResolution", job.Resolution);
            _shader.SetInt("_HeightResolution", tile.HeightMap.Segments);
            _shader.SetFloat("_TileSize", tile.TileSize);
            _shader.SetFloat("_SkirtDepth", Mathf.Max(0.5f, tile.WorldBounds.size.x * 0.025f));
            _shader.SetVector("_EdgeResolutions", job.EdgeResolutions);
            _shader.SetVector("_UVRotation", new Vector4(tile.Visuals.RotationCos, tile.Visuals.RotationSin, 0f, 0f));
            _shader.SetVector("_UVMirror", new Vector4(tile.Visuals.MirrorX, tile.Visuals.MirrorY, 0f, 0f));
            _shader.SetBuffer(_indexKernel, "_Indices", job.IndexBuffer);
        }

        void OnVerticesReadback(BuildJob job, AsyncGPUReadbackRequest request)
        {
            job.VertexRequestDone = true;
            if (request.hasError)
            {
                job.Failed = true;
            }
            else
            {
                request.GetData<TerrainTessellationVertex>().CopyTo(job.Vertices);
                job.VerticesReady = true;
            }

            TryFinish(job);
        }

        void OnIndicesReadback(BuildJob job, AsyncGPUReadbackRequest request)
        {
            job.IndexRequestDone = true;
            if (request.hasError)
            {
                job.Failed = true;
            }
            else
            {
                request.GetData<uint>().CopyTo(job.Indices);
                job.IndicesReady = true;
            }

            TryFinish(job);
        }

        void TryFinish(BuildJob job)
        {
            if (job.Finished || !job.VertexRequestDone || !job.IndexRequestDone)
                return;

            job.Finished = true;
            var tile = job.Tile;
            job.VertexBuffer.Dispose();
            job.IndexBuffer.Dispose();
            InFlight = Mathf.Max(0, InFlight - 1);

            if (!_disposed && !job.Failed && !tile.IsDisposed && tile.Version == job.Version)
            {
                var mesh = BuildMesh(job);
                tile.AssignMesh(mesh, job.Resolution, job.EdgeResolutions);
            }
            else if (job.Failed && !tile.IsDisposed)
            {
                tile.MeshBuildFailed = true;
                Debug.LogWarning($"Procedural terrain: mesh build failed for tile {tile.Coordinate}.");
            }

            tile.BuildState = TerrainTileBuildState.Idle;

            if (!_disposed && !job.Failed && !tile.IsDisposed &&
                (tile.DesiredMeshResolution != tile.MeshResolution ||
                 tile.EdgeResolutions != tile.MeshEdgeResolutions))
                Request(tile);
        }

        static Mesh BuildMesh(BuildJob job)
        {
            var tile = job.Tile;
            var mesh = new Mesh
            {
                name = $"Terrain Mesh {tile.Coordinate.x},{tile.Coordinate.y} ({job.Resolution})",
                hideFlags = HideFlags.DontSave
            };

            var count = job.VertexCount;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = new Vector4[count];
            var uvs = new Vector2[count];

            for (var i = 0; i < count; i++)
            {
                var vertex = job.Vertices[i];
                positions[i] = vertex.Position;
                normals[i] = vertex.Normal;
                tangents[i] = vertex.Tangent;
                uvs[i] = vertex.Uv;
            }

            mesh.SetVertices(positions, 0, count);
            mesh.SetNormals(normals, 0, count);
            mesh.SetTangents(tangents, 0, count);
            mesh.SetUVs(0, uvs);

            var indices = new int[job.IndexCount];
            for (var i = 0; i < job.IndexCount; i++)
                indices[i] = (int)job.Indices[i];

            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = tile.LocalBounds;
            return mesh;
        }

        void BuildImmediate(TerrainTile tile, int resolution)
        {
            try
            {
                BuildImmediateCore(tile, resolution);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        void BuildImmediateCore(TerrainTile tile, int resolution)
        {
            var heightMap = tile.HeightMap;
            if (heightMap == null)
            {
                tile.BuildState = TerrainTileBuildState.Idle;
                return;
            }

            var side = resolution + 1;
            var step = tile.TileSize / resolution;
            var vertices = new TerrainTessellationVertex[side * side];

            for (var z = 0; z < side; z++)
            {
                for (var x = 0; x < side; x++)
                {
                    var localX = x * step;
                    var localZ = z * step;
                    var height = heightMap.SampleLocalHeight(localX, localZ);
                    height = SnapEdgeHeight(heightMap, tile.EdgeResolutions, resolution, x, z, height);
                    vertices[z * side + x] = new TerrainTessellationVertex
                    {
                        Position = new Vector3(localX, height, localZ),
                        Normal = heightMap.SampleLocalNormal(localX, localZ),
                        Tangent = new Vector4(1f, 0f, 0f, -1f),
                        Uv = new Vector2((float)x / resolution, (float)z / resolution)
                    };
                }
            }

            var indices = new uint[resolution * resolution * 6];
            var index = 0;

            for (var z = 0; z < resolution; z++)
            {
                for (var x = 0; x < resolution; x++)
                {
                    var i0 = (uint)(z * side + x);
                    var i1 = i0 + 1;
                    var i2 = (uint)((z + 1) * side + x);
                    var i3 = i2 + 1;

                    indices[index++] = i0;
                    indices[index++] = i2;
                    indices[index++] = i1;
                    indices[index++] = i1;
                    indices[index++] = i2;
                    indices[index++] = i3;
                }
            }

            var job = new BuildJob
            {
                Tile = tile,
                Resolution = resolution,
                Version = tile.Version,
                EdgeResolutions = tile.EdgeResolutions,
                VertexCount = vertices.Length,
                IndexCount = indices.Length,
                Vertices = vertices,
                Indices = indices
            };

            tile.AssignMesh(BuildMesh(job), resolution, job.EdgeResolutions);
            tile.BuildState = TerrainTileBuildState.Idle;
        }

        static float SnapEdgeHeight(
            TerrainHeightMap heightMap,
            Vector4 edgeResolutions,
            int resolution,
            int x,
            int z,
            float height)
        {
            if (x == 0)
                height = SnapEdge(heightMap, z, resolution, (int)edgeResolutions.x, true, 0f, height);
            if (x == resolution)
                height = SnapEdge(heightMap, z, resolution, (int)edgeResolutions.y, true, resolution, height);
            if (z == 0)
                height = SnapEdge(heightMap, x, resolution, (int)edgeResolutions.z, false, 0f, height);
            if (z == resolution)
                height = SnapEdge(heightMap, x, resolution, (int)edgeResolutions.w, false, resolution, height);
            return height;
        }

        static float SnapEdge(
            TerrainHeightMap heightMap,
            int along,
            int resolution,
            int neighborResolution,
            bool alongZ,
            float fixedGrid,
            float height)
        {
            if (neighborResolution <= 0 || neighborResolution >= resolution || resolution % neighborResolution != 0)
                return height;

            var ratio = resolution / neighborResolution;
            var a0 = (along / ratio) * ratio;
            var a1 = Mathf.Min(a0 + ratio, resolution);
            if (a1 <= a0)
                return height;

            var t = (along - a0) / (float)ratio;
            var step = heightMap.TileSize / resolution;
            var fixedLocal = fixedGrid * step;
            var local0 = a0 * step;
            var local1 = a1 * step;
            var h0 = alongZ
                ? heightMap.SampleLocalHeight(fixedLocal, local0)
                : heightMap.SampleLocalHeight(local0, fixedLocal);
            var h1 = alongZ
                ? heightMap.SampleLocalHeight(fixedLocal, local1)
                : heightMap.SampleLocalHeight(local1, fixedLocal);
            return Mathf.Lerp(h0, h1, t);
        }

        public void Dispose()
        {
            _disposed = true;
            _queue.Clear();
            _queued.Clear();
        }
    }
}
