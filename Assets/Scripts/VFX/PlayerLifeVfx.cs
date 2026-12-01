using UnityEngine;
using UnityEngine.Rendering;

internal sealed class PlayerLifeVfx
{
    internal const float ReformDuration = 0.62f;
    private const float BurstDuration = 0.70f;
    private const int Count = 48;
    private static readonly Color32 Silver = new Color32(167, 193, 224, 255);
    private enum Phase { Idle, Shatter, Gather, Flash }

    private readonly Renderer[] body;
    private readonly Transform origin;
    private readonly ParticleSystem particles;
    private readonly Material material;
    private readonly ParticleSystem.Particle[] points = new ParticleSystem.Particle[Count];
    private readonly Vector3[] directions = new Vector3[Count];
    private readonly float[] scatter = new float[Count];
    private Phase phase;
    private Vector3 center;
    private float started;
    internal bool Alive { get; private set; } = true;
    internal bool Reforming => phase == Phase.Gather;

    internal PlayerLifeVfx(Transform player, Transform visual, Material template)
    {
        origin = player;
        body = visual.GetComponentsInChildren<Renderer>(true);
        ShowBody(true);
        var obj = new GameObject("Player life particles");
        obj.transform.SetParent(player, false);
        particles = obj.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.useUnscaledTime = true;
        main.maxParticles = Count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = obj.GetComponent<ParticleSystemRenderer>();
        material = new Material(template) { mainTexture = Texture2D.whiteTexture };
        material.SetColor("_BaseColor", Color.white);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var random = new System.Random(3481);
        for (int i = 0; i < Count; i++)
        {
            float y = (float)random.NextDouble() * 2f - 1f;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float xz = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            directions[i] = new Vector3(Mathf.Cos(angle) * xz, y, Mathf.Sin(angle) * xz);
            scatter[i] = Mathf.Lerp(0.35f, 2.45f, (float)random.NextDouble());
        }
    }

    internal void SetAlive(bool alive, bool play = true)
    {
        if (Alive == alive) return;
        Alive = alive;
        ShowBody(false);
        if (!play)
        {
            phase = Phase.Idle;
            particles.Clear();
            return;
        }
        center = origin.position + Vector3.up * 1.05f;
        started = Time.unscaledTime;
        phase = alive ? Phase.Gather : Phase.Shatter;
        if (alive) CombatAudio.PlayerReform(center);
        else CombatAudio.PlayerShatter(center);
        particles.Play();
        Advance();
    }

    internal void Advance()
    {
        if (phase == Phase.Idle) return;
        float age = Time.unscaledTime - started;
        float duration = phase == Phase.Gather ? ReformDuration : phase == Phase.Shatter ? BurstDuration : 0.34f;
        if (age >= duration)
        {
            if (phase != Phase.Gather)
            {
                phase = Phase.Idle;
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            phase = Phase.Flash;
            started = Time.unscaledTime;
            age = 0f;
            duration = 0.34f;
            ShowBody(true);
            CombatAudio.PlayerRevive(center);
            UpgradeFx.Ring(center - Vector3.up, 2f, Color.white);
        }

        float t = Mathf.Clamp01(age / duration);
        float eased = 1f - (1f - t) * (1f - t);
        for (int i = 0; i < Count; i++)
        {
            bool gather = phase == Phase.Gather;
            bool flash = phase == Phase.Flash;
            float radius = gather ? 1f - t * t : eased;
            Vector3 position = center + directions[i] * (scatter[i] * (flash ? 0.48f : 1f) * radius);
            if (gather) position += Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.45f);
            if (!gather && !flash) position -= Vector3.up * (age * age * 1.2f);
            position.y = Mathf.Max(center.y - 0.99f, position.y);
            var color = Color32.Lerp(Silver, (Color32)Color.white, flash ? 1f : (i % 5) * 0.2f);
            color.a = (byte)Mathf.RoundToInt(255f * (gather ? Mathf.Lerp(0.4f, 1f, t) : (1f - t) * (1f - t)));
            float size = (0.045f + (i % 8) * 0.017f) * (gather ? 1f : 1.2f - 0.6f * t);
            points[i] = new ParticleSystem.Particle
            {
                position = position, startSize = size, startColor = color, rotation = i * 31f + t * 80f,
                startLifetime = 1f, remainingLifetime = 1f, randomSeed = (uint)(i + 1)
            };
        }
        particles.SetParticles(points, Count);
    }

    private void ShowBody(bool visible)
    {
        foreach (var renderer in body)
            if (renderer != null) renderer.forceRenderingOff = !visible;
    }

    internal void Dispose()
    {
        if (particles != null) Object.Destroy(particles.gameObject);
        Object.Destroy(material);
    }
}
