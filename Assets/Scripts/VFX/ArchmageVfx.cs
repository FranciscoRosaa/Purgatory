using System.Collections.Generic;
using UnityEngine;
using Spell = ArchmagePatterns.Spell;

internal sealed class ArchmageVfx
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color Red = new Color(0.92f, 0.025f, 0.055f);
    private static readonly Color White = new Color(2.4f, 2.5f, 3f);
    private static readonly Color Violet = new Color(0.4f, 0.31f, 1.65f);
    private static readonly Color Ember = new Color(2.4f, 0.31f, 0.055f);

    private sealed class TileView
    {
        internal MeshRenderer Edge, Fill, Stone;
        internal LineRenderer Bolt, Branch;
    }

    private sealed class OrbView
    {
        internal MeshRenderer Core, Halo;
        internal TrailRenderer Trail;
    }

    private readonly Transform root;
    private readonly Material glow, rock;
    private readonly Mesh floorMesh, frameMesh, boxMesh, sphereMesh;
    private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
    private readonly List<TileView> tileViews = new List<TileView>(32);
    private readonly List<OrbView> fireViews = new List<OrbView>(20);
    private readonly OrbView[] chasing = new OrbView[Archmage.OrbCount];
    private readonly LineRenderer[] entranceRays = new LineRenderer[7];
    private readonly LineRenderer entranceRing, travel, travelCore, arrival;
    private readonly MeshRenderer entranceFlash, travelHead, flash;

    internal ArchmageVfx(Transform parent, Material material)
    {
        root = new GameObject("Archmage spell effects").transform;
        root.SetParent(parent, false);
        glow = new Material(material) { mainTexture = Texture2D.whiteTexture };
        glow.SetColor(BaseColor, Color.white);
        rock = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        rock.SetColor(BaseColor, new Color(0.28f, 0.24f, 0.36f));
        rock.SetFloat("_Smoothness", 0.13f);
        floorMesh = new Mesh { name = "Archmage warning plane" };
        floorMesh.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f)
        };
        floorMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        floorMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        floorMesh.RecalculateNormals();
        floorMesh.RecalculateBounds();
        frameMesh = new Mesh { name = "Archmage warning frame" };
        var frameVertices = new Vector3[8];
        var frameUV = new Vector2[8];
        var frameTriangles = new int[24];
        var corners = floorMesh.vertices;
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            frameVertices[i] = corners[i];
            frameVertices[i + 4] = corners[i] * 0.965f;
            frameUV[i] = new Vector2(corners[i].x + 0.5f, corners[i].z + 0.5f);
            frameUV[i + 4] = new Vector2(frameVertices[i + 4].x + 0.5f, frameVertices[i + 4].z + 0.5f);
            int index = i * 6;
            frameTriangles[index] = i;
            frameTriangles[index + 1] = next;
            frameTriangles[index + 2] = next + 4;
            frameTriangles[index + 3] = i;
            frameTriangles[index + 4] = next + 4;
            frameTriangles[index + 5] = i + 4;
        }
        frameMesh.vertices = frameVertices;
        frameMesh.uv = frameUV;
        frameMesh.triangles = frameTriangles;
        frameMesh.RecalculateNormals();
        frameMesh.RecalculateBounds();
        boxMesh = PrimitiveMesh(PrimitiveType.Cube);
        sphereMesh = PrimitiveMesh(PrimitiveType.Sphere);
        entranceFlash = MakeMesh("Archmage entrance flash", sphereMesh, glow);
        entranceRing = MakeLine("Archmage entrance ring", 48);
        entranceRing.loop = true;
        for (int i = 0; i < entranceRays.Length; i++)
            entranceRays[i] = MakeLine("Archmage entrance lightning", 7);
        travel = MakeLine("Teleport wake", 14);
        travelCore = MakeLine("Teleport wake core", 14);
        arrival = MakeLine("Teleport arrival pulse", 48);
        arrival.loop = true;
        travelHead = MakeMesh("Teleport flash", sphereMesh, glow);
        flash = MakeMesh("Arena explosion", boxMesh, glow);
    }

    private static Mesh PrimitiveMesh(PrimitiveType type)
    {
        var primitive = GameObject.CreatePrimitive(type);
        primitive.SetActive(false);
        var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(primitive);
        return mesh;
    }

    private MeshRenderer MakeMesh(string name, Mesh mesh, Material material)
    {
        var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        obj.transform.SetParent(root, false);
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        if (material == glow)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        renderer.enabled = false;
        return renderer;
    }

    private LineRenderer MakeLine(string name, int count)
    {
        var line = new GameObject(name, typeof(LineRenderer)).GetComponent<LineRenderer>();
        line.transform.SetParent(root, false);
        line.sharedMaterial = glow;
        line.positionCount = count;
        line.useWorldSpace = true;
        line.numCapVertices = 4;
        line.enabled = false;
        return line;
    }

    private TileView MakeTile() => new TileView
    {
        Edge = MakeMesh("Warning edge", frameMesh, glow),
        Fill = MakeMesh("Warning fill", floorMesh, glow)
    };

    private OrbView MakeOrb(string name)
    {
        var core = MakeMesh(name, sphereMesh, glow);
        var halo = MakeMesh(name + " glow", sphereMesh, glow);
        var trail = core.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = glow;
        trail.time = 0.32f;
        trail.minVertexDistance = 0.085f;
        trail.numCapVertices = 3;
        trail.emitting = false;
        trail.enabled = false;
        return new OrbView { Core = core, Halo = halo, Trail = trail };
    }

    private void Paint(MeshRenderer mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
    {
        mesh.transform.SetPositionAndRotation(position, rotation);
        mesh.transform.localScale = scale;
        mesh.enabled = true;
        tint.SetColor(BaseColor, color);
        mesh.SetPropertyBlock(tint);
    }

    private static Color Alpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static void Stroke(LineRenderer line, float width, Color color)
    {
        line.widthMultiplier = width;
        line.startColor = color;
        line.endColor = color;
        line.enabled = true;
    }

    internal void ShowEntrance(bool visible, Vector3 center, float progress)
    {
        entranceFlash.enabled = entranceRing.enabled = false;
        if (!visible)
        {
            foreach (var ray in entranceRays) ray.enabled = false;
            return;
        }

        progress = Mathf.Clamp01(progress);
        float spread = 1f - (1f - progress) * (1f - progress);
        float fade = 1f - progress;
        float flashSize = Mathf.Lerp(0.55f, 1.9f, Mathf.Clamp01(progress * 3f));
        Paint(entranceFlash, center + Vector3.up * 0.72f, Quaternion.identity,
            new Vector3(flashSize, flashSize * 0.72f, flashSize), Alpha(White, fade * fade * 0.82f));
        DrawFloorRing(entranceRing, center + Vector3.up * 0.16f, Mathf.Lerp(0.35f, 2.45f, spread));
        Stroke(entranceRing, 0.14f * fade, Alpha(Color.white, fade * 0.8f));

        for (int i = 0; i < entranceRays.Length; i++)
        {
            var ray = entranceRays[i];
            float angle = 2f * Mathf.PI * i / entranceRays.Length;
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 tangent = Vector3.Cross(direction, Vector3.up);
            float reach = Mathf.Lerp(0.55f, 2.65f + 0.32f * Mathf.Sin(i * 5f), spread);
            for (int j = 0; j < ray.positionCount; j++)
            {
                float t = j / (ray.positionCount - 1f);
                float fork = Mathf.Sin(t * Mathf.PI);
                float kink = Mathf.Sin(j * 7.3f + i * 2.1f) * 0.27f * fork;
                float lift = Mathf.Lerp(0.48f, 0.30f + 1.25f * (i % 3) / 2f, t) + 0.38f * fork;
                ray.SetPosition(j, center + direction * (reach * t) + tangent * kink + Vector3.up * lift);
            }
            Stroke(ray, Mathf.Lerp(0.105f, 0.02f, progress), Alpha(Color.white, fade));
            ray.endColor = Alpha(Color.white, fade * 0.25f);
        }
    }

    private static void DrawFloorRing(LineRenderer ring, Vector3 center, float radius)
    {
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = 2f * Mathf.PI * i / ring.positionCount;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
        }
    }

    internal void ShowTravel(bool visible, Vector3 from, Vector3 to, float progress)
    {
        travel.enabled = travelCore.enabled = travelHead.enabled = arrival.enabled = false;
        if (!visible) return;
        progress = Mathf.Clamp01(progress);
        Vector3 launch = from + Vector3.up * 1.4f;
        Vector3 end = to + Vector3.up * 1.4f;
        Vector3 across = Vector3.Cross((to - from).normalized, Vector3.up);
        float flight = Mathf.InverseLerp(0.1f, 0.78f, progress);
        float fade = 1f - Mathf.InverseLerp(0.75f, 1f, progress);
        Vector3 head = launch;
        for (int i = 0; i < travel.positionCount; i++)
        {
            float t = Mathf.Lerp(Mathf.Max(0f, flight - 0.36f), flight, i / (travel.positionCount - 1f));
            head = Vector3.Lerp(launch, end, t) + Vector3.up * (1.1f * Mathf.Sin(Mathf.PI * t));
            Vector3 wiggle = across * (0.25f * Mathf.Sin(t * 34f) * Mathf.Sin(Mathf.PI * t));
            travel.SetPosition(i, head + wiggle);
            travelCore.SetPosition(i, head);
        }
        Stroke(travel, 0.65f, Alpha(new Color(0.45f, 0.7f, 1.8f), 0.6f * fade));
        Stroke(travelCore, 0.2f, Alpha(Color.white, fade));
        Paint(travelHead, head, Quaternion.identity, Vector3.one * (0.75f + fade * 0.5f), Alpha(White, fade));
        if (progress < 0.65f) return;
        float burst = Mathf.InverseLerp(0.65f, 1f, progress);
        DrawFloorRing(arrival, to + Vector3.up * 0.085f, 0.4f + 2.3f * burst);
        Stroke(arrival, 0.12f, Alpha(Color.white, 1f - burst));
    }

    internal void ShowCast(bool visible, Spell spell, ArchmagePatterns.Arena arena,
        IReadOnlyList<ArchmagePatterns.Tile> tiles, IReadOnlyList<ArchmagePatterns.FireLane> fire,
        float age, int seed, bool second)
    {
        int count = visible ? tiles.Count : 0;
        int fireCount = visible ? fire.Count : 0;
        while (tileViews.Count < count) tileViews.Add(MakeTile());
        while (fireViews.Count < fireCount) fireViews.Add(MakeOrb("Fireshower projectile"));
        float sinceImpact = age - ArchmagePatterns.Warning(spell);
        flash.enabled = false;
        for (int i = 0; i < tileViews.Count; i++)
        {
            var view = tileViews[i];
            view.Edge.enabled = view.Fill.enabled = false;
            if (view.Stone != null) view.Stone.enabled = false;
            if (view.Bolt != null) view.Bolt.enabled = view.Branch.enabled = false;
            if (i >= count) continue;
            var tile = tiles[i];
            if (sinceImpact < 0f)
                Warning(view, tile, arena.Rotation, age / ArchmagePatterns.Warning(spell));
            else if (spell == Spell.Viribus)
                Stone(view, tile, arena.Rotation, sinceImpact, second);
            else if (spell == Spell.Lightning)
                Lightning(view, tile, arena.Rotation, sinceImpact, seed ^ (i * 9619), second);
            else if (spell == Spell.FullMap)
                Explosion(view, arena, sinceImpact);
        }

        for (int i = 0; i < fireViews.Count; i++)
        {
            var view = fireViews[i];
            if (i >= fireCount)
            {
                HideOrb(view);
                continue;
            }
            var lane = fire[i];
            float flightTime = sinceImpact - lane.Delay;
            if (flightTime < -0.25f || flightTime > ArchmagePatterns.FireTravel)
            {
                HideOrb(view);
                continue;
            }
            float size = second ? 0.99f : 0.87f;
            float ramp = Mathf.InverseLerp(-0.25f, 0f, flightTime);
            DrawOrb(view, ArchmagePatterns.FirePosition(lane, age), size * Mathf.Lerp(0.25f, 1f, ramp),
                new Color(3f, 1.28f, 0.32f), Ember);
        }
    }

    private void Warning(TileView view, ArchmagePatterns.Tile tile, Quaternion rotation, float progress)
    {
        float charge = Mathf.SmoothStep(0f, 1f, progress);
        float pulse = 0.5f + 0.5f * Mathf.Sin(progress * 25f);
        var full = new Vector3(tile.Size.x, 1f, tile.Size.y);
        Paint(view.Edge, tile.Position + Vector3.up * 0.050f, rotation, full,
            Alpha(Red, 0.76f + 0.21f * pulse));
        var inset = new Vector3(tile.Size.x * 0.965f, 1f, tile.Size.y * 0.965f);
        // Keep the outside red and fill it from the center with the approaching strike.
        Paint(view.Fill, tile.Position + Vector3.up * 0.042f, rotation, inset,
            Alpha(Color.Lerp(Red, Color.white, charge), 0.34f + 0.34f * charge + 0.08f * pulse));
    }

    private void Stone(TileView view, ArchmagePatterns.Tile tile, Quaternion rotation, float age, bool second)
    {
        if (age >= 0.88f) return;
        view.Stone ??= MakeMesh("Rising rectangular stone", boxMesh, rock);
        float peak = second ? 3f : 2.15f;
        float rise = Mathf.SmoothStep(0.07f, peak, Mathf.Clamp01(age / 0.16f));
        float height = Mathf.Lerp(rise, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.88f, age)));
        Paint(view.Stone, tile.Position + Vector3.up * (height * 0.5f - 0.04f), rotation,
            new Vector3(tile.Size.x * 0.89f, Mathf.Max(height, 0.01f), tile.Size.y * 0.89f),
            new Color(0.34f, 0.3f, 0.42f));
        Paint(view.Fill, tile.Position + Vector3.up * 0.06f, rotation, new Vector3(tile.Size.x, 1f, tile.Size.y),
            Alpha(Violet, 0.62f * (1f - age / 0.88f)));
    }

    private void Lightning(TileView view, ArchmagePatterns.Tile tile, Quaternion rotation, float age, int seed, bool second)
    {
        float fade = 1f - Mathf.Clamp01(age / 0.31f);
        if (fade <= 0f) return;
        view.Bolt ??= MakeLine("Lightning strike", 10);
        view.Branch ??= MakeLine("Lightning fork", 6);
        float height = second ? 9f : 7f;
        Vector3 middle = tile.Position;
        for (int i = 0; i < view.Bolt.positionCount; i++)
        {
            float t = i / (view.Bolt.positionCount - 1f);
            float amp = Mathf.Sin(t * Mathf.PI) * 0.82f;
            var point = tile.Position + new Vector3(Mathf.Sin(i * 5.3f + seed % 173) * amp, height * t,
                Mathf.Cos(i * 4.7f + seed % 237) * amp);
            view.Bolt.SetPosition(i, point);
            if (i == 4) middle = point;
        }
        for (int i = 0; i < view.Branch.positionCount; i++)
        {
            float t = i / (view.Branch.positionCount - 1f);
            view.Branch.SetPosition(i, middle + new Vector3(t * 1.12f, height * 0.43f * t,
                Mathf.Sin(i * 5.8f) * t * 0.6f));
        }
        Stroke(view.Bolt, (second ? 0.30f : 0.24f) * fade, Alpha(Color.white, fade));
        Stroke(view.Branch, 0.10f * fade, Alpha(new Color(0.63f, 0.72f, 1.7f), fade));
        Paint(view.Fill, tile.Position + Vector3.up * 0.045f, rotation,
            new Vector3(tile.Size.x, 1f, tile.Size.y), Alpha(White, fade * 0.73f));
    }

    private void Explosion(TileView view, ArchmagePatterns.Arena arena, float age)
    {
        float fade = 1f - Mathf.Clamp01(age / 0.74f);
        if (fade <= 0f) return;
        float height = Mathf.SmoothStep(0.10f, 2.8f, Mathf.Clamp01(age / 0.33f));
        Paint(view.Fill, arena.Center + Vector3.up * 0.07f, arena.Rotation,
            new Vector3(arena.Size.x, 1f, arena.Size.y), Alpha(White, fade * 0.86f));
        Paint(flash, arena.Center + Vector3.up * (height * 0.5f), arena.Rotation,
            new Vector3(arena.Size.x, height, arena.Size.y), Alpha(White, fade * fade * 0.55f));
    }

    internal void ShowOrb(int index, bool visible, Vector3 position, bool second)
    {
        var view = chasing[index];
        if (!visible)
        {
            if (view != null) HideOrb(view);
            return;
        }
        view ??= chasing[index] = MakeOrb("Corruption homing orb");
        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 11f + index * 2.4f);
        DrawOrb(view, position, (second ? 0.75f : 0.64f) * pulse, White, new Color(0.66f, 0.78f, 1.8f));
    }

    private void DrawOrb(OrbView view, Vector3 pos, float size, Color core, Color aura)
    {
        bool newTrail = !view.Core.enabled;
        Paint(view.Core, pos, Quaternion.identity, Vector3.one * size, Alpha(core, 0.97f));
        Paint(view.Halo, pos, Quaternion.identity, Vector3.one * (size * 1.73f), Alpha(aura, 0.31f));
        if (newTrail) view.Trail.Clear();
        view.Trail.enabled = view.Trail.emitting = true;
        view.Trail.startWidth = size;
        view.Trail.endWidth = 0.02f;
        view.Trail.startColor = Alpha(aura, 0.79f);
        view.Trail.endColor = Alpha(aura, 0f);
    }

    private static void HideOrb(OrbView view)
    {
        view.Core.enabled = view.Halo.enabled = view.Trail.emitting = view.Trail.enabled = false;
    }

    internal void Hide() => root.gameObject.SetActive(false);

    internal void Dispose()
    {
        Object.Destroy(root.gameObject);
        Object.Destroy(glow);
        Object.Destroy(rock);
        Object.Destroy(floorMesh);
        Object.Destroy(frameMesh);
    }
}
