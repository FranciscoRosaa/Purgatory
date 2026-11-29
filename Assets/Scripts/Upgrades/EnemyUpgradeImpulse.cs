using UnityEngine;

[DefaultExecutionOrder(750)]
public sealed class EnemyUpgradeImpulse : MonoBehaviour
{
    private Vector3 direction;
    private float remaining, speed,dazedUntil;
    private Vector3 previousPosition;
    private RunPerkState owner;
    private readonly System.Collections.Generic.HashSet<CombatEnemy> dominoHits=new System.Collections.Generic.HashSet<CombatEnemy>();
    internal static void Daze(CombatEnemy enemy)
    {
        var impulse=enemy.GetComponent<EnemyUpgradeImpulse>();if(impulse==null)impulse=enemy.gameObject.AddComponent<EnemyUpgradeImpulse>();
        impulse.previousPosition=enemy.transform.position;impulse.dazedUntil=Time.time+RunUpgradeController.Buffs.dominoDazeDuration;
    }
    internal static void Apply(CombatEnemy enemy, Vector3 origin, float distance,RunPerkState owner=null)
    {
        if(enemy == null || enemy.Health <= 0 || distance <= 0f) return;
        var impulse=enemy.GetComponent<EnemyUpgradeImpulse>();
        if(impulse == null) impulse=enemy.gameObject.AddComponent<EnemyUpgradeImpulse>();
        impulse.owner=owner;impulse.dominoHits.Clear();impulse.previousPosition=enemy.transform.position;
        impulse.direction=Vector3.ProjectOnPlane(enemy.transform.position-origin,Vector3.up).normalized;
        if(impulse.direction.sqrMagnitude<.01f) impulse.direction=Vector3.forward;
        impulse.remaining=.18f;impulse.speed=distance/.18f;
    }
    private void LateUpdate()
    {
        if(Time.time<dazedUntil && (transform.position-previousPosition).sqrMagnitude<100f)
            transform.position=Vector3.Lerp(previousPosition,transform.position,RunUpgradeController.Buffs.dominoDazeSpeed);
        previousPosition=transform.position;
        if(remaining<=0f) return;
        float dt=Mathf.Min(Time.deltaTime,remaining);remaining-=dt;
        var position=transform.position+direction*(speed*dt);
        var player=UnityEngine.Object.FindAnyObjectByType<WasdBlockMovement>();
        if(player!=null)
        {
            position=player.ClampToMovementBoundary(position);
            if(!player.TryGetGroundHeight(position,out float height)) return;
            position.y=height;
        }
        if(LibraryWorld.Active!=null && LibraryWorld.Active.BlocksMovement(position))return;
        transform.position=position;previousPosition=position;
        if(owner!=null && owner.Has("domino"))
            foreach(var enemy in Object.FindObjectsByType<CombatEnemy>())
                if(enemy.gameObject!=gameObject && !dominoHits.Contains(enemy) && PlayerMeleeCombo.IsInAttackArea(enemy,position,RunUpgradeController.Buffs.dominoContactRadius,4f))
                {dominoHits.Add(enemy);UpgradeCombat.RawHit(enemy,RunUpgradeController.Buffs.dominoDamage);Daze(enemy);}

    }
}
