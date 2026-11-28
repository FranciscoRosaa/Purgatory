using UnityEngine;

[DefaultExecutionOrder(750)]
public sealed class EnemyUpgradeImpulse : MonoBehaviour
{
    private Vector3 direction;
    private float remaining, speed;
    internal static void Apply(CombatEnemy enemy, Vector3 origin, float distance)
    {
        if(enemy == null || enemy.Health <= 0 || distance <= 0f) return;
        var impulse=enemy.GetComponent<EnemyUpgradeImpulse>();
        if(impulse == null) impulse=enemy.gameObject.AddComponent<EnemyUpgradeImpulse>();
        impulse.direction=Vector3.ProjectOnPlane(enemy.transform.position-origin,Vector3.up).normalized;
        if(impulse.direction.sqrMagnitude<.01f) impulse.direction=Vector3.forward;
        impulse.remaining=.18f;impulse.speed=distance/.18f;
    }
    private void LateUpdate()
    {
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
        transform.position=position;
    }
}
