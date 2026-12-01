using System.Collections.Generic;
using UnityEngine;

internal static class ArchmagePatterns
{
    internal enum Spell : byte { Viribus, Lightning, Fire, Corruption, FullMap }

    internal readonly struct Arena
    {
        internal readonly Vector3 Center;
        internal readonly Quaternion Rotation;
        internal readonly Vector2 Size;

        internal Arena(Vector3 center, Quaternion rotation, Vector2 size)
        {
            Center = center;
            Rotation = rotation;
            Size = size;
        }

        internal Vector3 World(float x, float z) => Center + Rotation * new Vector3(x, 0f, z);
        internal Vector3 Local(Vector3 world) => Quaternion.Inverse(Rotation) * (world - Center);
    }

    internal readonly struct Tile
    {
        internal readonly Vector3 Position;
        internal readonly Vector2 Size;
        internal Tile(Vector3 position, Vector2 size) { Position = position; Size = size; }
    }

    internal readonly struct FireLane
    {
        internal readonly Vector3 From, To;
        internal readonly float Delay;
        internal FireLane(Vector3 from, Vector3 to, float delay) { From = from; To = to; Delay = delay; }
    }

    internal const float FireWarning = 0.67f;
    internal const float FireTravel = 3.1f;
    internal static int Rounds(Spell spell, bool second) => spell switch
    {
        Spell.Viribus => second ? 4 : 2,
        Spell.Lightning => second ? 6 : 3,
        Spell.Fire => second ? 2 : 1,
        _ => 1
    };

    internal static float Warning(Spell spell) => spell switch
    {
        Spell.Viribus => 1.05f,
        Spell.Lightning => 1f,
        Spell.Fire => FireWarning,
        Spell.Corruption => 0.9f,
        _ => 5f
    };

    internal static float Duration(Spell spell) => spell switch
    {
        Spell.Viribus => 1.95f,
        Spell.Lightning => 1.32f,
        Spell.Fire => FireWarning + FireTravel + 0.42f,
        Spell.Corruption => 1.33f,
        _ => 5.85f
    };

    internal static string Name(Spell spell) => spell switch
    {
        Spell.Viribus => "VIRIBUS DEALS",
        Spell.Lightning => "LIGHTNINGSTORM DEALS",
        Spell.Fire => "FIRESHOWER DEALS",
        Spell.Corruption => "CORRUPTION SPECIAL: BALLS DEALS",
        _ => "FULL-MAP DEALS"
    };

    internal static int Damage(Spell spell, bool second) => spell switch
    {
        Spell.Viribus => second ? 20 : 13,
        Spell.Lightning => second ? 15 : 10,
        Spell.Fire => second ? 20 : 13,
        Spell.Corruption => second ? 13 : 8,
        _ => 35
    };

    internal static void Build(Spell spell, Arena arena, Vector3 focus, int seed, int round, bool second,
        List<Tile> tiles, List<FireLane> fire)
    {
        tiles.Clear();
        fire.Clear();
        var random = new System.Random(seed);
        if (spell == Spell.Viribus)
        {
            const int columns = 8;
            Vector2 size = arena.Size / columns;
            for (int z = 0; z < columns; z++)
                for (int x = 0; x < columns; x++)
                    if ((x + z + round) % 2 == 0)
                        tiles.Add(new Tile(arena.World((x + 0.5f) * size.x - arena.Size.x * 0.5f,
                            (z + 0.5f) * size.y - arena.Size.y * 0.5f), size));
        }
        else if (spell == Spell.Lightning)
        {
            Vector3 local = arena.Local(focus);
            float size = second ? 2.45f : 2.1f;
            Vector2 limit = (arena.Size - Vector2.one * size) * 0.5f;
            for (int i = 0; i < (second ? 12 : 8); i++)
            {
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                    float radius = i == 0 ? 0f : Mathf.Sqrt((float)random.NextDouble()) * (second ? 8f : 7f);
                    Vector3 position = arena.World(Mathf.Clamp(local.x + Mathf.Cos(angle) * radius, -limit.x, limit.x),
                        Mathf.Clamp(local.z + Mathf.Sin(angle) * radius, -limit.y, limit.y));
                    if (tiles.Exists(tile => (tile.Position - position).sqrMagnitude < size * size)) continue;
                    tiles.Add(new Tile(position, Vector2.one * size));
                    break;
                }
            }
        }
        else if (spell == Spell.Fire)
        {
            int direction = (random.Next(4) + round) % 4;
            bool alongX = (direction & 1) == 0;
            float sign = direction < 2 ? 1f : -1f;
            float length = (alongX ? arena.Size.x : arena.Size.y) * 0.5f + 2.8f;
            float width = alongX ? arena.Size.y : arena.Size.x;
            int lanes = Mathf.CeilToInt(width / (second ? 2.15f : 2.55f));
            for (int i = 0; i < lanes; i++)
            {
                float across = -width * 0.5f + (i + 0.5f) * width / lanes;
                Vector3 from = alongX ? arena.World(-length * sign, across) : arena.World(across, -length * sign);
                Vector3 to = alongX ? arena.World(length * sign, across) : arena.World(across, length * sign);
                fire.Add(new FireLane(from + Vector3.up * 0.85f, to + Vector3.up * 0.85f, (i & 1) * 0.27f));
            }
        }
        else if (spell == Spell.FullMap)
            tiles.Add(new Tile(arena.Center, arena.Size));
    }

    internal static Vector3 FirePosition(FireLane lane, float age) =>
        Vector3.Lerp(lane.From, lane.To, Mathf.Clamp01((age - FireWarning - lane.Delay) / FireTravel));

    internal static bool Contains(Arena arena, Tile tile, Vector3 point)
    {
        var offset = Quaternion.Inverse(arena.Rotation) * (point - tile.Position);
        return Mathf.Abs(offset.y) <= 3f && Mathf.Abs(offset.x) <= tile.Size.x * 0.5f &&
            Mathf.Abs(offset.z) <= tile.Size.y * 0.5f;
    }

    internal static bool NearSegment(Vector3 start, Vector3 end, Vector3 point, float radius)
    {
        Vector3 segment = end - start;
        float frac = segment.sqrMagnitude > 0.00001f ?
            Mathf.Clamp01(Vector3.Dot(point - start, segment) / segment.sqrMagnitude) : 0f;
        return (point - (start + segment * frac)).sqrMagnitude <= radius * radius;
    }
}
