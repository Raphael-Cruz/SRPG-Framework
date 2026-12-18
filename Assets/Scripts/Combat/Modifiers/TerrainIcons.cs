using System.Collections.Generic;
using UnityEngine;

/// <summary>The kinds of terrain of the battle maps (one icon each in the terrain sprite sheet).</summary>
public enum TerrainKind
{
    Unknown,
    Plains, Road, Forest, DenseForest, Mountain, Hill, Desert, Sand,
    River, ShallowWater, DeepWater, Swamp, Bridge, Fort, Castle, Throne,
    Village, Ruins, Pillar, Cliff, Lava, Snow, Ice, Indoor,
    Stairs, Wall, Door, HealingTile, Ballista, BreakableWall, Snag,
}

/// <summary>
/// The terrain icons: the sprites sliced from Resources/UI/TerrainIcons/Terrain Icon Sprite Sheet (named after
/// <see cref="TerrainKind"/>; "Unknown" is the compass), and the terrain names in English / Portuguese.
/// </summary>
public static class TerrainIcons
{
    public const string SheetPath = "UI/TerrainIcons/Terrain Icon Sprite Sheet";

    static Dictionary<string, Sprite> _sprites;

    public static Sprite Get(TerrainKind kind)
    {
        if (_sprites == null)
        {
            _sprites = new Dictionary<string, Sprite>();
            foreach (Sprite s in Resources.LoadAll<Sprite>(SheetPath)) _sprites[s.name] = s;
        }
        if (_sprites.TryGetValue(kind.ToString(), out Sprite sp)) return sp;
        return _sprites.TryGetValue(nameof(TerrainKind.Unknown), out sp) ? sp : null;
    }

    public static LocalizedText Name(TerrainKind kind)
    {
        switch (kind)
        {
            case TerrainKind.Plains: return new LocalizedText("Plains", "Planície");
            case TerrainKind.Road: return new LocalizedText("Road", "Estrada");
            case TerrainKind.Forest: return new LocalizedText("Forest", "Floresta");
            case TerrainKind.DenseForest: return new LocalizedText("Dense Forest", "Floresta Densa");
            case TerrainKind.Mountain: return new LocalizedText("Mountain", "Montanha");
            case TerrainKind.Hill: return new LocalizedText("Hill", "Colina");
            case TerrainKind.Desert: return new LocalizedText("Desert", "Deserto");
            case TerrainKind.Sand: return new LocalizedText("Sand", "Areia");
            case TerrainKind.River: return new LocalizedText("River", "Rio");
            case TerrainKind.ShallowWater: return new LocalizedText("Shallow Water", "Água Rasa");
            case TerrainKind.DeepWater: return new LocalizedText("Deep Water", "Água Profunda");
            case TerrainKind.Swamp: return new LocalizedText("Swamp", "Pântano");
            case TerrainKind.Bridge: return new LocalizedText("Bridge", "Ponte");
            case TerrainKind.Fort: return new LocalizedText("Fort", "Forte");
            case TerrainKind.Castle: return new LocalizedText("Castle", "Castelo");
            case TerrainKind.Throne: return new LocalizedText("Throne", "Trono");
            case TerrainKind.Village: return new LocalizedText("Village", "Vila");
            case TerrainKind.Ruins: return new LocalizedText("Ruins", "Ruínas");
            case TerrainKind.Pillar: return new LocalizedText("Pillar", "Pilar");
            case TerrainKind.Cliff: return new LocalizedText("Cliff", "Penhasco");
            case TerrainKind.Lava: return new LocalizedText("Lava", "Lava");
            case TerrainKind.Snow: return new LocalizedText("Snow", "Neve");
            case TerrainKind.Ice: return new LocalizedText("Ice", "Gelo");
            case TerrainKind.Indoor: return new LocalizedText("Indoor", "Interior");
            case TerrainKind.Stairs: return new LocalizedText("Stairs", "Escadaria");
            case TerrainKind.Wall: return new LocalizedText("Wall", "Muralha");
            case TerrainKind.Door: return new LocalizedText("Door", "Porta");
            case TerrainKind.HealingTile: return new LocalizedText("Healing Tile", "Terreno de Cura");
            case TerrainKind.Ballista: return new LocalizedText("Ballista", "Balista");
            case TerrainKind.BreakableWall: return new LocalizedText("Breakable Wall", "Parede Destrutível");
            case TerrainKind.Snag: return new LocalizedText("Snag", "Obstáculo Destrutível");
            default: return new LocalizedText("Terrain", "Terreno");
        }
    }

    /// <summary>A zone made before terrain kinds existed: its kind guessed from its English name
    /// ("Forest", "Dense Forest", "Grassland"...). Unknown when nothing fits.</summary>
    public static TerrainKind Guess(string englishName)
    {
        if (string.IsNullOrEmpty(englishName)) return TerrainKind.Unknown;
        string n = englishName.Replace(" ", "").Replace("-", "").Trim().ToLowerInvariant();
        foreach (TerrainKind k in System.Enum.GetValues(typeof(TerrainKind)))
            if (k != TerrainKind.Unknown && n == k.ToString().ToLowerInvariant()) return k;
        if (n.Contains("dense") || n.Contains("thicket")) return TerrainKind.DenseForest;
        if (n.Contains("forest") || n.Contains("forrest") || n.Contains("wood") || n.Contains("tree")) return TerrainKind.Forest;
        if (n.Contains("grass") || n.Contains("field") || n.Contains("meadow") || n.Contains("plain")) return TerrainKind.Plains;
        if (n.Contains("road") || n.Contains("path") || n.Contains("street") || n.Contains("cobble")) return TerrainKind.Road;
        if (n.Contains("mountain") || n.Contains("peak")) return TerrainKind.Mountain;
        if (n.Contains("hill") || n.Contains("slope")) return TerrainKind.Hill;
        if (n.Contains("rock") || n.Contains("boulder") || n.Contains("rubble")) return TerrainKind.Ruins;
        if (n.Contains("deep")) return TerrainKind.DeepWater;
        if (n.Contains("shallow") || n.Contains("water") || n.Contains("pond")) return TerrainKind.ShallowWater;
        if (n.Contains("river") || n.Contains("stream") || n.Contains("creek")) return TerrainKind.River;
        if (n.Contains("swamp") || n.Contains("marsh") || n.Contains("bog") || n.Contains("mud")) return TerrainKind.Swamp;
        if (n.Contains("bridge")) return TerrainKind.Bridge;
        if (n.Contains("village") || n.Contains("house") || n.Contains("hut")) return TerrainKind.Village;
        if (n.Contains("ruin")) return TerrainKind.Ruins;
        if (n.Contains("wall")) return TerrainKind.Wall;
        if (n.Contains("snow")) return TerrainKind.Snow;
        if (n.Contains("ice")) return TerrainKind.Ice;
        if (n.Contains("sand") || n.Contains("beach")) return TerrainKind.Sand;
        if (n.Contains("cliff") || n.Contains("ledge")) return TerrainKind.Cliff;
        if (n.Contains("fort")) return TerrainKind.Fort;
        if (n.Contains("stair") || n.Contains("step")) return TerrainKind.Stairs;
        if (n.Contains("crate") || n.Contains("barricade") || n.Contains("snag") || n.Contains("debris")) return TerrainKind.Snag;
        return TerrainKind.Unknown;
    }
}
