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
        public int Queued => _queued.Count;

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

            if (tile.HasMesh && tile.MeshResolution == tile.DesiredMeshResolution)
                return;

            tile.BuildState = TerrainTileBuildState.Queued;
            _queued.Add(tile);
            _queue.Enqueue(tile);
        }

        public Mesh BuildSynchronous(TerrainTile tile, int resolution)
        {
            if (_shader == null || tile == null || tile.HeightMap == null)
                return null;

            resolution = Mathf.Clamp(resolution, 4, tile.HeightMap.Segments);
            var side = resolution + 1;
            var vertexCount = side * side + 4 * side;
            var indexCount = resolution * resolution * 6 + 4 * resolution * 12;
            var job = new BuildJob
            {
                Tile = tile,
                Resolution = resolution,
                Version = tile.Version,
                VertexCount = vertexCount,
                IndexCount = indexCount,
                VertexBuffer = new ComputeBuffer(vertexCount, VertexStride, ComputeBufferType.Structured),
                IndexBuffer = new ComputeBuffer(indexCount, 4, ComputeBufferType.Structured),
                Vertices = new TerrainTessellationVertex[vertexCount],
                Indices = new uint[indexCount]
            };

            try
            {
                Bind(job);
                _shader.Dispatch(_vertexKernel, (vertexCount + 63) / 64, 1, 1);
                _shader.Dispatch(_indexKernel, (indexCount + 63) / 64, 1, 1);
                job.VertexBuffer.GetData(job.Vertices);
                job.IndexBuffer.GetData(job.Indices);
                return BuildMesh(job);
            }
            finally
            {
                job.VertexBuffer.Dispose();
                job.IndexBuffer.Dispose();
            }
        }

        public void Update()
        {
            if (_disposed || _shader == null)
                return;

            while (InFlight < _maxInFlight && _queue.Count > 0)
            {
                var tile = _queue.Dequeue();
                _queued.Remove(tile);

                if (tile.IsDisposed || tile.HeightMap == null)
                    continue;

                var resolution = Mathf.Clamp(tile.DesiredMeshResolution, 4, tile.HeightMap.Segments);
                if (tile.HasMesh && tile.MeshResolution == resolution)
                {
                    tile.BuildState = TerrainTileBuildState.Idle;
                    continue;
                }

                StartBuild(tile, resolution);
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
                tile.AssignMesh(mesh, job.Resolution);
            }
            else if (job.Failed && !tile.IsDisposed)
            {
                tile.MeshBuildFailed = true;
                Debug.LogWarning($"Procedural terrain: mesh build failed for tile {tile.Coordinate}.");
            }

            tile.BuildState = TerrainTileBuildState.Idle;

            if (!_disposed && !job.Failed && !tile.IsDisposed && tile.DesiredMeshResolution != tile.MeshResolution)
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

            mesh.SetVertexBufferParams(job.VertexCount, VertexLayout);
            mesh.SetVertexBufferData(job.Vertices, 0, 0, job.VertexCount, 0, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetIndexBufferParams(job.IndexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(job.Indices, 0, 0, job.IndexCount, MeshUpdateFlags.DontRecalculateBounds);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, job.IndexCount, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds);

            mesh.bounds = tile.LocalBounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            _disposed = true;
            _queue.Clear();
            _queued.Clear();
        }
    }
}
