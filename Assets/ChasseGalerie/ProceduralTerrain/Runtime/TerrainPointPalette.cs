using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [Serializable]
    public struct TerrainPointTypeRule
    {
        public TerrainPointType type;
        [Range(0f, 1f)] public float baseProbability;
        [Min(0f)] public float clusterStrength;
        [Min(0f)] public float clusterDecay;
        [Min(0f)] public float clusterRadius;
        [Min(0)] public int cooldownPoints;

        public TerrainPointTypeRule(
            TerrainPointType type,
            float baseProbability,
            float clusterStrength,
            float clusterDecay,
            float clusterRadius,
            int cooldownPoints)
        {
            this.type = type;
            this.baseProbability = baseProbability;
            this.clusterStrength = clusterStrength;
            this.clusterDecay = clusterDecay;
            this.clusterRadius = clusterRadius;
            this.cooldownPoints = cooldownPoints;
        }

        public static TerrainPointTypeRule CreateDefault(TerrainPointType type)
        {
            switch (type)
            {
                case TerrainPointType.Tree:
                    return new TerrainPointTypeRule(type, 0.9285f, 10f, 0.02f, 0f, 0);
                case TerrainPointType.Rock:
                    return new TerrainPointTypeRule(type, 0.05f, 20f, 2f, 4f, 3);
                case TerrainPointType.Building:
                    return new TerrainPointTypeRule(type, 0.02f, 400f, 3f, 14f, 20);
                case TerrainPointType.Obstacle:
                    return new TerrainPointTypeRule(type, 0.0015f, 0f, 1f, 0f, 0);
                default:
                    return new TerrainPointTypeRule(type, 0f, 0f, 1f, 0f, 0);
            }
        }
    }

    [CreateAssetMenu(menuName = "Chasse Galerie/Procedural Terrain/Point Palette", fileName = "PointPalette")]
    public sealed class TerrainPointPalette : ScriptableObject
    {
        [SerializeField] List<TerrainPointDefinition> definitions = new List<TerrainPointDefinition>();
        [SerializeField] List<TerrainPointTypeRule> typeRules = new List<TerrainPointTypeRule>();

        public IReadOnlyList<TerrainPointDefinition> Definitions => definitions;
        public IReadOnlyList<TerrainPointTypeRule> TypeRules => typeRules;
        public int DefinitionCount => definitions.Count;

        public TerrainPointDefinition GetDefinition(int index)
        {
            return index >= 0 && index < definitions.Count ? definitions[index] : null;
        }

        public bool TryGetRule(TerrainPointType type, out TerrainPointTypeRule rule)
        {
            for (var i = 0; i < typeRules.Count; i++)
            {
                if (typeRules[i].type != type)
                    continue;

                rule = typeRules[i];
                return true;
            }

            rule = TerrainPointTypeRule.CreateDefault(type);
            return false;
        }

        public float GetBaseProbability(TerrainPointType type)
        {
            return TryGetRule(type, out var rule) ? Mathf.Max(0f, rule.baseProbability) : 0f;
        }

        public bool HasDefinition(TerrainPointType type)
        {
            for (var i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];
                if (definition != null && definition.Type == type && definition.Mesh != null)
                    return true;
            }

            return false;
        }

        public bool HasRandomSpawnDefinition(TerrainPointType type)
        {
            for (var i = 0; i < definitions.Count; i++)
            {
                var definition = definitions[i];
                if (definition != null && definition.Type == type && definition.Mesh != null && definition.RandomSpawn)
                    return true;
            }

            return false;
        }

        public void NormalizeProbabilities()
        {
            var total = 0f;
            for (var i = 0; i < typeRules.Count; i++)
            {
                var rule = typeRules[i];
                rule.baseProbability = Mathf.Max(0f, rule.baseProbability);
                typeRules[i] = rule;
                total += rule.baseProbability;
            }

            if (total <= 0.0001f)
            {
                for (var i = 0; i < typeRules.Count; i++)
                {
                    var rule = typeRules[i];
                    rule.baseProbability = 1f / typeRules.Count;
                    typeRules[i] = rule;
                }
                return;
            }

            for (var i = 0; i < typeRules.Count; i++)
            {
                var rule = typeRules[i];
                rule.baseProbability /= total;
                typeRules[i] = rule;
            }
        }

        public void EnsureAllTypes()
        {
            for (var typeIndex = 0; typeIndex < TerrainPointGenerator.Types.Length; typeIndex++)
            {
                var type = TerrainPointGenerator.Types[typeIndex];
                var found = false;
                for (var ruleIndex = 0; ruleIndex < typeRules.Count; ruleIndex++)
                {
                    if (typeRules[ruleIndex].type != type)
                        continue;

                    found = true;
                    break;
                }

                if (!found)
                    typeRules.Add(TerrainPointTypeRule.CreateDefault(type));
            }
        }

        public void AddDefinition(TerrainPointDefinition definition)
        {
            if (definition != null && !definitions.Contains(definition))
                definitions.Add(definition);
        }

        public void SetTypeRule(TerrainPointTypeRule rule)
        {
            for (var i = 0; i < typeRules.Count; i++)
            {
                if (typeRules[i].type != rule.type)
                    continue;

                typeRules[i] = rule;
                return;
            }

            typeRules.Add(rule);
        }

        public void ClearDefinitions()
        {
            definitions.Clear();
        }

        void OnValidate()
        {
            EnsureAllTypes();
        }
    }
}
