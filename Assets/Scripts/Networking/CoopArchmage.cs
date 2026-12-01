using Unity.Collections;
using UnityEngine;

internal sealed partial class CoopSession
{
    private const int ArchmageStateBytes = 133;

    internal bool CounterOrTakeArchmageHit(byte id, int damage, CombatEnemy attacker)
    {
        if (!InMatch || !IsHost) return false;
        foreach (var peer in peers.Values)
            if (peer.Id == id && peer.Health > 0)
                return TryRegisterPeerDodge(peer) || !DamageUpgradePeer(peer, damage, attacker);
        return false;
    }

    private static void WriteArchmage(ref DataStreamWriter writer, Archmage.State state)
    {
        WriteVector(ref writer, state.Position);
        WriteVector(ref writer, state.From);
        WriteVector(ref writer, state.To);
        WriteVector(ref writer, state.Focus);
        WriteVector(ref writer, state.Orb0);
        WriteVector(ref writer, state.Orb1);
        WriteVector(ref writer, state.Orb2);
        WriteVector(ref writer, state.Orb3);
        writer.WriteFloat(state.Yaw);
        writer.WriteFloat(state.Age);
        writer.WriteUInt(state.CastId);
        writer.WriteUInt(state.HitSequence);
        writer.WriteULong(state.HitHistory);
        writer.WriteInt(state.Health);
        writer.WriteInt(state.Seed);
        writer.WriteByte((byte)state.Stage);
        writer.WriteByte((byte)state.Spell);
        writer.WriteByte(state.Round);
        writer.WriteByte(state.ActiveOrbs);
        writer.WriteByte(state.Second ? (byte)1 : (byte)0);
    }

    private static Archmage.State ReadArchmage(ref DataStreamReader reader) => new Archmage.State
    {
        Position = ReadVector(ref reader), From = ReadVector(ref reader), To = ReadVector(ref reader),
        Focus = ReadVector(ref reader), Orb0 = ReadVector(ref reader), Orb1 = ReadVector(ref reader),
        Orb2 = ReadVector(ref reader), Orb3 = ReadVector(ref reader),
        Yaw = reader.ReadFloat(), Age = reader.ReadFloat(), CastId = reader.ReadUInt(),
        HitSequence = reader.ReadUInt(), HitHistory = reader.ReadULong(), Health = reader.ReadInt(),
        Seed = reader.ReadInt(), Stage = (Archmage.Stage)reader.ReadByte(),
        Spell = (ArchmagePatterns.Spell)reader.ReadByte(), Round = reader.ReadByte(),
        ActiveOrbs = reader.ReadByte(), Second = reader.ReadByte() == 1
    };

    private static bool ValidArchmage(Archmage.State state) =>
        ValidEnemyPosition(state.Position) && ValidEnemyPosition(state.From) && ValidEnemyPosition(state.To) &&
        ValidEnemyPosition(state.Focus) && ValidEnemyPosition(state.Orb0) && ValidEnemyPosition(state.Orb1) &&
        ValidEnemyPosition(state.Orb2) && ValidEnemyPosition(state.Orb3) &&
        float.IsFinite(state.Yaw) && float.IsFinite(state.Age) && state.Age >= 0f &&
        state.Stage <= Archmage.Stage.Dead && state.Spell <= ArchmagePatterns.Spell.FullMap &&
        state.Round < ArchmagePatterns.Rounds(state.Spell, state.Second) && (state.ActiveOrbs & 0xF0) == 0 &&
        state.Health >= 0 && state.Health <= Archmage.MaximumHealth;
}
