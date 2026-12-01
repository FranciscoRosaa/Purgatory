using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class GiantJumpVfx
{
    private const float Lifetime = 2f;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private readonly GameObject root, warning;
    private readonly MeshRenderer fill, outline, crater;
    private readonly Material surface, dustMaterial;
    private readonly Mesh square, border, craterMesh;
    private readonly Texture2D dustTexture;
    private readonly ParticleSystem dust;
    private readonly ParticleSystem debris;
    private readonly Mesh rock;
    private readonly Material stone;
    private readonly Transform impactPlane;
    private readonly GiantGroundRing shockwave;
    private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
    private readonly bool boss;
    private float impactTime = float.NegativeInfinity;
    private Vector3 impactPosition;

    internal GiantJumpVfx(Transform owner, Material template, bool boss = false)
    {
        this.boss = boss;
        root = new GameObject("Gigante jump effects");
        root.transform.SetParent(owner, false);
        surface = new Material(template) { mainTexture = Texture2D.whiteTexture };
        surface.SetFloat("_Cull", (float)CullMode.Off);
        surface.SetColor(BaseColor, Color.white);
        dustTexture = GiantChargeVfx.SmokeTexture();
        dustMaterial = new Material(surface) { mainTexture = dustTexture };

        warning = new GameObject("Jump landing square");
        warning.transform.SetParent(root.transform, false);
        square = CreateSquare(0.5f, 0f);
        border = CreateSquare(0.5f, 0.475f);
        fill = CreateSurface("Warning fill", warning.transform, square);
        outline = CreateSurface("Warning outline", warning.transform, border);
        outline.transform.localPosition = Vector3.up * 0.006f;
        craterMesh = CreateCrater();
        crater = CreateSurface("Impact crater", root.transform, craterMesh);
        shockwave = new GiantGroundRing(root.transform, surface, "Landing shockwave");

        dust = DashPresentation.CreateWind(root.transform, dustMaterial, "Jump landing dust");
        var dustMain = dust.main;
        if (boss) dustMain.maxParticles = 128;
        dust.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        var fade = dust.colorOverLifetime;
        fade.color = new Gradient
        {
            alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f),
                new GradientAlphaKey(0.6f, 0.50f), new GradientAlphaKey(0f, 1f) }
        };

        rock = CreateRock();
        stone = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        stone.SetColor(BaseColor, new Color(0.34f, 0.27f, 0.20f));
        debris = DashPresentation.CreateWind(root.transform, stone, "Airborne rock fragments");
        var debrisRenderer = debris.GetComponent<ParticleSystemRenderer>();
        debrisRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        debrisRenderer.mesh = rock;
        var main = debris.main;
        main.maxParticles = boss ? 300 : 128;
        main.gravityModifier = 1.65f;
        var spin = debris.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
        spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
        spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
        var shrink = debris.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.72f, 1f), new Keyframe(1f, 0f)));
        var color = debris.colorOverLifetime;
        color.enabled = false;
        impactPlane = new GameObject("Rock bounce plane").transform;
        impactPlane.SetParent(root.transform, false);
        var collision = debris.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.SetPlane(0, impactPlane);
        collision.bounce = 0.38f;
        collision.dampen = 0.42f;
        collision.radiusScale = 0.35f;
        Reset();
    }

    internal void ShowWarning(bool visible, Vector3 position, Quaternion rotation, float size, float progress)
    {
        warning.SetActive(visible);
        if (!visible)
            return;

        warning.transform.SetPositionAndRotation(position + Vector3.up * 0.048f, rotation);
        warning.transform.localScale = new Vector3(size, 1f, size);
        Tint(fill, Color.Lerp(new Color(0.72f, 0.07f, 0.095f, 0.18f),
            new Color(1f, 0.025f, 0.045f, 0.69f), progress));
        Tint(outline, new Color(1f, 0.12f, 0.15f, Mathf.Lerp(0.62f, 0.96f, progress)));
    }

    internal void Impact(Vector3 position)
    {
        impactPosition = position;
        crater.transform.position = position + Vector3.up * 0.025f;
        crater.transform.localScale = boss ? new Vector3(2.4f, 1.8f, 2.4f) : Vector3.one;
        crater.enabled = true;
        impactTime = Time.time;
        impactPlane.position = position;
        if (!debris.isPlaying) debris.Play();
        for (int i = 0; i < (boss ? 156 : 72); i++)
        {
            float angle = i * 2.399963f + Random.Range(-0.18f, 0.18f);
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            bool chunk = i < (boss ? 54 : 20);
            float energy = boss ? 1.50f : 1f;
            float size = chunk ? Random.Range(0.24f, 0.54f) : Random.Range(0.06f, 0.22f);
            debris.Emit(new ParticleSystem.EmitParams
            {
                position = position + Vector3.up * 0.14f + direction * Random.Range(0.18f, boss ? 3f : 1.45f),
                velocity = (direction * Random.Range(chunk ? 2f : 4f, chunk ? 5f : 9f) +
                    Vector3.up * Random.Range(chunk ? 4f : 2f, chunk ? 7.5f : 6.5f)) * energy,
                startSize = size * (boss ? 2.35f : 1f),
                startLifetime = Random.Range(0.8f, boss ? 2.45f : 1.85f),
                rotation3D = Random.insideUnitSphere * 180f
            }, 1);
        }
        dust.transform.position = position;
        if (!dust.isPlaying) dust.Play();
        int dustCount = boss ? 78 : 40;
        for (int i = 0; i < dustCount; i++)
        {
            float angle = i * Mathf.PI * 2f / dustCount + Random.Range(-0.09f, 0.09f);
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            dust.Emit(new ParticleSystem.EmitParams
            {
                position = position + Vector3.up * 0.15f + direction * Random.Range(0.28f, 0.9f),
                velocity = direction * Random.Range(1.3f, boss ? 6.8f : 2.9f) + Vector3.up * Random.Range(0.24f, 0.76f),
                startSize = Random.Range(0.55f, boss ? 2.6f : 1.14f),
                startLifetime = Random.Range(0.85f, Lifetime),
                startColor = new Color(0.60f, 0.48f, 0.34f, Random.Range(0.35f, 0.60f)),
                rotation = Random.Range(0f, 360f)
            }, 1);
        }
    }

    internal void Update()
    {
        float age = Time.time - impactTime;
        crater.enabled = age < Lifetime;
        if (crater.enabled)
        {
            if (boss)
                crater.transform.SetPositionAndRotation(impactPosition + Vector3.up * 0.025f, Quaternion.identity);
            Tint(crater, new Color(1f, 1f, 1f, 1f - Mathf.InverseLerp(0.95f, Lifetime, age)));
        }
        if (boss && age < 2.5f)
            impactPlane.position = impactPosition;
        float waveDuration = boss ? 0.65f : 0.43f;
        float spread = Mathf.Clamp01(age / waveDuration);
        shockwave.Show(age < waveDuration, boss ? impactPosition : impactPlane.position, Mathf.Lerp(0.65f, boss ? 9f : 4.3f, spread),
            new Color(0.91f, 0.66f, 0.36f, 0.64f * (1f - spread)));
    }

    private static Mesh CreateRock()
    {
        var points = new[]
        {
            new Vector3(0.12f, 0.47f, -0.11f), new Vector3(-0.13f, -0.36f, 0.08f),
            new Vector3(0.46f, -0.09f, 0.02f), new Vector3(0.09f, 0.11f, 0.36f),
            new Vector3(-0.43f, 0.07f, 0.11f), new Vector3(-0.12f, -0.01f, -0.40f)
        };
        int[] faces = { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 };
        var vertices = new Vector3[faces.Length];
        for (int i = 0; i < faces.Length; i++)
        {
            vertices[i] = points[faces[i]];
            faces[i] = i;
        }
        var mesh = new Mesh { name = "Angular impact stone", vertices = vertices, triangles = faces };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private MeshRenderer CreateSurface(string name, Transform parent, Mesh mesh)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = surface;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private void Tint(MeshRenderer renderer, Color color)
    {
        tint.SetColor(BaseColor, color);
        renderer.SetPropertyBlock(tint);
    }

    private static Mesh CreateSquare(float outer, float inner)
    {
        var mesh = new Mesh { name = inner == 0f ? "Landing square" : "Landing square outline" };
        Vector3[] Corners(float size) => new[]
        {
            new Vector3(-size, 0f, -size), new Vector3(-size, 0f, size),
            new Vector3(size, 0f, size), new Vector3(size, 0f, -size)
        };
        var vertices = new List<Vector3>(Corners(outer));
        var triangles = new List<int>();
        if (inner == 0f)
            triangles.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
        else
        {
            vertices.AddRange(Corners(inner));
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                triangles.AddRange(new[] { i, next, next + 4, i, next + 4, i + 4 });
            }
        }
        FillMesh(mesh, vertices, triangles, null);
        return mesh;
    }

    private static Mesh CreateCrater()
    {
        const int sides = 24;
        var vertices = new List<Vector3> { Vector3.zero };
        var colors = new List<Color> { new Color(0.13f, 0.09f, 0.06f, 0.78f) };
        var triangles = new List<int>();
        for (int ring = 0; ring < 3; ring++)
        {
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                float variation = Mathf.Sin(i * 2.3f) * 0.13f;
                float radius = 0.67f + 0.35f * ring + variation;
                float height = ring == 1 ? 0.12f + 0.10f * Mathf.Abs(Mathf.Sin(i * 1.6f)) : 0.008f;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius));
                colors.Add(ring == 0 ? new Color(0.21f, 0.15f, 0.10f, 0.9f) :
                    ring == 1 ? new Color(0.39f + variation, 0.28f, 0.18f, 0.94f) :
                    new Color(0.34f, 0.26f, 0.18f, 0.08f));
            }
        }
        for (int i = 0; i < sides; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % sides;
            triangles.AddRange(new[] { 0, b, a });
            for (int ring = 0; ring < 2; ring++)
            {
                triangles.AddRange(new[] { a, b, b + sides, a, b + sides, a + sides });
                a += sides;
                b += sides;
            }
        }
        var mesh = new Mesh { name = "Crater dirt and broken rim" };
        FillMesh(mesh, vertices, triangles, colors);
        return mesh;
    }

    private static void FillMesh(Mesh mesh, List<Vector3> vertices, List<int> triangles, List<Color> colors)
    {
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.uv = new Vector2[vertices.Count];
        if (colors == null)
        {
            colors = new List<Color>(vertices.Count);
            foreach (var _ in vertices) colors.Add(Color.white);
        }
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
    }

    internal void Reset()
    {
        warning.SetActive(false);
        crater.enabled = false;
        impactTime = float.NegativeInfinity;
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        shockwave.Hide();
    }

    internal void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(surface);
        Object.Destroy(dustMaterial);
        Object.Destroy(square);
        Object.Destroy(border);
        Object.Destroy(craterMesh);
        Object.Destroy(dustTexture);
        Object.Destroy(rock);
        Object.Destroy(stone);
        shockwave.Dispose();
    }
}

internal sealed class GiantGroundRing
{
    private readonly MeshRenderer renderer;
    private readonly Mesh mesh;
    private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    internal GiantGroundRing(Transform parent, Material material, string name)
    {
        var ring = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        ring.transform.SetParent(parent, false);
        const int segments = 48;
        var vertices = new Vector3[(segments + 1) * 3];
        var colors = new Color[vertices.Length];
        var triangles = new int[segments * 12];
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * 2f * Mathf.PI / segments;
            var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            int row = i * 3;
            vertices[row] = radial * 0.81f;
            vertices[row + 1] = radial * 0.94f;
            vertices[row + 2] = radial;
            colors[row] = colors[row + 2] = new Color(1f, 1f, 1f, 0f);
            colors[row + 1] = Color.white;
            if (i == segments) continue;
            for (int j = 0; j < 2; j++)
            {
                int at = i * 12 + j * 6, v = row + j;
                triangles[at] = v; triangles[at + 1] = v + 1; triangles[at + 2] = v + 4;
                triangles[at + 3] = v; triangles[at + 4] = v + 4; triangles[at + 5] = v + 3;
            }
        }
        mesh = new Mesh { name = name, vertices = vertices, colors = colors, triangles = triangles, uv = new Vector2[vertices.Length] };
        ring.GetComponent<MeshFilter>().sharedMesh = mesh;
        renderer = ring.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        Hide();
    }

    internal void Show(bool visible, Vector3 center, float radius, Color color)
    {
        renderer.enabled = visible;
        if (!visible) return;
        renderer.transform.SetPositionAndRotation(center + Vector3.up * 0.075f, Quaternion.identity);
        renderer.transform.localScale = new Vector3(radius, 1f, radius);
        tint.SetColor(BaseColor, color);
        renderer.SetPropertyBlock(tint);
    }

    internal void Hide() => renderer.enabled = false;
    internal void Dispose() => Object.Destroy(mesh);
}
