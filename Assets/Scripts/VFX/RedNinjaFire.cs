using UnityEngine;

internal sealed class RedNinjaFire
{
    private readonly Material sparksMaterial, glowMaterial, coreMaterial;
    private readonly Texture2D glowTexture;
    private readonly ParticleSystem embers, flames, burst, corona;
    private readonly ParticleSystem heat;
    private readonly Transform core;
    private readonly Light light;
    private RedNinja.Phase previousPhase;
    private RedNinja.FireStatus previousFire;
    private uint displayedShot;
    private int lastStep = -1;
    private float nextEmber;
    private Vector3 lastFlamePosition;
    private readonly Transform root;

    internal RedNinjaFire(Transform owner, Material template, Shader fireballShader)
    {
        root = new GameObject("Red Ninja fire effects").transform;
        root.SetParent(owner, false);
        glowTexture = GiantChargeVfx.SmokeTexture();
        sparksMaterial = new Material(template) { mainTexture = Texture2D.whiteTexture };
        glowMaterial = new Material(template) { mainTexture = glowTexture };
        glowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        heat = CreateParticles("Heat gathering around the hand", glowMaterial);
        var heatSettings = heat.main;
        heatSettings.simulationSpace = ParticleSystemSimulationSpace.Local;
        var heatRenderer = heat.GetComponent<ParticleSystemRenderer>();
        heatRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        heatRenderer.lengthScale = 2.1f;
        heatRenderer.velocityScale = 0.18f;
        flames = CreateParticles("Fire wake", glowMaterial);
        var flameRenderer = flames.GetComponent<ParticleSystemRenderer>();
        flameRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        flameRenderer.lengthScale = 1.65f;
        flameRenderer.velocityScale = 0.11f;
        embers = CreateParticles("Embers", sparksMaterial);
        burst = CreateParticles("Fire impact", glowMaterial);
        corona = CreateParticles("Fireball flames", glowMaterial);
        var coronaRenderer = corona.GetComponent<ParticleSystemRenderer>();
        coronaRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        coronaRenderer.lengthScale = 1.2f;
        coronaRenderer.velocityScale = 0.2f;

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Fireball core";
        core = sphere.transform;
        core.SetParent(root, false);
        var collider = sphere.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        coreMaterial = new Material(fireballShader);
        var coreRenderer = sphere.GetComponent<MeshRenderer>();
        coreRenderer.sharedMaterial = coreMaterial;
        coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sphere.SetActive(false);

        light = new GameObject("Fire light").AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.24f, 0.035f);
        light.range = 4.5f;
        light.enabled = false;
    }

    internal void Update(RedNinja.Phase phase, Vector3 hand, float age, float chargeLeft, uint shot,
        RedNinja.FireStatus fire, Vector3 position, Vector3 direction)
    {
        if (phase != previousPhase)
        {
            if (phase == RedNinja.Phase.Enter)
                CombatAudio.NinjaCharge(hand);
            else if (phase == RedNinja.Phase.Cancel)
            {
                heat.Clear();
                CombatAudio.NinjaFizzle(hand);
                EmitBurst(hand, 9, 1.2f);
            }
            else if (phase == RedNinja.Phase.Dead)
                heat.Clear();
            lastStep = -1;
            previousPhase = phase;
        }
        if (phase == RedNinja.Phase.Flee)
        {
            int step = Mathf.FloorToInt(Mathf.Max(age, 0f) * 3f);
            if (step > lastStep)
            {
                CombatAudio.NinjaStep(root.position);
                lastStep = step;
            }
        }
        if (shot != displayedShot)
        {
            lastFlamePosition = position;
            heat.Clear();
            CombatAudio.NinjaFire(fire == RedNinja.FireStatus.Flying ? position : hand);
        }
        if (fire == RedNinja.FireStatus.Impact && (previousFire != fire || shot != displayedShot))
        {
            EmitBurst(position, 38, 6f);
            CombatAudio.NinjaImpact(position);
        }
        displayedShot = shot;
        previousFire = fire;

        bool flying = fire == RedNinja.FireStatus.Flying;
        bool charging = chargeLeft > 0f;
        float charge = 1f - Mathf.Clamp01(chargeLeft / 1.55f);
        heat.transform.SetPositionAndRotation(hand, Quaternion.identity);
        core.gameObject.SetActive(charging || flying);
        light.enabled = charging || flying;
        if (!light.enabled)
            return;

        Vector3 center = flying ? position : hand;
        float scale = flying ? RedNinja.FireDiameter
            : Mathf.Lerp(0.12f, 0.63f, charge) * RedNinja.FireVisualScale;
        core.position = center;
        core.localScale = Vector3.one * scale;
        if (flying)
            core.rotation = Quaternion.LookRotation(direction);
        light.transform.position = center;
        light.intensity = flying ? (1.65f + Mathf.Sin(Time.time * 35f) * 0.25f) * scale
            : Mathf.Lerp(0.15f, 3.1f, charge) * (1f + Mathf.Sin(Time.time * 39f) * 0.12f);
        if (Time.time < nextEmber)
            return;
        nextEmber = Time.time + 0.018f;
        if (charging && !flying)
        {
            EmitHeat(charge);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 radial = Random.onUnitSphere;
            Vector3 drift = radial * (scale * 0.55f) + Vector3.up * (scale * 1.6f);
            if (flying)
                drift -= direction * 1.3f;
            Emit(corona, center + radial * (scale * 0.42f), drift,
                scale * Random.Range(0.38f, 0.72f), Random.Range(0.12f, 0.24f),
                Color.Lerp(new Color(1f, 0.16f, 0.012f, 0.68f), new Color(1f, 0.64f, 0.055f, 0.84f), Random.value));
        }
        if (flying)
        {
            int samples = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(lastFlamePosition, center) / 0.24f), 1, 8);
            for (int i = 1; i <= samples; i++)
            {
                var origin = Vector3.Lerp(lastFlamePosition, center, (float)i / samples);
                EmitWake(origin, direction);
            }
            lastFlamePosition = center;
        }
        Vector3 scatter = Random.insideUnitSphere * (flying ? 0.88f : 0.18f) * RedNinja.FireVisualScale;
        Emit(embers, center + scatter, scatter * 3.8f + Vector3.up * 0.5f - (flying ? direction * 0.8f : Vector3.zero),
            Random.Range(0.035f, 0.09f), Random.Range(0.15f, 0.32f), new Color(1f, 0.42f, 0.045f, 0.9f));
    }

    private void EmitHeat(float charge)
    {
        int strands = Mathf.RoundToInt(Mathf.Lerp(2f, 6f, charge));
        for (int i = 0; i < strands; i++)
        {
            float angle = Time.time * Mathf.Lerp(10f, 19f, charge) + i * 2.399963f;
            var radial = new Vector3(Mathf.Cos(angle), Random.Range(-0.5f, 0.5f), Mathf.Sin(angle));
            var tangent = Vector3.Cross(Vector3.up, radial);
            Vector3 start = radial * Mathf.Lerp(0.44f, 0.25f, charge) * Random.Range(0.75f, 1.3f);
            Vector3 velocity = tangent * Mathf.Lerp(0.8f, 1.8f, charge) - radial * 1.3f + Vector3.up * 0.35f;
            Color color = Color.Lerp(new Color(1f, 0.22f, 0.025f, 0.78f), new Color(1f, 0.82f, 0.28f, 0.96f), Random.value);
            Emit(heat, start, velocity, Random.Range(0.12f, 0.25f), Random.Range(0.12f, 0.24f), color);
        }
    }

    private void EmitWake(Vector3 center, Vector3 direction)
    {
        const float scale = RedNinja.FireVisualScale;
        Vector3 spread = Vector3.ProjectOnPlane(Random.insideUnitSphere, direction) * (0.82f * scale);
        var tail = center - direction * (Random.Range(0.48f, 0.9f) * scale) + spread;
        Emit(flames, tail, -direction * Random.Range(1.8f, 3.9f) + spread * 1.8f,
            Random.Range(0.7f, 1.25f) * scale, Random.Range(0.17f, 0.32f), new Color(1f, 0.17f, 0.012f, 0.74f));
        Emit(flames, Vector3.Lerp(tail, center, 0.32f), -direction * 1.7f + spread,
            Random.Range(0.48f, 0.92f) * scale, Random.Range(0.12f, 0.24f), new Color(1f, 0.63f, 0.08f, 0.78f));
    }

    private ParticleSystem CreateParticles(string name, Material material)
    {
        var particles = new GameObject(name).AddComponent<ParticleSystem>();
        particles.transform.SetParent(root, false);
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var settings = particles.main;
        settings.playOnAwake = false;
        settings.simulationSpace = ParticleSystemSimulationSpace.World;
        settings.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        settings.maxParticles = 96;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.35f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        particles.Play();
        return particles;
    }

    private void EmitBurst(Vector3 center, int count, float speed)
    {
        for (int i = 0; i < count; i++)
            Emit(burst, center, Random.insideUnitSphere * speed + Vector3.up * 0.5f,
                Random.Range(0.15f, 0.45f), Random.Range(0.18f, 0.42f),
                Color.Lerp(new Color(1f, 0.09f, 0.02f, 0.7f), new Color(1f, 0.59f, 0.08f, 0.9f), Random.value));
    }

    private static void Emit(ParticleSystem particles, Vector3 position, Vector3 velocity,
        float size, float lifetime, Color color) => particles.Emit(new ParticleSystem.EmitParams
        {
            position = position, velocity = velocity, startSize = size, startLifetime = lifetime, startColor = color
        }, 1);

    internal void Dispose()
    {
        Object.Destroy(root.gameObject);
        Object.Destroy(glowTexture);
        Object.Destroy(glowMaterial);
        Object.Destroy(sparksMaterial);
        Object.Destroy(coreMaterial);
    }
}
