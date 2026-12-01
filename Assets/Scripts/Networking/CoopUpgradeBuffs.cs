using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;

internal sealed partial class CoopSession
{
    internal void RequestSpecial()
    {
        if(!InMatch || IsHost || driver.BeginSend(server,out var writer,SpecialRequestBytes)!=0)return;
        WriteUpgradeHeader(ref writer,3);
        var forward=RunUpgradeController.LocalState.Runtime.Forward;
        writer.WriteFloat(Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg);driver.EndSend(writer);
    }
    private void SendUpgradeRuntime(NetworkConnection connection,RunPerkState s)
    {
        if(driver.BeginSend(connection,out var w,UpgradeRuntimeBytes)!=0)return;
        var r=s.Runtime;WriteUpgradeHeader(ref w,4);
        w.WriteInt(r.Hits);w.WriteInt(r.Momentum);w.WriteInt(r.WarCryBonus);
        w.WriteUInt(r.LungeResetVersion);w.WriteUInt(r.DashResetVersion);
        w.WriteFloat(Mathf.Max(0f,r.ShieldUntil-Time.time));w.WriteFloat(Mathf.Max(0f,r.ParryUntil-Time.time));
        w.WriteFloat(Mathf.Max(0f,r.SpecialReadyAt-Time.time));w.WriteFloat(Mathf.Max(0f,r.WarCryUntil-Time.time));
        w.WriteFloat(Mathf.Max(0f,r.ExhaustFrom-Time.time));w.WriteFloat(Mathf.Max(0f,r.ExhaustUntil-Time.time));
        w.WriteByte(r.EmpoweredLunge?(byte)1:(byte)0);driver.EndSend(w);
    }
    private void ReceiveUpgradeRuntime(NetworkConnection connection,DataStreamReader reader)
    {
        if(IsHost || connection!=server || reader.Length!=UpgradeRuntimeBytes || RunUpgradeController.LocalState==null)return;
        var r=RunUpgradeController.LocalState.Runtime;
        r.Hits=reader.ReadInt();r.Momentum=reader.ReadInt();r.WarCryBonus=reader.ReadInt();
        uint lunge=reader.ReadUInt(),dash=reader.ReadUInt();
        if(lunge>r.LungeResetVersion){r.LungeResetVersion=lunge;r.ResetLunge=true;}
        if(dash>r.DashResetVersion){r.DashResetVersion=dash;r.ResetDash=true;}
        r.ShieldUntil=Time.time+reader.ReadFloat();r.ParryUntil=Time.time+reader.ReadFloat();
        r.SpecialReadyAt=Time.time+reader.ReadFloat();r.WarCryUntil=Time.time+reader.ReadFloat();
        r.ExhaustFrom=Time.time+reader.ReadFloat();r.ExhaustUntil=Time.time+reader.ReadFloat();
        r.EmpoweredLunge=reader.ReadByte()!=0;
    }
    private void RefreshPeerBuffs(Peer peer,int round,float remaining)
    {
        var r=peer.Perks.Runtime;
        int bonus=RunUpgradeController.HealthBonus(peer.Perks),delta=bonus-r.AppliedHealthBonus;
        r.AppliedHealthBonus=bonus;r.MaxHealth=GameplayHud.StartingHealth+bonus;
        if(peer.Health>0)peer.Health=Mathf.Clamp(peer.Health+Mathf.Max(0,delta),0,r.MaxHealth);
        r.Health=peer.Health;r.Position=PlayerSoundPosition(peer.Position);
        if(remaining>0f && round>r.LastHealedWave)
        {
            r.LastHealedWave=round;
            if(peer.Perks.Has("survivor") && peer.Health>0)peer.Health=Mathf.Min(r.MaxHealth,peer.Health+RunUpgradeController.Buffs.survivorHeal);
        }
        TickPeerExhaustion(peer.Perks);
        if(r.ResetLunge){r.ResetLunge=false;peer.NextLungeAt=Time.time;}
    }
    private static void TickPeerExhaustion(RunPerkState s)
    {
        var r=s.Runtime;
        if(r.WarCryOwner!=null && !r.WarCryOwner.Has("warcry")){r.WarCryUntil=0f;r.ExhaustPending=false;}
        if(r.ExhaustPending && Time.time>=r.WarCryUntil)
        {r.ExhaustPending=false;r.ExhaustFrom=Time.time;r.ExhaustUntil=Time.time+RunUpgradeController.Buffs.warCryExhaustion;}
    }
    internal void UpgradeAlliesInRange(RunPerkState source,float radius,List<RunPerkState> result)
    {
        if(!InMatch || !IsHost)return;
        var local=RunUpgradeController.LocalState;
        if(local!=null && local!=source && gameplayHud!=null && gameplayHud.Health>0 && Vector3.Distance(local.Runtime.Position,source.Runtime.Position)<=radius)result.Add(local);
        foreach(var p in peers.Values)
            if(p.Perks!=source && p.Health>0 && Vector3.Distance(PlayerSoundPosition(p.Position),source.Runtime.Position)<=radius)result.Add(p.Perks);
    }
    private bool DamageUpgradePeer(Peer peer,int amount,CombatEnemy attacker=null,bool shared=false)
    {
        if(peer.Health<=0 || amount<=0)return false;
        var state=peer.Perks;state.Runtime.Position=PlayerSoundPosition(peer.Position);state.Runtime.Health=peer.Health;
        if(!shared && RunUpgradeController.TryDefend(state,attacker))return false;
        if(!shared)amount=ShareUpgradeDamage(state,amount);
        int taken=Mathf.Min(peer.Health,amount);peer.Health=Mathf.Max(0,peer.Health-amount);state.Runtime.Health=peer.Health;
        if (peer.Health == 0)
        {
            peer.DashStartedAt = peer.LungeStartedAt = peer.AreaStartedAt = float.NegativeInfinity;
            peer.PendingLunges.Clear();
            peer.MeleeArmed = false;
            peer.LibraryHazardApplied = true;
        }
        RunUpgradeController.TookDamage(state,taken,attacker);
        return taken > 0;
    }
    internal int ShareLocalUpgradeDamage(int amount)=>ShareUpgradeDamage(RunUpgradeController.LocalState,amount);
    private int ShareUpgradeDamage(RunPerkState victim,int amount)
    {
        if(!InMatch || !IsHost)return amount;
        var local=RunUpgradeController.LocalState;
        RunPerkState receiver=null;Peer receivingPeer=null;
        if(local!=null && local!=victim && local.Has("sacrifice") && gameplayHud!=null && gameplayHud.Health>0)receiver=local;
        else foreach(var peer in peers.Values)
            if(peer.Perks!=victim && peer.Health>0 && peer.Perks.Has("sacrifice")){receiver=peer.Perks;receivingPeer=peer;break;}
        if(receiver==null)return amount;
        int share=Mathf.Clamp(Mathf.RoundToInt(amount*RunUpgradeController.Buffs.sacrificeShare),0,amount);
        if(receivingPeer!=null)DamageUpgradePeer(receivingPeer,share,shared:true);
        else
        {
            int taken=Mathf.Min(gameplayHud.Health,share);gameplayHud.SetHealth(gameplayHud.Health-share);
            receiver.Runtime.Health=gameplayHud.Health;RunUpgradeController.TookDamage(receiver,taken,null);
        }
        return amount-share;
    }
    private void RegisterUpgradeDodge(Peer peer)
    {
        peer.DodgeSequence++;
        float age=Time.time-peer.DashStartedAt;
        float duration=localMovement!=null?localMovement.DashDuration:.15f;
        float token=peer.DashStartedAt;
        if(peer.Perks.Has("evade") && localMelee!=null && Time.time-peer.LungeStartedAt<=localMelee.LungeDurationFor(peer.Perks))
        {age=Time.time-peer.LungeStartedAt;duration=localMelee.LungeDurationFor(peer.Perks);token=peer.LungeStartedAt;}
        RunUpgradeController.NotifyDodge(peer.Perks,token,age,duration);
    }
}
