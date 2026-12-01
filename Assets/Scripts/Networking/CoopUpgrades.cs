using Unity.Collections;
using Unity.Networking.Transport;
using UnityEngine;

internal sealed partial class CoopSession
{
    private const byte UpgradeMessage = 4;
    private const int UpgradeRequestBytes = 11;
    private const int UpgradeStateBytes = 35;
    private const int SpecialRequestBytes = 10;
    private const int UpgradeRuntimeBytes = 51;
    private const byte NoUpgrade = byte.MaxValue;
    private float nextUpgradeBroadcast;

    internal void TickUpgradeChoices(int round, float remaining)
    {
        if (!InMatch || !IsHost) return;
        foreach (var pair in peers)
        {
            var peer = pair.Value;
            if (round > 0) peer.Perks.OpenOffer(round);
            if (remaining <= 0f) peer.Perks.FinishOffer();
            ApplyPeerUpgradeHealth(peer);RefreshPeerBuffs(peer,round,remaining);
        }
        if (Time.unscaledTime < nextUpgradeBroadcast) return;
        nextUpgradeBroadcast = Time.unscaledTime + .15f;
        foreach (var pair in peers){SendUpgradeState(pair.Key,pair.Value.Perks);SendUpgradeRuntime(pair.Key,pair.Value.Perks);}
    }
    private static void ApplyPeerUpgradeHealth(Peer peer)
    {
        int bonus=RunUpgradeController.HealthBonus(peer.Perks);
        int delta=bonus-peer.Perks.Runtime.AppliedHealthBonus;
        peer.Perks.Runtime.AppliedHealthBonus=bonus;
        peer.Perks.Runtime.MaxHealth=GameplayHud.StartingHealth+bonus;
        if(peer.Health>0)peer.Health=Mathf.Min(peer.Perks.Runtime.MaxHealth,peer.Health+Mathf.Max(0,delta));
    }

    internal bool TryAdvanceAfterUpgradeChoices()
    {
        if(!InMatch || !IsHost || RevivalPending || waveDirector==null || waveDirector.UpgradeRemaining<=0f || RunUpgradeController.Local==null)return false;
        int round=waveDirector.UpgradeRound;
        if(!RunUpgradeController.ReadyForNextWave(RunUpgradeController.Local.State,round))return false;
        foreach(var peer in peers.Values)
            if(!RunUpgradeController.ReadyForNextWave(peer.Perks,round))return false;
        RunUpgradeController.Local.State.FinishOffer();
        foreach(var peer in peers.Values){peer.Perks.FinishOffer();ApplyPeerUpgradeHealth(peer);}
        waveDirector.CompleteUpgradeIntermission();
        nextUpgradeBroadcast=0f;
        return true;
    }
    internal void RequestUpgrade(int round, string id, bool block = false)
    {
        if (!InMatch || IsHost) return;
        int index = PerkCatalog.Current.IndexOf(id);
        if (index < 0 || driver.BeginSend(server, out var writer, UpgradeRequestBytes) != 0) return;
        WriteUpgradeHeader(ref writer, block ? (byte)2 : (byte)0);
        writer.WriteInt(round);
        writer.WriteByte((byte)index);
        driver.EndSend(writer);
    }
    private void SendUpgradeState(NetworkConnection connection, RunPerkState state)
    {
        if (driver.BeginSend(connection,out var writer,UpgradeStateBytes + state.Choices.Length) != 0) return;
        WriteUpgradeState(ref writer,state);
        driver.EndSend(writer);
    }
    private void WriteUpgradeHeader(ref DataStreamWriter writer, byte kind)
    {
        writer.WriteByte(UpgradeMessage);
        writer.WriteByte(kind);
        writer.WriteUInt(runNumber);
    }

    private void WriteUpgradeState(ref DataStreamWriter writer, RunPerkState state)
    {
        WriteUpgradeHeader(ref writer, 1);
        writer.WriteUInt(state.Revision);
        writer.WriteULong(state.OwnedMask);
        writer.WriteULong(state.BlockedMask);
        writer.WriteByte(UpgradeIndex(state.ActiveSpecial));
        writer.WriteInt(state.OfferRound);
        writer.WriteByte(UpgradeIndex(state.Selected));
        writer.WriteByte(state.OfferOpen ? (byte)1 : (byte)0);
        writer.WriteByte(state.BlockUsed ? (byte)1 : (byte)0);
        writer.WriteByte((byte)state.Choices.Length);
        foreach(var id in state.Choices) writer.WriteByte(UpgradeIndex(id));
    }
    private void ReceiveUpgrade(NetworkConnection connection, DataStreamReader reader)
    {
        if(reader.Length < 6 || reader.ReadByte() != UpgradeMessage) return;
        byte kind = reader.ReadByte();
        if (reader.ReadUInt() != runNumber || (started && localBlock == null)) return;
        if(kind==3){if(IsHost && started && reader.Length==SpecialRequestBytes && peers.TryGetValue(connection,out var caster) && caster.Health>0 && (libraryTransition==null || !libraryTransition.IsTransitioning)){float aim=reader.ReadFloat();if(!float.IsFinite(aim) || Mathf.Abs(aim)>360f)return;RefreshPeerBuffs(caster,0,0f);caster.Perks.Runtime.Forward=Quaternion.Euler(0f,aim,0f)*Vector3.forward;RunUpgradeController.ActivateSpecial(caster.Perks);}return;}
        if(kind==4){ReceiveUpgradeRuntime(connection,reader);return;}
        if(IsHost)
        {
            if((kind != 0 && kind != 2) || reader.Length != UpgradeRequestBytes || !started || !peers.TryGetValue(connection,out var peer) || peer.Health<=0) return;
            int round = reader.ReadInt();
            string id = UpgradeId(reader.ReadByte());
            if(waveDirector == null || waveDirector.UpgradeRemaining <= 0f || round != peer.Perks.OfferRound || id.Length == 0) return;
            if(kind==2 ? peer.Perks.TryBlock(id) : peer.Perks.TryChoose(id))
            {
                nextUpgradeBroadcast=0f;
                if(kind==0){peer.Perks.FinishOffer();ApplyPeerUpgradeHealth(peer);TryAdvanceAfterUpgradeChoices();}
            }
            return;
        }
        if(connection != server || kind != 1 || reader.Length < UpgradeStateBytes || RunUpgradeController.Local == null) return;
        uint revision = reader.ReadUInt();
        ulong mask = reader.ReadULong();
        ulong blockedMask = reader.ReadULong();
        byte specialIndex = reader.ReadByte();
        int offerRound = reader.ReadInt();
        byte selectedIndex = reader.ReadByte(), open = reader.ReadByte(), blockUsed = reader.ReadByte(), count = reader.ReadByte();
        var catalog = PerkCatalog.Current.perks;
        if(count > 6 || reader.Length != UpgradeStateBytes + count || open > 1 || blockUsed > 1 || offerRound < 0 ||
            (mask >> catalog.Length) != 0 || (blockedMask >> catalog.Length)!=0 || (mask & blockedMask)!=0 || !ValidUpgradeIndex(specialIndex) || !ValidUpgradeIndex(selectedIndex)) return;
        var choices = new string[count];
        for(int i=0;i<count;i++)
        {
            byte index=reader.ReadByte();
            if(index>=catalog.Length || (blockedMask & (1UL<<index))!=0) return;
            choices[i]=catalog[index].id;
            for(int j=0;j<i;j++) if(choices[j]==choices[i]) return;
        }
        string special=UpgradeId(specialIndex), selected=UpgradeId(selectedIndex);
        if(special.Length>0 && (!catalog[specialIndex].special || (mask & (1UL << specialIndex))==0)) return;
        if(selected.Length>0 && (mask & (1UL << selectedIndex))==0) return;
        RunUpgradeController.Local.State.ApplyNetworkReplica(revision,mask,blockedMask,special,offerRound,selected,choices,open!=0,blockUsed!=0);
    }
    private static byte UpgradeIndex(string id)
    {
        int index=PerkCatalog.Current.IndexOf(id);
        return index<0 ? NoUpgrade : (byte)index;
    }
    private static bool ValidUpgradeIndex(byte index) => index==NoUpgrade || index<PerkCatalog.Current.perks.Length;
    private static string UpgradeId(byte index) => index<PerkCatalog.Current.perks.Length ? PerkCatalog.Current.perks[index].id : "";
}
