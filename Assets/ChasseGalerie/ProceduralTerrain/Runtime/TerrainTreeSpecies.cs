using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    public enum TerrainTreeSpecies : byte
    {
        None = 0,
        SugarMaple = 1,
        YellowBirch = 2,
        BalsamFir = 3,
        WhiteBirch = 4,
        Aspen = 5,
        BlackSpruce = 6,
        WhiteSpruce = 7,
        Cedar = 8,
        Beech = 9,
        RedMaple = 10,
        WhitePine = 11,
        JackPine = 12,
        RedPine = 13,
        Larch = 14,
        OtherDeciduous = 15,
        OtherConifer = 16,
        Other = 17
    }

    public readonly struct TerrainTreeSpeciesInfo
    {
        public readonly string Code;
        public readonly bool Evergreen;
        public readonly Color Color;
        public readonly float MinHeight;
        public readonly float MaxHeight;
        public readonly float CrownRatio;

        public TerrainTreeSpeciesInfo(string code, bool evergreen, Color color, float minHeight, float maxHeight, float crownRatio)
        {
            Code = code;
            Evergreen = evergreen;
            Color = color;
            MinHeight = minHeight;
            MaxHeight = maxHeight;
            CrownRatio = crownRatio;
        }
    }

    public static class TerrainTreeSpeciesCatalog
    {
        static readonly Color Snow = new Color(0.93f, 0.95f, 0.97f);

        static readonly TerrainTreeSpecies[] SpeciesList =
        {
            TerrainTreeSpecies.SugarMaple,
            TerrainTreeSpecies.YellowBirch,
            TerrainTreeSpecies.BalsamFir,
            TerrainTreeSpecies.WhiteBirch,
            TerrainTreeSpecies.Aspen,
            TerrainTreeSpecies.BlackSpruce,
            TerrainTreeSpecies.WhiteSpruce,
            TerrainTreeSpecies.Cedar,
            TerrainTreeSpecies.Beech,
            TerrainTreeSpecies.RedMaple,
            TerrainTreeSpecies.WhitePine,
            TerrainTreeSpecies.JackPine,
            TerrainTreeSpecies.RedPine,
            TerrainTreeSpecies.Larch,
            TerrainTreeSpecies.OtherDeciduous,
            TerrainTreeSpecies.OtherConifer,
            TerrainTreeSpecies.Other
        };

        static readonly TerrainTreeSpeciesInfo[] Infos =
        {
            new TerrainTreeSpeciesInfo(string.Empty, false, Color.clear, 0f, 0f, 0f),
            new TerrainTreeSpeciesInfo("ES", false, Winter(new Color(0.72f, 0.62f, 0.46f), 0.82f), 18f, 28f, 0.45f),
            new TerrainTreeSpeciesInfo("BJ", false, Winter(new Color(0.74f, 0.67f, 0.50f), 0.82f), 15f, 22f, 0.40f),
            new TerrainTreeSpeciesInfo("SB", true, Winter(new Color(0.18f, 0.36f, 0.24f), 0.22f), 15f, 25f, 0.28f),
            new TerrainTreeSpeciesInfo("BP", false, Winter(new Color(0.80f, 0.78f, 0.72f), 0.80f), 12f, 20f, 0.38f),
            new TerrainTreeSpeciesInfo("PE", false, Winter(new Color(0.72f, 0.66f, 0.54f), 0.82f), 15f, 25f, 0.38f),
            new TerrainTreeSpeciesInfo("EN", true, Winter(new Color(0.14f, 0.28f, 0.25f), 0.22f), 12f, 22f, 0.25f),
            new TerrainTreeSpeciesInfo("EB", true, Winter(new Color(0.23f, 0.42f, 0.35f), 0.22f), 15f, 25f, 0.27f),
            new TerrainTreeSpeciesInfo("TO", true, Winter(new Color(0.23f, 0.35f, 0.23f), 0.22f), 8f, 15f, 0.30f),
            new TerrainTreeSpeciesInfo("HG", false, Winter(new Color(0.74f, 0.70f, 0.62f), 0.82f), 18f, 28f, 0.48f),
            new TerrainTreeSpeciesInfo("ER", false, Winter(new Color(0.76f, 0.65f, 0.56f), 0.82f), 15f, 22f, 0.45f),
            new TerrainTreeSpeciesInfo("PB", true, Winter(new Color(0.21f, 0.42f, 0.26f), 0.22f), 20f, 32f, 0.30f),
            new TerrainTreeSpeciesInfo("PG", true, Winter(new Color(0.29f, 0.42f, 0.24f), 0.22f), 12f, 22f, 0.28f),
            new TerrainTreeSpeciesInfo("PR", true, Winter(new Color(0.35f, 0.44f, 0.22f), 0.22f), 18f, 28f, 0.30f),
            new TerrainTreeSpeciesInfo("ML", false, Winter(new Color(0.78f, 0.76f, 0.68f), 0.82f), 12f, 20f, 0.30f),
            new TerrainTreeSpeciesInfo("FEU", false, Winter(new Color(0.76f, 0.73f, 0.65f), 0.82f), 15f, 25f, 0.42f),
            new TerrainTreeSpeciesInfo("RES", true, Winter(new Color(0.23f, 0.35f, 0.27f), 0.22f), 12f, 22f, 0.28f),
            new TerrainTreeSpeciesInfo("AUT", false, Winter(new Color(0.74f, 0.72f, 0.66f), 0.82f), 12f, 22f, 0.40f)
        };

        static readonly Dictionary<string, TerrainTreeSpecies> Codes = new Dictionary<string, TerrainTreeSpecies>
        {
            { "ES", TerrainTreeSpecies.SugarMaple },
            { "BJ", TerrainTreeSpecies.YellowBirch },
            { "SB", TerrainTreeSpecies.BalsamFir },
            { "BP", TerrainTreeSpecies.WhiteBirch },
            { "PE", TerrainTreeSpecies.Aspen },
            { "EN", TerrainTreeSpecies.BlackSpruce },
            { "EB", TerrainTreeSpecies.WhiteSpruce },
            { "TO", TerrainTreeSpecies.Cedar },
            { "HG", TerrainTreeSpecies.Beech },
            { "ER", TerrainTreeSpecies.RedMaple },
            { "PB", TerrainTreeSpecies.WhitePine },
            { "PG", TerrainTreeSpecies.JackPine },
            { "PR", TerrainTreeSpecies.RedPine },
            { "ML", TerrainTreeSpecies.Larch },
            { "FT", TerrainTreeSpecies.OtherDeciduous },
            { "FN", TerrainTreeSpecies.OtherDeciduous },
            { "FX", TerrainTreeSpecies.OtherDeciduous },
            { "FO", TerrainTreeSpecies.OtherDeciduous },
            { "PU", TerrainTreeSpecies.OtherDeciduous },
            { "SE", TerrainTreeSpecies.OtherDeciduous },
            { "TA", TerrainTreeSpecies.OtherDeciduous },
            { "FH", TerrainTreeSpecies.OtherDeciduous },
            { "EV", TerrainTreeSpecies.OtherDeciduous },
            { "EA", TerrainTreeSpecies.OtherDeciduous },
            { "BG", TerrainTreeSpecies.OtherDeciduous },
            { "FR", TerrainTreeSpecies.OtherDeciduous },
            { "OR", TerrainTreeSpecies.OtherDeciduous },
            { "CH", TerrainTreeSpecies.OtherDeciduous },
            { "PS", TerrainTreeSpecies.OtherDeciduous },
            { "RX", TerrainTreeSpecies.OtherConifer },
            { "RZ", TerrainTreeSpecies.OtherConifer },
            { "CR", TerrainTreeSpecies.OtherConifer },
            { "EP", TerrainTreeSpecies.OtherConifer },
            { "EO", TerrainTreeSpecies.Other },
            { "EU", TerrainTreeSpecies.Other },
            { "FZ", TerrainTreeSpecies.Other },
            { "PA", TerrainTreeSpecies.Other },
            { "PH", TerrainTreeSpecies.Other },
            { "MH", TerrainTreeSpecies.Other }
        };

        public static IReadOnlyList<TerrainTreeSpecies> All => SpeciesList;

        public static TerrainTreeSpeciesInfo Get(TerrainTreeSpecies species)
        {
            var index = (int)species;
            return index >= 0 && index < Infos.Length ? Infos[index] : Infos[0];
        }

        public static TerrainTreeSpecies FromCode(string code)
        {
            if (string.IsNullOrEmpty(code))
                return TerrainTreeSpecies.None;

            return Codes.TryGetValue(code.ToUpperInvariant(), out var species) ? species : TerrainTreeSpecies.Other;
        }

        static Color Winter(Color color, float snow)
        {
            return Color.Lerp(color, Snow, snow);
        }
    }
}
