using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class GiantKingVfx
{
    private sealed class Warning
    {
        internal GameObject Root;
        internal MeshRenderer Fill,Border;
    }
    private sealed class Stone
    {
        internal Warning Warning;
        internal Transform Base, Rock;
        internal bool DustEmitted;
    }
    private sealed class RageSkin
    {
        internal Renderer Renderer;
        internal Material[] Original, Heated;
    }
    private sealed class SprintGhost
    {
        internal MeshRenderer Renderer;
        internal Mesh Mesh;
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal float Started = float.NegativeInfinity;
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private readonly Transform actor;
    private readonly GameObject root,rage;
    private readonly Material surface,rockMaterial,smokeMaterial;
    private readonly Mesh square,border,rockMesh,crackMesh;
    private readonly Warning entrance;
    private readonly List<Stone> stones=new List<Stone>();
    private readonly Renderer[] model;
    private readonly List<RageSkin> skins = new List<RageSkin>();
    private readonly Dictionary<Material, Material> heatedMaterials = new Dictionary<Material, Material>();
    private readonly Light rageLight;
    private readonly ParticleSystem dust, embers, aura, speedLines, blurredWake, chips;
    private readonly GiantGroundRing[] roarWaves;
    private readonly MeshRenderer slamCracks;
    private readonly Transform[] slamSlabs = new Transform[12];
    private readonly List<SprintGhost> sprintGhosts = new List<SprintGhost>(3);
    private readonly SkinnedMeshRenderer sprintBody;
    private readonly Texture2D smokeTexture;
    private readonly MaterialPropertyBlock tint=new MaterialPropertyBlock();
    private bool rageVisible;
    private float auraBudget, sprintBudget;
    private float slamTime = float.NegativeInfinity;
    private float nextGhostAt;
    private int nextGhost;
    private Vector3 slamCenter;

    internal GiantKingVfx(Transform actor,Material template,Renderer[] model)
    {
        this.actor=actor;
        this.model = model;
        root=new GameObject("Giant King effects");root.transform.SetParent(actor,false);
        surface=new Material(template){name="King warnings",mainTexture=Texture2D.whiteTexture};
        surface.SetColor("_BaseColor",Color.white);surface.SetFloat("_Cull",(float)CullMode.Off);
        rockMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="King stone"};
        rockMaterial.color=new Color(.32f,.29f,.27f);rockMaterial.SetFloat("_Smoothness",.08f);
        square=Square(false);border=Square(true);rockMesh=Rock();crackMesh=Cracks();
        entrance=MakeWarning("Arena entrance warning");
        smokeTexture=GiantChargeVfx.SmokeTexture();
        smokeMaterial=new Material(surface){name="King dust",mainTexture=smokeTexture};
        dust=GiantChargeVfx.CreateCloud(root.transform,smokeMaterial,"Pillar eruption dust",260);
        chips = DashPresentation.CreateWind(root.transform, rockMaterial, "Pillar flying shards");
        var chipMain = chips.main;
        chipMain.maxParticles = 210;
        chipMain.gravityModifier = 1.65f;
        var chipRenderer = chips.GetComponent<ParticleSystemRenderer>();
        chipRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        chipRenderer.mesh = rockMesh;
        chipRenderer.sharedMaterial = rockMaterial;
        var chipSize = chips.sizeOverLifetime;
        chipSize.enabled = true;
        chipSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        slamCracks = Surface("Landing fractures", root.transform, crackMesh, surface);
        for (int i = 0; i < slamSlabs.Length; i++)
            slamSlabs[i] = Surface("Broken ground slab", root.transform, rockMesh, rockMaterial).transform;
        speedLines = DashPresentation.CreateWind(root.transform, smokeMaterial, "Giant King speed streaks");
        var speedRenderer = speedLines.GetComponent<ParticleSystemRenderer>();
        speedRenderer.lengthScale = 4.8f;
        speedRenderer.velocityScale = 0.24f;
        blurredWake = GiantChargeVfx.CreateCloud(root.transform, smokeMaterial, "Soft sprint blur trail", 80);
        foreach (var renderer in model)
        {
            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null &&
                (sprintBody == null || skin.sharedMesh.vertexCount > sprintBody.sharedMesh.vertexCount))
                sprintBody = skin;
        }

        rage=new GameObject("Phase two rage");rage.transform.SetParent(root.transform,false);
        rageLight=new GameObject("Rage glow",typeof(Light)).GetComponent<Light>();rageLight.transform.SetParent(rage.transform,false);
        rageLight.type=LightType.Point;rageLight.color=new Color(1f,.035f,.020f);rageLight.range=9f;rageLight.intensity=5f;
        rageLight.shadows=LightShadows.None;
        embers=GiantChargeVfx.CreateCloud(rage.transform,smokeMaterial,"Red rage embers",100);
        aura = GiantChargeVfx.CreateCloud(rage.transform, smokeMaterial, "Crimson body aura", 85);
        roarWaves = new[]
        {
            new GiantGroundRing(root.transform, surface, "Roar shockwave front"),
            new GiantGroundRing(root.transform, surface, "Roar shockwave echo"),
            new GiantGroundRing(root.transform, surface, "Roar upper wave")
        };
        Reset();
    }
    private Warning MakeWarning(string name)
    {
        var w=new Warning{Root=new GameObject(name)};w.Root.transform.SetParent(root.transform,false);
        w.Fill=Surface("Red fill",w.Root.transform,square,surface);
        w.Border=Surface("Red border",w.Root.transform,border,surface);
        w.Border.transform.localPosition=Vector3.up*.008f;w.Root.SetActive(false);return w;
    }
    private MeshRenderer Surface(string name,Transform parent,Mesh mesh,Material material)
    {
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);
        go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=material==rockMaterial?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=material==rockMaterial;return r;
    }
    private void Show(Warning w,bool visible,Vector3 p,Quaternion r,Vector2 size,float progress)
    {
        w.Root.SetActive(visible);if(!visible)return;
        w.Root.transform.SetPositionAndRotation(p+Vector3.up*.055f,r);w.Root.transform.localScale=new Vector3(size.x,1f,size.y);
        float t=Mathf.Clamp01(progress);
        Tint(w.Fill,Color.Lerp(new Color(.9f,.008f,.08f,.48f),new Color(1f,.003f,.055f,.84f),t));
        Tint(w.Border,new Color(1f,.01f,.035f,.95f));
    }
    private void Tint(MeshRenderer r,Color color){tint.SetColor(BaseColor,color);r.SetPropertyBlock(tint);}
    internal void UpdateEntrance(bool active,Vector3 position,Quaternion rotation,Vector2 size,float progress,bool dodgeCue)
    {
        Show(entrance,active,position,rotation,size,progress);
        if(!active || !dodgeCue) return;
        Tint(entrance.Fill,new Color(1f,1f,1f,.78f));
        Tint(entrance.Border,Color.white);
    }
    internal void UpdatePillars(IReadOnlyList<GiantKing.Pillar> plans,float elapsed,float size,float height)
    {
        int count=plans?.Count??0;
        while(stones.Count<count)
        {
            var warning=MakeWarning("Pillar warning "+(stones.Count+1));
            var socket = new GameObject("Fractured pillar base").transform;
            socket.SetParent(root.transform, false);
            var cracks = Surface("Pillar ground cracks", socket, crackMesh, surface);
            Tint(cracks, new Color(0.13f, 0.064f, 0.035f, 0.91f));
            for (int i = 0; i < 5; i++)
            {
                var facet = Surface("Raised ground around pillar", socket, rockMesh, rockMaterial).transform;
                float angle = i * 72f;
                facet.localRotation = Quaternion.Euler(0f, angle, i % 2 == 0 ? 13f : -10f);
                facet.localPosition = facet.localRotation * Vector3.forward * 0.31f;
                facet.localScale = new Vector3(0.30f, 0.29f, 0.31f);
            }
            var rock=Surface("Rising stone pillar "+(stones.Count+1),root.transform,rockMesh,rockMaterial).transform;
            socket.gameObject.SetActive(false);
            rock.gameObject.SetActive(false);stones.Add(new Stone{Warning=warning,Base=socket,Rock=rock});
        }
        for(int i=0;i<stones.Count;i++)
        {
            var s=stones[i];
            if(i>=count){s.Warning.Root.SetActive(false);s.Base.gameObject.SetActive(false);s.Rock.gameObject.SetActive(false);s.DustEmitted=false;continue;}
            var p=plans[i];float age=elapsed-p.ImpactAt;
            bool warning=elapsed>=p.WarningAt && age<0f;
            Show(s.Warning,warning,p.Position,Quaternion.identity,Vector2.one*size,
                Mathf.InverseLerp(p.WarningAt,p.ImpactAt,elapsed));
            bool rock=age>=0f && age<1.35f;s.Rock.gameObject.SetActive(rock);
            s.Base.gameObject.SetActive(rock);
            if(age<0f)s.DustEmitted=false;
            if(!rock)continue;
            float rise=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/.16f));
            float retreat=Mathf.InverseLerp(.8f,1.35f,age);
            float exposed=rise*(1f-retreat);
            var rotation = Quaternion.Euler(0f,(i*137.5f)%360f,0f);
            s.Base.SetPositionAndRotation(p.Position + Vector3.up * 0.045f, rotation);
            s.Base.localScale = new Vector3(size, Mathf.Max(0.08f, exposed), size);
            s.Rock.SetPositionAndRotation(p.Position - Vector3.up * 0.24f, rotation);
            s.Rock.localScale=new Vector3(size*.82f,Mathf.Max(0.02f, height * exposed),size*.82f);
            if(!s.DustEmitted)
            {
                s.DustEmitted=true;
                if (age >= 0.20f) continue;
                CombatAudio.KingPillar(p.Position);
                if (!chips.isPlaying) chips.Play();
                for(int j=0;j<18;j++)
                {
                    float angle=j*Mathf.PI*2f/12f;var dir=new Vector3(Mathf.Sin(angle),0f,Mathf.Cos(angle));
                    GiantChargeVfx.Emit(dust,p.Position+Vector3.up*.08f+dir*size*.32f,dir*3.2f+Vector3.up*1.3f,
                        new Color(.61f,.48f,.34f,.65f),UnityEngine.Random.Range(.7f,1.35f),UnityEngine.Random.Range(.5f,.97f));
                    if ((j & 1) != 0) continue;
                    chips.Emit(new ParticleSystem.EmitParams
                    {
                        position = p.Position + dir * (size * 0.19f) + Vector3.up * 0.12f,
                        velocity = dir * UnityEngine.Random.Range(3f, 6f) + Vector3.up * UnityEngine.Random.Range(5f, 10f),
                        startSize = UnityEngine.Random.Range(0.23f, 0.57f),
                        startLifetime = UnityEngine.Random.Range(0.52f, 0.88f),
                        rotation3D = UnityEngine.Random.insideUnitSphere * 180f
                    }, 1);
                }
            }
        }
    }
    internal void BreakGround(Vector3 center)
    {
        slamCenter = center;
        slamTime = Time.time;
        slamCracks.transform.localScale = new Vector3(9f, 1f, 9f);
    }

    private void UpdateFracture()
    {
        float age = Time.time - slamTime;
        slamCracks.enabled = age < 3.2f;
        if (slamCracks.enabled)
        {
            slamCracks.transform.SetPositionAndRotation(slamCenter + Vector3.up * 0.049f, Quaternion.identity);
            Tint(slamCracks, new Color(0.14f, 0.073f, 0.04f, 0.92f * (1f - Mathf.InverseLerp(2.2f, 3.2f, age))));
        }
        for (int i = 0; i < slamSlabs.Length; i++)
        {
            var slab = slamSlabs[i];
            float riseAge = age - i % 3 * 0.045f;
            bool visible = riseAge >= 0f && age < 2.8f;
            slab.gameObject.SetActive(visible);
            if (!visible) continue;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(riseAge / 0.17f));
            float settle = Mathf.InverseLerp(1.6f, 2.8f, age);
            var yaw = Quaternion.Euler(0f, i * 30f, 0f);
            slab.SetPositionAndRotation(slamCenter + yaw * Vector3.forward * (2.1f + i % 4 * 0.53f)
                - Vector3.up * (0.25f + settle * 0.53f), yaw * Quaternion.Euler(-22f, 0f, 0f));
            slab.localScale = new Vector3(0.92f + i % 3 * 0.32f, 1.1f * rise, 1.44f);
        }
    }

    internal void UpdateSprint(bool sprinting, Vector3 direction, Vector3 chest, bool enraged)
    {
        UpdateFracture();
        UpdateSprintGhosts(sprinting, enraged);
        if (!sprinting)
        {
            sprintBudget = 0f;
            return;
        }

        sprintBudget += Time.deltaTime * (enraged ? 94f : 71f);
        int count = Mathf.Min(12, Mathf.FloorToInt(sprintBudget));
        sprintBudget -= Mathf.Floor(sprintBudget);
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        Color streak = enraged ? new Color(1f, 0.09f, 0.025f, 0.80f) : new Color(0.96f, 0.76f, 0.44f, 0.73f);
        for (int i = 0; i < count; i++)
        {
            var start = chest + side * UnityEngine.Random.Range(-2f, 2f)
                + Vector3.up * UnityEngine.Random.Range(-1.6f, 1.35f);
            GiantChargeVfx.Emit(speedLines, start, -direction * UnityEngine.Random.Range(11f, 18f), streak,
                UnityEngine.Random.Range(0.16f, 0.39f), UnityEngine.Random.Range(0.16f, 0.34f));
            if ((i & 1) == 0)
                GiantChargeVfx.Emit(blurredWake, start - direction * 0.65f, -direction * 4f,
                    new Color(streak.r, streak.g * 0.7f, streak.b * 0.5f, 0.26f),
                    UnityEngine.Random.Range(1.4f, 2.2f), 0.30f);
        }
    }

    private void UpdateSprintGhosts(bool sprinting, bool enraged)
    {
        const float lifetime = 0.18f;
        float now = Time.time;
        if (sprinting && sprintBody != null && now >= nextGhostAt)
        {
            if (sprintGhosts.Count == 0)
            {
                var ghostMaterials = new Material[sprintBody.sharedMesh.subMeshCount];
                for (int i = 0; i < ghostMaterials.Length; i++) ghostMaterials[i] = surface;
                for (int i = 0; i < 3; i++)
                {
                    var mesh = new Mesh { name = "Giant King sprint pose" };
                    mesh.MarkDynamic();
                    var renderer = Surface("Fading sprint silhouette", root.transform, mesh, surface);
                    renderer.sharedMaterials = ghostMaterials;
                    sprintGhosts.Add(new SprintGhost { Mesh = mesh, Renderer = renderer });
                }
            }
            var ghost = sprintGhosts[nextGhost];
            sprintBody.BakeMesh(ghost.Mesh);
            ghost.Position = sprintBody.transform.position;
            ghost.Rotation = sprintBody.transform.rotation;
            Vector3 scale = sprintBody.transform.lossyScale;
            Vector3 rootScale = root.transform.lossyScale;
            ghost.Renderer.transform.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
            ghost.Started = now;
            nextGhost = (nextGhost + 1) % sprintGhosts.Count;
            nextGhostAt = now + 0.067f;
        }

        foreach (var ghost in sprintGhosts)
        {
            float age = now - ghost.Started;
            ghost.Renderer.enabled = age < lifetime;
            if (!ghost.Renderer.enabled) continue;
            ghost.Renderer.transform.SetPositionAndRotation(ghost.Position, ghost.Rotation);
            float alpha = Mathf.Clamp01(1f - age / lifetime) * 0.21f;
            Tint(ghost.Renderer, enraged ? new Color(1f, 0.065f, 0.03f, alpha) : new Color(1f, 0.70f, 0.42f, alpha));
        }
    }

    internal void UpdateRage(bool active, Vector3 chest, float roarAge)
    {
        SetRageSkin(active);
        for (int i = 0; i < roarWaves.Length; i++)
        {
            float elapsed = roarAge - i * 0.105f;
            float progress = Mathf.Clamp01(elapsed / 0.60f);
            roarWaves[i].Show(active && elapsed >= 0f && elapsed < 0.60f,
                actor.position + Vector3.up * (i == 2 ? 1.1f : i * 0.16f),
                Mathf.Lerp(1.25f, GiantKing.RageWaveRadius, Mathf.Sqrt(progress)),
                new Color(1f, 0.025f, 0.07f, (1f - progress) * (i == 0 ? 0.9f : 0.55f)));
        }
        if (!active) return;

        rageLight.transform.position = chest + Vector3.up * 0.35f;
        rageLight.intensity = 5f + Mathf.Sin(Time.time * 7f) * 0.65f;
        auraBudget += Time.deltaTime * 52f;
        int count = Mathf.Min(9, Mathf.FloorToInt(auraBudget));
        auraBudget -= Mathf.Floor(auraBudget);
        for (int i = 0; i < count; i++)
        {
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 p = chest + outward * UnityEngine.Random.Range(0.65f, 1.3f) + Vector3.up * UnityEngine.Random.Range(-1.7f, 0.75f);
            GiantChargeVfx.Emit(aura, p, outward * 0.32f + Vector3.up * UnityEngine.Random.Range(0.95f, 2.7f),
                new Color(1f, 0.028f, 0.035f, 0.40f), UnityEngine.Random.Range(0.95f, 1.9f), 0.70f);
            GiantChargeVfx.Emit(embers, p, outward * 1.0f + Vector3.up * 3f,
                new Color(1f, 0.14f, 0.055f, 0.91f), UnityEngine.Random.Range(0.08f, 0.22f), 0.83f);
        }
    }

    private void SetRageSkin(bool active)
    {
        if (rageVisible == active) return;
        rageVisible = active;
        rage.SetActive(active);
        if (active && skins.Count == 0)
        {
            foreach (var renderer in model)
            {
                if (renderer == null) continue;
                var original = renderer.sharedMaterials;
                var heated = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    Material source = original[i];
                    if (source == null) continue;
                    if (!heatedMaterials.TryGetValue(source, out var material))
                    {
                        material = new Material(source) { name = source.name + " (Giant King rage)" };
                        if (material.HasProperty(BaseColor))
                        {
                            Color color = source.GetColor(BaseColor);
                            material.SetColor(BaseColor, color * new Color(1f, 0.47f, 0.43f, 1f));
                        }
                        if (material.HasProperty(EmissionColor))
                        {
                            material.EnableKeyword("_EMISSION");
                            material.SetColor(EmissionColor, new Color(0.52f, 0.008f, 0.018f));
                        }
                        heatedMaterials.Add(source, material);
                    }
                    heated[i] = material;
                }
                skins.Add(new RageSkin { Renderer = renderer, Original = original, Heated = heated });
            }
        }
        foreach (var skin in skins)
            if (skin.Renderer != null) skin.Renderer.sharedMaterials = active ? skin.Heated : skin.Original;
    }

    private static Mesh Cracks()
    {
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        var colors = new List<Color>();
        void Segment(Vector3 start, Vector3 end, float width, float opacity)
        {
            var side = Vector3.Cross(Vector3.up, end - start).normalized * width;
            int index = vertices.Count;
            vertices.Add(start - side); vertices.Add(start + side);
            vertices.Add(end - side * 0.55f); vertices.Add(end + side * 0.55f);
            for (int i = 0; i < 4; i++) colors.Add(new Color(1f, 1f, 1f, opacity));
            indices.Add(index); indices.Add(index + 1); indices.Add(index + 2);
            indices.Add(index + 2); indices.Add(index + 1); indices.Add(index + 3);
        }
        for (int i = 0; i < 9; i++)
        {
            var direction = Quaternion.Euler(0f, i * 40f + Mathf.Sin(i * 3f) * 8f, 0f) * Vector3.forward;
            var side = Vector3.Cross(Vector3.up, direction);
            Vector3 middle = direction * (0.19f + i % 3 * 0.055f) + side * Mathf.Sin(i * 7f) * 0.09f;
            Segment(direction * 0.045f, middle, 0.018f, 1f);
            Segment(middle, direction * (0.49f + i % 2 * 0.1f), 0.012f, 0.85f);
            Segment(middle, middle + direction * 0.15f + side * 0.14f, 0.008f, 0.75f);
        }
        var mesh = new Mesh { name = "Jagged ground fractures" };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.uv = new Vector2[vertices.Count];
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
    private static Mesh Square(bool outline)
    {
        var outer=new[]{new Vector3(-.5f,0f,-.5f),new Vector3(-.5f,0f,.5f),new Vector3(.5f,0f,.5f),new Vector3(.5f,0f,-.5f)};
        var v=new List<Vector3>(outer);var t=new List<int>();
        if(!outline)t.AddRange(new[]{0,1,2,0,2,3});
        else {foreach(var p in outer)v.Add(p*.975f);for(int i=0;i<4;i++){int j=(i+1)%4;t.AddRange(new[]{i,j,j+4,i,j+4,i+4});}}
        var m=new Mesh{name=outline?"King warning border":"King warning square"};m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();return m;
    }
    private static Mesh Rock()
    {
        const int sides=7;var v=new List<Vector3>();var t=new List<int>();
        for(int ring=0;ring<3;ring++)for(int i=0;i<sides;i++)
        {float a=i*Mathf.PI*2f/sides;float radius=ring==2?.32f:ring==1?.48f:.46f;
            v.Add(new Vector3(Mathf.Sin(a)*radius,ring==0?0f:ring==1?.7f:.94f+.06f*Mathf.Sin(i*2.3f),Mathf.Cos(a)*radius));}
        for(int r=0;r<2;r++)for(int i=0;i<sides;i++)
        {int a=r*sides+i,b=r*sides+(i+1)%sides;t.AddRange(new[]{a,b,b+sides,a,b+sides,a+sides});}
        for(int i=1;i<sides-1;i++)t.AddRange(new[]{2*sides,2*sides+i,2*sides+i+1});
        // Split vertices so each face receives a crisp low-poly normal.
        var flat=new Vector3[t.Count];var indices=new int[t.Count];for(int i=0;i<t.Count;i++){flat[i]=v[t[i]];indices[i]=i;}
        var mesh=new Mesh{name="Faceted rising stone"};mesh.vertices=flat;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    internal void Reset()
    {
        entrance.Root.SetActive(false);
        SetRageSkin(false);
        rage.SetActive(false);
        auraBudget = sprintBudget = 0f;
        nextGhostAt = 0f;
        foreach (var ghost in sprintGhosts)
        {
            ghost.Started = float.NegativeInfinity;
            ghost.Renderer.enabled = false;
        }
        slamTime = float.NegativeInfinity;
        UpdateFracture();
        foreach (var wave in roarWaves) wave.Hide();
        foreach(var s in stones){s.Warning.Root.SetActive(false);s.Base.gameObject.SetActive(false);s.Rock.gameObject.SetActive(false);s.DustEmitted=false;}
        dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        chips.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        embers.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        aura.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        speedLines.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        blurredWake.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    }
    internal void Dispose()
    {
        if(root!=null)Object.Destroy(root);
        foreach (var material in heatedMaterials.Values) Object.Destroy(material);
        foreach (var ghost in sprintGhosts) Object.Destroy(ghost.Mesh);
        foreach (var wave in roarWaves) wave.Dispose();
        Object.Destroy(surface);Object.Destroy(rockMaterial);Object.Destroy(smokeMaterial);
        Object.Destroy(square);Object.Destroy(border);Object.Destroy(rockMesh);Object.Destroy(crackMesh);Object.Destroy(smokeTexture);
    }
}
