using System.Collections.Generic;
using UnityEngine;

internal static class CombatAudio
{
    private const string Folder = "CombatAudio/";
    private const int TelegraphPriority = 52;
    private const int AttackPriority = 92;
    private const int FootstepPriority = 164;
    private static readonly System.Random Variation = new System.Random();
    private static readonly AudioSource[] Voices = new AudioSource[12];
    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
    private static GameObject voiceRoot;
    private static int nextVoice;

    private static AudioClip[] swings, hits, playerHurt;
    private static int lastSwing = -1, lastHit = -1, lastHurt = -1;

    internal static void Swing(Vector3 position, int strike)
    {
        swings ??= LoadVariants("KatanaSwing");
        float weight = Mathf.Clamp(strike, 0, 3);
        Play(Pick(swings, ref lastSwing), position, 0.36f + 0.035f * weight, AttackPriority,
            VaryPitch(1.05f - 0.055f * weight));
    }

    internal static void Hit(Vector3 position, int strike)
    {
        hits ??= LoadVariants("KatanaHit");
        float weight = Mathf.Clamp(strike, 0, 3);
        Play(Pick(hits, ref lastHit), position, 0.47f + 0.035f * weight, AttackPriority,
            VaryPitch(1.04f - 0.05f * weight));
    }

    internal static void LungeCut(Vector3 position) =>
        Play(Load("LungeDashCut"), position, 0.49f, TelegraphPriority, VaryPitch(1f));

    internal static void GiantWindup(Vector3 position) =>
        Play(Load("GiantSprintWindup"), position, 0.51f, TelegraphPriority, range: 44f);

    internal static void GiantStep(Vector3 position) =>
        Play(Load("GiantSprintStep"), position, 0.32f, FootstepPriority, VaryPitch(1f, 0.075f), range: 38f);

    internal static void AreaAttack(Vector3 position) =>
        Play(Load("PlayerM2Shout"), position, 0.59f, TelegraphPriority, VaryPitch(1f), range: 40f);

    internal static void AreaHit(Vector3 position) =>
        Play(Load("AreaHit"), position, 0.51f, AttackPriority);

    internal static void PlayerLunge(Vector3 position) =>
        Play(Load("PlayerLunge"), position, 0.48f, AttackPriority, VaryPitch(1f));

    internal static void SwordDash(Vector3 position) =>
        Play(Load("PlayerSwordDash"), position, 0.62f, TelegraphPriority, VaryPitch(1f, 0.035f),
            spatialBlend: 0.72f, range: 37f);

    internal static void LungeHit(Vector3 position) =>
        Play(Load("PlayerLungeHit"), position, 0.54f, AttackPriority, VaryPitch(1f));

    internal static void ParryImpact(Vector3 position) =>
        Play(Load("PlayerLungeHit"), position, 0.50f, TelegraphPriority, 1.31f);

    internal static void Dash(Vector3 position) =>
        Play(Load("PlayerDash"), position, 0.43f, AttackPriority, VaryPitch(1f), spatialBlend: 0.65f);

    internal static void PerfectDodge() => PlayLocal("PerfectDodge", 0.48f);

    internal static void GiantJump(Vector3 position) =>
        Play(Load("GiantJump"), position, 0.47f, TelegraphPriority, range: 42f);

    internal static void GiantLanding(Vector3 position) =>
        Play(Load("GiantLanding"), position, 0.59f, TelegraphPriority, range: 46f);

    internal static void KingEntrance(Vector3 position) =>
        Play(Load("KingEntrance"), position, 0.64f, 40, range: 55f);

    internal static void KingWindup(Vector3 position) =>
        Play(Load("KingWindup"), position, 0.59f, 44, range: 52f);

    internal static void KingStep(Vector3 position) =>
        Play(Load("KingStep"), position, 0.42f, 130, VaryPitch(1f, 0.08f), range: 42f);

    internal static void KingJump(Vector3 position) =>
        Play(Load("KingJump"), position, 0.56f, 44, range: 49f);

    internal static void KingLanding(Vector3 position) =>
        Play(Load("KingLanding"), position, 0.76f, 36, range: 58f);

    internal static void KingPillar(Vector3 position) =>
        Play(Load("KingPillar"), position, 0.40f, 104, VaryPitch(1f, 0.08f), range: 35f);

    internal static void KingRoar(Vector3 position) =>
        Play(Load("KingRoar"), position, 0.75f, 34, spatialBlend: 0.75f, range: 56f);

    internal static void PlayerHurt()
    {
        playerHurt ??= new[] { Load("PlayerHurt"), Load("PlayerHurt2"), Load("PlayerHurt3") };
        Play(Pick(playerHurt, ref lastHurt), Vector3.zero, 0.50f, 28, VaryPitch(1f), spatialBlend: 0f);
    }

    internal static void PlayerDefeat() => PlayLocal("PlayerDefeat", 0.55f);
    internal static void PlayerShatter(Vector3 position) =>
        Play(Load("PlayerShatter"), position, 0.63f, 27, range: 40f);
    internal static void PlayerReform(Vector3 position) =>
        Play(Load("PlayerReform"), position, 0.49f, 38, range: 38f);
    internal static void PlayerRevive(Vector3 position) =>
        Play(Load("PlayerRevive"), position, 0.60f, 26, range: 42f);

    internal static void NinjaCharge(Vector3 position) =>
        Play(Load("NinjaCharge"), position, 0.42f, TelegraphPriority, range: 38f);

    internal static void NinjaFire(Vector3 position) =>
        Play(Load("NinjaFire"), position, 0.50f, AttackPriority, VaryPitch(1f), range: 38f);

    internal static void NinjaImpact(Vector3 position) =>
        Play(Load("NinjaImpact"), position, 0.49f, AttackPriority, VaryPitch(1f));

    internal static void NinjaFizzle(Vector3 position) =>
        Play(Load("NinjaFizzle"), position, 0.31f, AttackPriority, VaryPitch(1f));

    internal static void NinjaStep(Vector3 position) =>
        Play(Load("NinjaStep"), position, 0.19f, FootstepPriority, VaryPitch(1f, 0.08f), range: 23f);

    internal static void EnemyHeal(Vector3 position) =>
        Play(Load("EnemyHeal"), position, 0.43f, TelegraphPriority);

    internal static void MagicCharge(Vector3 position) =>
        Play(Load("MagicCharge"), position, 0.37f, TelegraphPriority, VaryPitch(1f), range: 39f);

    internal static void MagicCast(Vector3 position) =>
        Play(Load("MagicCast"), position, 0.46f, TelegraphPriority, VaryPitch(1f), range: 39f);

    internal static void MagicImpact(Vector3 position, float volume = 0.42f) =>
        Play(Load("MagicImpact"), position, volume, AttackPriority, VaryPitch(1f, 0.065f));

    internal static void EyeBeam(Vector3 position) =>
        Play(Load("EyeBeam"), position, 0.51f, TelegraphPriority, range: 45f);

    internal static void Teleport(Vector3 position) =>
        Play(Load("LibraryTeleport"), position, 0.39f, AttackPriority);

    internal static void LibraryTeleport() => PlayLocal("LibraryTeleport", 0.49f);

    internal static void EnemyDown(Vector3 position) =>
        Play(Load("EnemyDown"), position, 0.29f, FootstepPriority, VaryPitch(1f, 0.08f));

    internal static void WaveStart() => PlayLocal("WaveStart", 0.37f);

    internal static void WaveCleared(bool final)
    {
        if (!MenuAudio.PlayingBossFinale)
            PlayLocal(final ? "RunCleared" : "WaveCleared", final ? 0.43f : 0.35f);
    }

    internal static void UpgradeChosen() => PlayLocal("UpgradeChosen", 0.37f);

    private static void PlayLocal(string name, float volume) =>
        Play(Load(name), Vector3.zero, volume, 32, spatialBlend: 0f);

    private static float VaryPitch(float pitch, float variation = 0.035f) =>
        pitch + ((float)Variation.NextDouble() * 2f - 1f) * variation;

    private static AudioClip Load(string name)
    {
        if (!Clips.TryGetValue(name, out AudioClip clip) || clip == null)
        {
            clip = Resources.Load<AudioClip>(Folder + name);
            Clips[name] = clip;
        }
        return clip;
    }

    private static AudioClip[] LoadVariants(string prefix)
    {
        var clips = new AudioClip[5];
        for (int i = 0; i < clips.Length; i++)
            clips[i] = Load(prefix + (i + 1));
        return clips;
    }

    private static AudioClip Pick(AudioClip[] clips, ref int previous)
    {
        int index = Variation.Next(previous < 0 ? clips.Length : clips.Length - 1);
        if (previous >= 0 && index >= previous)
            index++;
        previous = index;
        return clips[index];
    }

    private static void Play(AudioClip clip, Vector3 position, float volume, int priority,
        float pitch = 1f, float spatialBlend = 1f, float range = 34f)
    {
        if (clip == null)
            return;

        AudioSource source = TakeVoice(priority);
        if (source == null)
            return;

        source.transform.position = position;
        source.spatialBlend = spatialBlend;
        source.maxDistance = range;
        source.priority = priority;
        source.volume = volume;
        source.pitch = pitch;
        source.clip = clip;
        source.Play();
    }

    private static AudioSource TakeVoice(int priority)
    {
        if (voiceRoot == null)
        {
            voiceRoot = new GameObject("Combat Audio");
            System.Array.Clear(Voices, 0, Voices.Length);
            nextVoice = 0;
        }

        int replacement = -1;
        for (int offset = 0; offset < Voices.Length; offset++)
        {
            int index = (nextVoice + offset) % Voices.Length;
            AudioSource voice = Voices[index];
            if (voice == null)
            {
                var emitter = new GameObject("Combat Voice");
                emitter.transform.SetParent(voiceRoot.transform, false);
                voice = emitter.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 10f;
                voice.dopplerLevel = 0f;
                Voices[index] = voice;
            }

            if (!voice.isPlaying)
            {
                nextVoice = (index + 1) % Voices.Length;
                return voice;
            }

            // Attack cues may take over quieter sounds when all voices are busy.
            if (priority < FootstepPriority && voice.priority >= priority &&
                (replacement < 0 || voice.priority > Voices[replacement].priority))
                replacement = index;
        }

        if (replacement < 0)
            return null;
        nextVoice = (replacement + 1) % Voices.Length;
        Voices[replacement].Stop();
        return Voices[replacement];
    }
}
