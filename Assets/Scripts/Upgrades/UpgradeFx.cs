using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class UpgradeFx:MonoBehaviour
{
    private LineRenderer line;
    private Material material;
    private float started,duration=.4f,radius;
    private Color color;
    private bool ring,vortex;
    private RunPerkState owner;
    private readonly Vector3[] points=new Vector3[65];
    private static UpgradeFx Create(Vector3 position,Color color)
    {
        var fx=new GameObject("Upgrade effect").AddComponent<UpgradeFx>();fx.transform.position=position+Vector3.up*.12f;
        fx.color=color;fx.started=Time.time;
        fx.material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        fx.material.SetFloat("_Surface",1f);fx.material.SetFloat("_ZWrite",0f);
        fx.material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);fx.material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        fx.material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");fx.material.renderQueue=3000;
        fx.line=fx.gameObject.AddComponent<LineRenderer>();fx.line.sharedMaterial=fx.material;
        fx.line.useWorldSpace=false;fx.line.widthMultiplier=.07f;fx.line.shadowCastingMode=ShadowCastingMode.Off;fx.line.receiveShadows=false;
        fx.line.startColor=fx.line.endColor=color;return fx;
    }
    internal static void Ring(Vector3 position,float radius,Color color)
    {var fx=Create(position,color);fx.ring=true;fx.radius=radius;fx.line.positionCount=65;}
    internal static void Burst(Vector3 position,Color color)
    {
        for(int i=0;i<5;i++){Vector3 d=Quaternion.Euler(0f,i*72f,0f)*Vector3.forward;Link(position+Vector3.up*.7f,position+Vector3.up*.7f+d*.9f,color);}
    }
    internal static void Link(Vector3 from,Vector3 to,Color color)
    {var fx=Create(from,color);fx.line.positionCount=2;fx.line.SetPosition(0,Vector3.up*.7f);fx.line.SetPosition(1,to-from+Vector3.up*.7f);}
    internal static void Slash(Vector3 origin,Vector3 forward,float distance,float width,Color color)
    {
        var fx=Create(origin,color);fx.duration=.3f;fx.line.positionCount=3;fx.line.widthMultiplier=Mathf.Min(.4f,width*.15f);
        var right=Vector3.Cross(Vector3.up,forward);fx.line.SetPosition(0,right*-width*.5f);
        fx.line.SetPosition(1,forward*distance+Vector3.up*.3f);fx.line.SetPosition(2,right*width*.5f);
    }
    internal static void Vortex(Vector3 position,float radius,RunPerkState owner)
    {
        var fx=Create(position,new Color(.6f,.3f,1f));fx.ring=true;fx.vortex=true;fx.owner=owner;
        fx.duration=RunUpgradeController.Buffs.blackholeDuration;fx.radius=radius;fx.line.positionCount=65;
    }
    private void Update()
    {
        float t=(Time.time-started)/Mathf.Max(.05f,duration);if(t>=1f){Destroy(gameObject);return;}
        if(ring)
        {
            float r=vortex?radius*(.7f+.2f*Mathf.Sin(t*20f)):radius*Mathf.Lerp(.25f,1f,t);
            for(int i=0;i<points.Length;i++){float a=i*Mathf.PI*2f/64f;points[i]=new Vector3(Mathf.Sin(a)*r,0f,Mathf.Cos(a)*r);}
            line.SetPositions(points);
        }
        var c=color;c.a=1f-t;line.startColor=line.endColor=c;
        if(!vortex)return;
        foreach(var enemy in Object.FindObjectsByType<CombatEnemy>())
        {
            if(!PlayerMeleeCombo.IsInAttackArea(enemy,transform.position,radius,4f))continue;
            Vector3 toward=Vector3.ProjectOnPlane(transform.position-enemy.transform.position,Vector3.up);
            var movement=Object.FindAnyObjectByType<WasdBlockMovement>();
            Vector3 next=enemy.transform.position+toward.normalized*Mathf.Min(toward.magnitude,RunUpgradeController.Buffs.blackholePullSpeed*Time.deltaTime);
            if(movement!=null){next=movement.ClampToMovementBoundary(next);if(!movement.TryGetGroundHeight(next,out float y))continue;next.y=y;}
            if(LibraryWorld.Active==null || !LibraryWorld.Active.BlocksMovement(next))enemy.transform.position=next;
        }
    }
    private void OnDestroy(){if(material!=null)Destroy(material);}
}

internal sealed class UpgradePlayerVfx
{
    private readonly Transform player;
    private readonly List<TrailRenderer> eyes=new List<TrailRenderer>();
    private readonly List<Material> materials=new List<Material>();
    private readonly List<Renderer> renderers=new List<Renderer>();
    private readonly List<Material[]> originals=new List<Material[]>();
    private Material trailMaterial;
    private bool fading;
    private float nextShieldRing;
    internal UpgradePlayerVfx(Transform player){this.player=player;}
    internal void Update(RunPerkState state)
    {
        if(state.Has("reaper") && eyes.Count==0)
        {
            var animator=player.GetComponentInChildren<Animator>();
            var head=animator!=null && animator.isHuman?animator.GetBoneTransform(HumanBodyBones.Head):null;
            trailMaterial=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            for(int i=0;i<2;i++)
            {
                var t=new GameObject("Reaper eye trail").AddComponent<TrailRenderer>();t.transform.SetParent(head!=null?head:player,false);
                t.transform.localPosition=new Vector3(i==0?-.07f:.07f,head!=null?.05f:1.65f,.12f);
                t.sharedMaterial=trailMaterial;t.time=.25f;t.startWidth=.045f;t.endWidth=0f;t.startColor=Color.red;t.endColor=new Color(1f,0f,0f,0f);
                t.shadowCastingMode=ShadowCastingMode.Off;t.receiveShadows=false;eyes.Add(t);
            }
        }
        foreach(var t in eyes)if(t!=null)t.emitting=state.Runtime.Health>0;
        bool fade=state.Has("shadowstep") && player.GetComponent<WasdBlockMovement>().IsDodging;
        if(fade && !fading)
        {
            foreach(var r in player.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderers.Add(r);originals.Add(r.sharedMaterials);var copies=new Material[r.sharedMaterials.Length];
                for(int i=0;i<copies.Length;i++)
                {
                    var old=r.sharedMaterials[i];var m=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                    m.mainTexture=old.mainTexture;m.SetColor("_BaseColor",new Color(1f,1f,1f,.25f));
                    m.SetFloat("_Surface",1f);m.SetFloat("_Blend",0f);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite",0f);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;materials.Add(m);copies[i]=m;
                }
                r.sharedMaterials=copies;
            }
            fading=true;
        }
        else if(!fade && fading)Restore();
        if(fading)
        {
            var movement=player.GetComponent<WasdBlockMovement>();movement.TryGetDash(out _,out float age);
            float t=Mathf.Clamp01(age/Mathf.Max(.02f,movement.DashDuration));float alpha=1f-.85f*Mathf.Sin(t*Mathf.PI);
            foreach(var m in materials)m.SetColor("_BaseColor",new Color(1f,1f,1f,alpha));
        }
        if(Time.time<state.Runtime.ShieldUntil && Time.time>=nextShieldRing)
        {nextShieldRing=Time.time+.25f;UpgradeFx.Ring(player.position,1.4f,Color.cyan);}
    }
    private void Restore()
    {
        for(int i=0;i<renderers.Count;i++)if(renderers[i]!=null)renderers[i].sharedMaterials=originals[i];
        foreach(var m in materials)Object.Destroy(m);renderers.Clear();originals.Clear();materials.Clear();fading=false;
    }
    internal void Dispose(){Restore();foreach(var t in eyes)if(t!=null)Object.Destroy(t.gameObject);if(trailMaterial!=null)Object.Destroy(trailMaterial);}
}
