using System.Runtime.InteropServices;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [StructLayout(LayoutKind.Sequential)]
    public struct TerrainTessellationVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector4 Tangent;
        public Vector2 Uv;
    }
}
