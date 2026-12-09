using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GoalTree : MonoBehaviour
    {
        private const int ConeSegments = 24;
        private const int SphereSegments = 16;
        private const int SphereRings = 10;
        private const int MaxPointLights = 8;

        private readonly List<Material> _materials = new List<Material>();
        private Mesh _cone;
        private Mesh _cylinder;
        private Mesh _sphere;

        public static GoalTree Build(Transform parent, Vector3 position, DestinationConfig config, int seed)
        {
            var host = new GameObject("Christmas Tree");
            host.transform.SetParent(parent, false);
            host.transform.position = position;

            var tree = host.AddComponent<GoalTree>();
            tree.BuildShape(config, seed);
            return tree;
        }

        private void OnDestroy()
        {
            for (var i = 0; i < _materials.Count; i++)
            {
                if (_materials[i] != null)
                    Destroy(_materials[i]);
            }

            if (_cone != null) Destroy(_cone);
            if (_cylinder != null) Destroy(_cylinder);
            if (_sphere != null) Destroy(_sphere);
        }

        private void BuildShape(DestinationConfig config, int seed)
        {
            var random = new System.Random(seed);
            var height = Mathf.Max(1f, config.TreeHeight);
            var radius = Mathf.Max(0.5f, config.TreeRadius);
            var tiers = Mathf.Max(2, config.TreeTiers);

            _cone = BuildConeMesh(radius, height, ConeSegments);
            _cylinder = BuildCylinderMesh(radius * 0.16f, height * 0.32f, ConeSegments);
            _sphere = BuildSphereMesh(0.5f, SphereSegments, SphereRings);

            var trunkMaterial = CreateLitMaterial("Tree Trunk", config.TrunkColor, 0.1f, 0f, 0f);
            var foliageMaterial = CreateLitMaterial("Tree Foliage", config.FoliageColor, 0.18f, 0f, 0f);

            AddPart("Trunk", _cylinder, trunkMaterial, new Vector3(0f, 0f, 0f), Vector3.one);

            var tierHeight = height * 0.28f;
            var tierBase = height * 0.08f;
            var tierStep = height * 0.7f / (tiers - 1);
            var apex = tierBase + tierStep * (tiers - 1) + tierHeight;

            for (var i = 0; i < tiers; i++)
            {
                var t = i / (float)(tiers - 1);
                var tierRadius = Mathf.Lerp(radius, radius * 0.16f, t);
                var tint = Color.Lerp(config.FoliageColor, config.FoliageColor * 1.35f, t);
                var material = i == 0
                    ? foliageMaterial
                    : CreateLitMaterial("Tree Foliage " + i, tint, 0.18f, 0f, 0f);

                AddPart(
                    "Tier " + i,
                    _cone,
                    material,
                    new Vector3(0f, tierBase + tierStep * i, 0f),
                    new Vector3(tierRadius / radius, tierHeight / height, tierRadius / radius));
            }

            ScatterBaubles(config, random, tierBase, tierStep, tierHeight, radius, tiers);
            ScatterLights(config, tierBase, tierStep, tierHeight, radius, tiers, apex);
            AddStar(config, apex);
        }

        private void ScatterBaubles(
            DestinationConfig config,
            System.Random random,
            float tierBase,
            float tierStep,
            float tierHeight,
            float radius,
            int tiers)
        {
            var count = Mathf.Max(0, config.BaubleCount);

            if (count == 0)
                return;

            var palette = config.BaubleColors != null && config.BaubleColors.Length > 0
                ? config.BaubleColors
                : new[] { new Color(0.95f, 0.12f, 0.16f) };

            var materials = new Dictionary<Color, Material>();

            for (var i = 0; i < count; i++)
            {
                var tier = random.Next(tiers);
                var t = tier / (float)(tiers - 1);
                var tierRadius = Mathf.Lerp(radius, radius * 0.16f, t);
                var f = 0.12f + (float)random.NextDouble() * 0.68f;
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var surface = tierRadius * (1f - f);

                var local = new Vector3(
                    Mathf.Cos(angle) * surface,
                    tierBase + tierStep * tier + f * tierHeight,
                    Mathf.Sin(angle) * surface);

                var color = palette[random.Next(palette.Length)];

                if (!materials.TryGetValue(color, out var material))
                {
                    material = CreateLitMaterial("Bauble " + color.ToString("F2"), color, 0.92f, 0.15f, config.BaubleGlow);
                    materials.Add(color, material);
                }

                var size = Mathf.Max(0.05f, config.BaubleSize) * (0.8f + (float)random.NextDouble() * 0.4f);
                AddPart("Bauble " + i, _sphere, material, local, Vector3.one * (size * 2f));
            }
        }

        private void ScatterLights(
            DestinationConfig config,
            float tierBase,
            float tierStep,
            float tierHeight,
            float radius,
            int tiers,
            float apex)
        {
            var count = Mathf.Max(0, config.LightCount);

            if (count == 0)
                return;

            var bulbMaterial = CreateLitMaterial("Tree Light", config.StarColor, 0.5f, 0f, config.BaubleGlow * 2f);
            var bulbSize = Mathf.Max(0.08f, config.BaubleSize * 0.45f);

            for (var i = 0; i < count; i++)
            {
                var t = count == 1 ? 0.5f : i / (float)(count - 1);
                var y = Mathf.Lerp(tierBase + tierStep * 0.2f, apex * 0.9f, t);
                var silhouette = radius * (1f - Mathf.Clamp01((y - tierBase) / Mathf.Max(0.01f, apex - tierBase)));
                var angle = t * Mathf.PI * 2f * 3.4f + 0.6f;

                var local = new Vector3(
                    Mathf.Cos(angle) * silhouette * 0.92f,
                    y,
                    Mathf.Sin(angle) * silhouette * 0.92f);

                var bulb = AddPart("Light " + i, _sphere, bulbMaterial, local, Vector3.one * (bulbSize * 2f));
                bulb.shadowCastingMode = ShadowCastingMode.Off;
                bulb.receiveShadows = false;

                if (i >= MaxPointLights)
                    continue;

                var lightObject = new GameObject("Light " + i);
                lightObject.transform.SetParent(transform, false);
                lightObject.transform.localPosition = local;

                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = config.StarColor;
                light.intensity = config.LightIntensity;
                light.range = Mathf.Max(1f, config.LightRange);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
            }
        }

        private void AddStar(DestinationConfig config, float apex)
        {
            var material = CreateLitMaterial("Tree Star", config.StarColor, 0.6f, 0f, config.BaubleGlow * 3f);
            var star = AddPart("Star", _sphere, material, new Vector3(0f, apex, 0f), Vector3.one * (Mathf.Max(0.6f, config.TreeRadius * 0.11f) * 2f));
            star.shadowCastingMode = ShadowCastingMode.Off;
            star.receiveShadows = false;

            var lightObject = new GameObject("Star Light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, apex, 0f);

            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = config.StarColor;
            light.intensity = config.LightIntensity * 1.5f;
            light.range = Mathf.Max(1f, config.LightRange * 1.6f);
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        private Renderer AddPart(string name, Mesh mesh, Material material, Vector3 localPosition, Vector3 localScale)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return renderer;
        }

        private Material CreateLitMaterial(string name, Color color, float smoothness, float metallic, float emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
                shader = Shader.Find("Standard");

            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);

            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            _materials.Add(material);
            return material;
        }

        private static Mesh BuildConeMesh(float radius, float height, int segments)
        {
            var vertices = new Vector3[segments + 1];
            var normals = new Vector3[segments + 1];
            var triangles = new int[segments * 3];

            vertices[0] = new Vector3(0f, height, 0f);
            normals[0] = Vector3.up;

            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i + 1] = direction * radius;
                normals[i + 1] = direction;

                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % segments;
                triangles[i * 3 + 2] = 1 + i;
            }

            var mesh = new Mesh { name = "Goal Cone" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCylinderMesh(float radius, float height, int segments)
        {
            var vertices = new List<Vector3>(segments * 4 + 2);
            var normals = new List<Vector3>(segments * 4 + 2);
            var triangles = new List<int>(segments * 12);

            for (var i = 0; i < segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices.Add(direction * radius);
                normals.Add(direction);
                vertices.Add(direction * radius + Vector3.up * height);
                normals.Add(direction);
            }

            for (var i = 0; i < segments; i++)
            {
                var next = (i + 1) % segments;
                var bottom = i * 2;
                var top = bottom + 1;
                var nextBottom = next * 2;
                var nextTop = nextBottom + 1;

                triangles.Add(bottom);
                triangles.Add(top);
                triangles.Add(nextTop);

                triangles.Add(bottom);
                triangles.Add(nextTop);
                triangles.Add(nextBottom);
            }

            var centerBottom = vertices.Count;
            vertices.Add(Vector3.zero);
            normals.Add(Vector3.down);
            var centerTop = vertices.Count;
            vertices.Add(Vector3.up * height);
            normals.Add(Vector3.up);

            for (var i = 0; i < segments; i++)
            {
                var next = (i + 1) % segments;

                triangles.Add(centerBottom);
                triangles.Add(next * 2);
                triangles.Add(i * 2);

                triangles.Add(centerTop);
                triangles.Add(i * 2 + 1);
                triangles.Add(next * 2 + 1);
            }

            var mesh = new Mesh { name = "Goal Cylinder" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSphereMesh(float radius, int segments, int rings)
        {
            var vertices = new List<Vector3>((rings + 1) * (segments + 1));
            var triangles = new List<int>(rings * segments * 6);

            for (var ring = 0; ring <= rings; ring++)
            {
                var v = ring / (float)rings;
                var phi = v * Mathf.PI;

                for (var segment = 0; segment <= segments; segment++)
                {
                    var u = segment / (float)segments;
                    var theta = u * Mathf.PI * 2f;

                    vertices.Add(new Vector3(
                        Mathf.Sin(phi) * Mathf.Cos(theta),
                        Mathf.Cos(phi),
                        Mathf.Sin(phi) * Mathf.Sin(theta)) * radius);
                }
            }

            for (var ring = 0; ring < rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var current = ring * (segments + 1) + segment;
                    var next = current + segments + 1;

                    triangles.Add(current);
                    triangles.Add(next);
                    triangles.Add(current + 1);

                    triangles.Add(current + 1);
                    triangles.Add(next);
                    triangles.Add(next + 1);
                }
            }

            var mesh = new Mesh { name = "Goal Sphere" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
