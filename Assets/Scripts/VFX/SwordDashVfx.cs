using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(580)]
[DisallowMultipleComponent]
internal sealed class SwordDashVfx : MonoBehaviour
{
    private Material trailMaterial;
    private ParticleSystem wind;
    private TrailRenderer center, left, right, bladeTrail;
    private Transform blade;
    private Vector3 bladeTip, direction, side, lastBurst;
    private float finishAt, cutAt;
    private bool dashing;

    internal static void Play(Transform runner, Transform visual, Material template, Vector3 movementDirection, float remaining)
    {
        if (!runner.TryGetComponent<SwordDashVfx>(out var effect))
        {
            effect = runner.gameObject.AddComponent<SwordDashVfx>();
            effect.Build(visual, template);
        }
        effect.Begin(movementDirection, remaining);
    }

    private void Build(Transform visual, Material template)
    {
        trailMaterial = new Material(template) { name = "Sword dash trails", mainTexture = Texture2D.whiteTexture };
        trailMaterial.SetColor("_BaseColor", Color.white);
        wind = DashPresentation.CreateWind(transform, trailMaterial, "Sword dash speed lines");
        wind.GetComponent<ParticleSystemRenderer>().lengthScale = 4.7f;

        var ice = new Color(0.44f, 0.83f, 1f);
        center = Trail("Sword dash wake", 0.22f, 0.65f, ice, 0.26f);
        left = Trail("Left speed ribbon", 0.20f, 0.14f, ice, 0.79f);
        right = Trail("Right speed ribbon", 0.18f, 0.11f, ice, 0.70f);

        blade = visual.GetComponentInChildren<KatanaHandGrip>(true)?.BladeModel;
        var mesh = blade != null ? blade.GetComponent<MeshFilter>()?.sharedMesh : null;
        if (mesh == null) return;
        var bounds = mesh.bounds;
        bladeTip = new Vector3(bounds.center.x, Mathf.Lerp(bounds.center.y, bounds.max.y, 0.9f), bounds.center.z);
        bladeTrail = Trail("Sword dash cutting edge", 0.16f, 0.26f, new Color(0.90f, 0.94f, 1f), 1f);
    }

    private TrailRenderer Trail(string label, float time, float width, Color tint, float opacity)
    {
        var trail = new GameObject(label).AddComponent<TrailRenderer>();
        trail.transform.SetParent(transform, false);
        trail.sharedMaterial = trailMaterial;
        trail.time = time;
        trail.widthMultiplier = width;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.14f, 1f), new Keyframe(1f, 0f));
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, 0.36f) },
            alphaKeys = new[] { new GradientAlphaKey(opacity, 0f), new GradientAlphaKey(opacity * 0.58f, 0.45f),
                new GradientAlphaKey(0f, 1f) }
        };
        trail.minVertexDistance = 0.045f;
        trail.numCornerVertices = 2;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
        return trail;
    }

    private void Begin(Vector3 movementDirection, float duration)
    {
        Clear();
        direction = Vector3.ProjectOnPlane(movementDirection, Vector3.up).normalized;
        side = Vector3.Cross(Vector3.up, direction);
        float now = Time.time;
        finishAt = now + duration;
        cutAt = now + duration * 0.14f;
        dashing = true;
        lastBurst = transform.position;
        PositionTrails(lastBurst);
        center.emitting = left.emitting = right.emitting = true;
        wind.Play();
        EmitWind(lastBurst, 10);
    }

    private void LateUpdate()
    {
        if (!dashing) return;
        if (Time.time >= finishAt)
        {
            End();
            return;
        }

        Vector3 position = transform.position;
        PositionTrails(position);
        if (bladeTrail != null && Time.time >= cutAt) bladeTrail.emitting = true;
        if ((position - lastBurst).sqrMagnitude >= 0.24f)
        {
            EmitWind(position, 5);
            lastBurst = position;
        }
    }

    private void PositionTrails(Vector3 at)
    {
        Vector3 body = at + Vector3.up * 0.92f - direction * 0.16f;
        center.transform.position = body;
        left.transform.position = body - side * 0.39f + Vector3.up * 0.18f;
        right.transform.position = body + side * 0.39f - Vector3.up * 0.20f;
        if (bladeTrail != null && blade != null) bladeTrail.transform.position = blade.TransformPoint(bladeTip);
    }

    private void EmitWind(Vector3 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float variation = Mathf.Repeat(i * 0.618f + Time.time * 2.8f, 1f);
            float across = Mathf.Lerp(0.24f, 0.9f, variation) * (i % 2 == 0 ? 1f : -1f);
            wind.Emit(new ParticleSystem.EmitParams
            {
                position = at + side * across + Vector3.up * Mathf.Lerp(0.28f, 1.52f, variation),
                velocity = -direction * Mathf.Lerp(5f, 9.2f, variation) + side * across * 0.72f,
                startSize = Mathf.Lerp(0.065f, 0.12f, variation),
                startLifetime = Mathf.Lerp(0.13f, 0.24f, variation),
                startColor = new Color32(194, 235, 255, 224)
            }, 1);
        }
    }

    internal void End()
    {
        dashing = false;
        if (center != null) center.emitting = left.emitting = right.emitting = false;
        if (bladeTrail != null) bladeTrail.emitting = false;
    }

    internal void Clear()
    {
        End();
        if (center == null) return;
        center.Clear();
        left.Clear();
        right.Clear();
        if (bladeTrail != null) bladeTrail.Clear();
        wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDisable() => Clear();

    private void OnDestroy()
    {
        if (trailMaterial != null) Destroy(trailMaterial);
    }
}
