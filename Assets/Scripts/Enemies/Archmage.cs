using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Spell = ArchmagePatterns.Spell;

[DefaultExecutionOrder(532)]
public sealed class Archmage : CombatEnemy
{
    internal const int MaximumHealth = 1000;
    internal const int OrbCount = 4;
    private const float EntranceEffectDuration = 0.55f;
    private const float EntranceRevealTime = 0.10f;
    private const float ReadyDuration = 0.90f;
    private const float TravelDuration = 0.62f;
    private const float OrbHeight = 1.05f;
    private const float OrbContactInterval = 1.05f;

    [SerializeField] private GameObject wizardOrbe;
    [SerializeField] private AnimationClip idleClip, chargeClip, castClip;
    [SerializeField] private Material effectMaterial;

    internal enum Stage : byte { Ready, Travel, Cast, Dead }

    internal struct State
    {
        internal Vector3 Position, From, To, Focus, Orb0, Orb1, Orb2, Orb3;
        internal float Yaw, Age;
        internal uint CastId, HitSequence;
        internal ulong HitHistory;
        internal int Health, Seed;
        internal Stage Stage;
        internal Spell Spell;
        internal byte Round, ActiveOrbs;
        internal bool Second;
    }

    private struct Orb
    {
        internal Vector3 Position;
        internal byte Target;
        internal float NextContact;
    }

    private readonly List<Vector3> pads = new List<Vector3>();
    private readonly List<int> remainingPads = new List<int>();
    private readonly List<ArchmagePatterns.Tile> tiles = new List<ArchmagePatterns.Tile>(36);
    private readonly List<ArchmagePatterns.FireLane> fire = new List<ArchmagePatterns.FireLane>(20);
    private readonly Vector3[] playerPositions = new Vector3[5];
    private readonly List<byte> living = new List<byte>(4);
    private readonly Orb[] orbs = new Orb[OrbCount];
    private WasdBlockMovement player;
    private GameplayHud hud;
    private CoopSession session;
    private ArchmagePatterns.Arena arena;
    private ArchmageVfx effects;
    private GiantKingHud bossHud;
    private EnemyDamageFeedback feedback;
    private CharacterWhiteFlash hitFlash;
    private Renderer[] skins;
    private Transform visual;
    private Animator animator;
    private Transform leftFoot, rightFoot, hips;
    private Vector3 restPosition, hipRest;
    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable[] poses;
    private AnimationClip[] clips;

    private Stage stage;
    private Spell spell;
    private Vector3 from, to, focus;
    private State remote;
    private bool hasRemote, second, resolved;
    private float started, previousAge;
    private int seed, nextSpell, currentPad, hitPlayers;
    private byte round, activeOrbs;
    private uint castId, shownCastStart, shownCastImpact, hitSequence, shownHit;
    private bool playedEntrance, playedTravel;
    private ulong hitHistory;

    internal static Archmage Active { get; private set; }
    internal override int Health { get; private protected set; } = MaximumHealth;
    internal override int HealthLimit => MaximumHealth;
    internal override bool UpgradeAttackWarning => stage == Stage.Cast && spell != Spell.Corruption;
    private bool IsReplica => session != null && session.InMatch && !session.IsHost;
    private float Age => Mathf.Max(0f, Time.time - started);

    internal override void ConfigureForWave(WasdBlockMovement source) => player = source;

    private void Start()
    {
        player = player != null ? player : FindAnyObjectByType<WasdBlockMovement>();
        hud = FindAnyObjectByType<GameplayHud>();
        session = FindAnyObjectByType<CoopSession>();
        if (wizardOrbe == null || effectMaterial == null || idleClip == null || chargeClip == null || castClip == null)
        {
            Debug.LogError("Archmage needs Wizard_Orbe, spell animations and an effect material.", this);
            enabled = false;
            return;
        }

        BuildArena();
        var model = Instantiate(wizardOrbe, transform);
        model.name = "Wizard_Orbe";
        visual = model.transform;
        visual.localScale *= 1.16f;
        animator = model.GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman)
        {
            Debug.LogError("Wizard_Orbe needs its humanoid avatar.", this);
            enabled = false;
            return;
        }

        restPosition = visual.localPosition;
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips != null) hipRest = hips.localPosition;
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        skins = model.GetComponentsInChildren<Renderer>(true);
        hitFlash = new CharacterWhiteFlash(visual);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        clips = new[] { idleClip, chargeClip, castClip };
        graph = PlayableGraph.Create("Archmage spell poses");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, clips.Length);
        poses = new AnimationClipPlayable[clips.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            poses[i] = AnimationClipPlayable.Create(graph, clips[i]);
            poses[i].SetSpeed(0);
            graph.Connect(poses[i], 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Archmage", animator).SetSourcePlayable(mixer);
        graph.Play();
        effects = new ArchmageVfx(transform, effectMaterial);
        if (hud != null)
        {
            bossHud = new GiantKingHud((RectTransform)hud.transform, "ARCHMAGE");
            feedback = new EnemyDamageFeedback((RectTransform)hud.transform, Camera.main, "Archmage", 0.65f);
        }
        if (!hasRemote)
        {
            transform.position = pads[currentPad];
            started = Time.time;
        }
        else if (stage == Stage.Cast)
            BuildPattern();
        Active = this;
    }

    private void BuildArena()
    {
        LibraryWorld library = LibraryWorld.Active;
        BoxCollider boundary = library != null ? library.WoodBoundary : player != null ? player.MovementBoundary : null;
        Vector3 center = boundary != null ? boundary.transform.TransformPoint(boundary.center) : transform.position;
        if (library != null) center.y = library.transform.position.y;
        else if (player != null && player.TryGetGroundHeight(center, out float floor)) center.y = floor;
        Quaternion rotation = boundary != null ? boundary.transform.rotation : Quaternion.identity;
        Vector3 scale = boundary != null ? boundary.transform.lossyScale : Vector3.one;
        Vector2 size = boundary != null ? new Vector2(boundary.size.x * Mathf.Abs(scale.x), boundary.size.z * Mathf.Abs(scale.z))
            : Vector2.one * 35.3f;
        arena = new ArchmagePatterns.Arena(center, rotation, size);

        if (library != null)
        {
            foreach (Transform child in library.GetComponentsInChildren<Transform>(true))
            {
                if (child.name != "Teleport pads") continue;
                foreach (Transform pad in child)
                    pads.Add(new Vector3(pad.position.x, center.y, pad.position.z));
                break;
            }
        }
        if (pads.Count != 0)
        {
            currentPad = pads.FindIndex(point => (point - center).sqrMagnitude < 0.04f);
            if (currentPad < 0) currentPad = 0;
            return;
        }
        pads.Add(center);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                pads.Add(arena.World(size.x * x * 0.38f, size.y * z * 0.38f));
    }

    private void Update()
    {
        if (effects == null) return;
        if (IsReplica)
        {
            if (!hasRemote) return;
            transform.SetPositionAndRotation(remote.Position, Quaternion.Euler(0f, remote.Yaw, 0f));
            return;
        }
        Tick(Time.time, Time.deltaTime);
    }

    internal void Tick(float now, float delta)
    {
        if (Health <= 0) return;
        RefreshPlayers();
        AdvanceOrbs(now, delta);
        if (Health <= 0 || living.Count == 0) return;

        float age = Mathf.Max(0f, now - started);
        if (stage == Stage.Ready && age >= ReadyDuration)
            StartNextSpell(now);
        else if (stage == Stage.Travel)
        {
            if (age >= TravelDuration * 0.54f)
                transform.position = to;
            if (age >= TravelDuration)
                StartNextSpell(now);
        }
        else if (stage == Stage.Cast)
        {
            ResolveSpell(age, now);
            if (Health <= 0) return;
            if (age >= ArchmagePatterns.Duration(spell))
            {
                if (round + 1 < ArchmagePatterns.Rounds(spell, second))
                    BeginRound(now, (byte)(round + 1));
                else if (second && spell != Spell.FullMap)
                    BeginSpell(Spell.FullMap, now);
                else
                    BeginTravel(now);
            }
        }
        Vector3 look = playerPositions[NearestPlayer(transform.position)];
        Vector3 facing = Vector3.ProjectOnPlane(look - transform.position, Vector3.up);
        if (facing.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(facing);
    }

    private void RefreshPlayers()
    {
        living.Clear();
        if (player != null && (hud == null || hud.Health > 0))
        {
            living.Add(1);
            playerPositions[1] = player.transform.position;
        }
        if (session == null || !session.InMatch || !session.IsHost) return;
        for (byte id = 2; id < playerPositions.Length; id++)
        {
            if (!session.TryGetLivingPeerPosition(id, out Vector3 position)) continue;
            position.y = arena.Center.y;
            living.Add(id);
            playerPositions[id] = position;
        }
    }

    private byte NearestPlayer(Vector3 point)
    {
        byte nearest = living[0];
        float best = float.PositiveInfinity;
        foreach (byte id in living)
        {
            float squared = (playerPositions[id] - point).sqrMagnitude;
            if (squared >= best) continue;
            best = squared;
            nearest = id;
        }
        return nearest;
    }

    private void StartNextSpell(float now)
    {
        second |= Health <= MaximumHealth / 2;
        BeginSpell((Spell)nextSpell, now);
        nextSpell = (nextSpell + 1) % 4;
    }

    private void BeginTravel(float now)
    {
        if (remainingPads.Count == 0)
            for (int i = 0; i < pads.Count; i++)
                if (i != currentPad) remainingPads.Add(i);

        if (remainingPads.Count == 0)
        {
            stage = Stage.Ready;
            started = now;
            return;
        }

        int index = UnityEngine.Random.Range(0, remainingPads.Count);
        currentPad = remainingPads[index];
        remainingPads.RemoveAt(index);
        from = transform.position;
        to = pads[currentPad];
        stage = Stage.Travel;
        started = now;
    }

    private void BeginSpell(Spell next, float now)
    {
        spell = next;
        seed = UnityEngine.Random.Range(1, int.MaxValue);
        stage = Stage.Cast;
        BeginRound(now, 0);
    }

    private void BeginRound(float now, byte next)
    {
        round = next;
        focus = playerPositions[NearestPlayer(transform.position)];
        started = now;
        previousAge = 0f;
        resolved = false;
        hitPlayers = 0;
        castId++;
        BuildPattern();
    }

    private void BuildPattern() => ArchmagePatterns.Build(spell, arena, focus,
        spell == Spell.Fire ? seed : seed ^ (round * 1619), round, second, tiles, fire);

    private void ResolveSpell(float age, float now)
    {
        float warning = ArchmagePatterns.Warning(spell);
        int damage = ArchmagePatterns.Damage(spell, second);
        if (spell == Spell.Fire && age >= warning)
        {
            foreach (byte id in living)
            {
                if ((hitPlayers & (1 << id)) != 0) continue;
                Vector3 point = playerPositions[id] + Vector3.up * 0.75f;
                foreach (var lane in fire)
                {
                    float start = warning + lane.Delay;
                    if (age < start || previousAge > start + ArchmagePatterns.FireTravel) continue;
                    if (!ArchmagePatterns.NearSegment(ArchmagePatterns.FirePosition(lane, previousAge),
                        ArchmagePatterns.FirePosition(lane, age), point, second ? 1.05f : 0.94f)) continue;
                    hitPlayers |= 1 << id;
                    HitPlayer(id, damage);
                    break;
                }
            }
        }
        else if (!resolved && age >= warning)
        {
            resolved = true;
            if (spell == Spell.Corruption)
                SpawnOrbs(now);
            else foreach (byte id in living)
            {
                foreach (var tile in tiles)
                {
                    if (!ArchmagePatterns.Contains(arena, tile, playerPositions[id])) continue;
                    HitPlayer(id, damage);
                    break;
                }
            }
        }
        previousAge = age;
    }

    private void SpawnOrbs(float now)
    {
        for (int i = 0; i < OrbCount; i++)
        {
            // Existing orbs stay in play until they are dodged or countered.
            if (OrbIsActive(i)) continue;
            Vector3 offset = Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 1.55f;
            orbs[i] = new Orb
            {
                Position = transform.position + offset + Vector3.up * OrbHeight,
                Target = living[i % living.Count],
                NextContact = now + 0.35f
            };
            activeOrbs |= (byte)(1 << i);
        }
    }

    private bool OrbIsActive(int index) => (activeOrbs & (1 << index)) != 0;
    private void ClearOrb(int index) => activeOrbs &= (byte)~(1 << index);

    private void AdvanceOrbs(float now, float delta)
    {
        if (living.Count == 0) return;
        for (int i = 0; i < OrbCount; i++)
        {
            if (!OrbIsActive(i) || Health <= 0) continue;
            ref Orb orb = ref orbs[i];
            if (!living.Contains(orb.Target)) orb.Target = NearestPlayer(orb.Position);
            Vector3 target = playerPositions[orb.Target] + Vector3.up * OrbHeight;
            Vector3 start = orb.Position;
            float speed = (second ? 4.85f : 3.65f) + i * 0.32f;
            orb.Position = Vector3.MoveTowards(start, target, delta * speed);
            if (now < orb.NextContact || !ArchmagePatterns.NearSegment(start, orb.Position, target, 0.70f)) continue;
            if (HitPlayer(orb.Target, ArchmagePatterns.Damage(Spell.Corruption, second)))
                ClearOrb(i);
            else
                orb.NextContact = now + OrbContactInterval;
        }
    }

    // True means the player negated the contact with a dodge, parry or shield.
    private bool HitPlayer(byte id, int damage)
    {
        if (Health <= 0) return false;
        if (id != 1) return session != null && session.CounterOrTakeArchmageHit(id, damage, this);
        if (hud == null || player == null || hud.Health <= 0) return false;
        if (player.IsDodging)
        {
            hud.ShowPerfectDodge(player.transform);
            return true;
        }
        return !hud.TakeDamage(damage, this);
    }

    internal bool TryCounterOrb(Vector3 origin, Vector3 forward, float range)
    {
        if (IsReplica || Health <= 0) return false;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        float best = range * range;
        int candidate = -1;
        for (int i = 0; i < OrbCount; i++)
        {
            if (!OrbIsActive(i)) continue;
            Vector3 offset = Vector3.ProjectOnPlane(orbs[i].Position - origin, Vector3.up);
            if (offset.sqrMagnitude > best || Vector3.Dot(offset.normalized, forward) < 0.3f) continue;
            best = offset.sqrMagnitude;
            candidate = i;
        }
        if (candidate < 0) return false;
        CombatAudio.ParryImpact(orbs[candidate].Position);
        ClearOrb(candidate);
        return true;
    }

    private void LateUpdate()
    {
        if (effects == null) return;
        float age = Age;
        bool alive = stage != Stage.Dead && (!IsReplica || hasRemote);
        bool entering = alive && stage == Stage.Ready && castId == 0;
        bossHud?.Update(Health, MaximumHealth, second, float.PositiveInfinity, alive);
        if (alive)
        {
            bossHud?.SetTitle(stage == Stage.Cast ? "ARCHMAGE  /  " + ArchmagePatterns.Name(spell) : "ARCHMAGE");
            UpdatePose(age);
        }
        foreach (var skin in skins)
            skin.enabled = alive && (!entering || age >= EntranceRevealTime) &&
                (stage != Stage.Travel || age < 0.17f || age > TravelDuration * 0.72f);

        if (hitSequence != shownHit && alive) hitFlash.Pulse();
        uint unseen = hitSequence - shownHit;
        for (int i = (int)Math.Min(unseen, 8u) - 1; i >= 0; i--)
        {
            byte hit = (byte)(hitHistory >> (i * 8));
            feedback?.ShowHit(transform.position, hit & 63, (LungeMan.CriticalHit)(hit >> 6));
        }
        shownHit = hitSequence;
        feedback?.Update(transform.position, Health, MaximumHealth, false);
        hitFlash.Update();

        effects.ShowEntrance(entering && age < EntranceEffectDuration, transform.position, age / EntranceEffectDuration);
        if (entering && !playedEntrance)
        {
            playedEntrance = true;
            if (age < 0.20f) CombatAudio.MagicImpact(transform.position, 0.45f);
        }
        effects.ShowTravel(alive && stage == Stage.Travel, from, to, age / TravelDuration);
        effects.ShowCast(alive && stage == Stage.Cast, spell, arena, tiles, fire, age, seed, second);
        for (int i = 0; i < OrbCount; i++)
            effects.ShowOrb(i, alive && OrbIsActive(i), orbs[i].Position, second);
        if (stage == Stage.Travel)
        {
            if (!playedTravel && age < 0.24f) CombatAudio.Teleport(from);
            playedTravel = true;
        }
        else playedTravel = false;
        if (stage == Stage.Cast && castId != shownCastStart)
        {
            shownCastStart = castId;
            if (age < 0.25f) CombatAudio.MagicCharge(transform.position);
        }
        if (stage == Stage.Cast && castId != shownCastImpact && age >= ArchmagePatterns.Warning(spell))
        {
            shownCastImpact = castId;
            if (age < ArchmagePatterns.Warning(spell) + 0.23f)
            {
                if (spell == Spell.FullMap) CombatAudio.KingLanding(arena.Center);
                else if (spell == Spell.Viribus) CombatAudio.KingLanding(focus);
                else CombatAudio.MagicCast(spell == Spell.Lightning ? focus : transform.position);
            }
        }
    }

    private void UpdatePose(float age)
    {
        int pose = stage == Stage.Cast ? (age < ArchmagePatterns.Warning(spell) ? 1 : 2) : 0;
        for (int i = 0; i < poses.Length; i++) mixer.SetInputWeight(i, i == pose ? 1f : 0f);
        float time = pose == 0 ? Mathf.Repeat(age, clips[pose].length) :
            Mathf.Min(pose == 1 ? age : age - ArchmagePatterns.Warning(spell), clips[pose].length * 0.99f);
        poses[pose].SetTime(time);
        visual.localPosition = restPosition;
        graph.Evaluate(0f);
        if (hips != null) hips.localPosition = new Vector3(hipRest.x, hips.localPosition.y, hipRest.z);
        float feet = Mathf.Min(leftFoot != null ? leftFoot.position.y : transform.position.y,
            rightFoot != null ? rightFoot.position.y : transform.position.y);
        visual.position += Vector3.up * (transform.position.y + 0.03f - feet);
    }

    internal override void ApplyMeleeStrike(int strike) => ApplyAreaStrike(10 + Mathf.Clamp(strike, 0, 2));

    internal override void ApplyAreaStrike(int damage)
    {
        if (Health <= 0 || damage <= 0 || IsReplica) return;
        Health -= RollPlayerDamage(damage, Health, out byte hit);
        hitHistory = (hitHistory << 8) | hit;
        hitSequence++;
        if (Health <= 0)
        {
            stage = Stage.Dead;
            activeOrbs = 0;
        }
    }

    internal State GetState() => new State
    {
        Position = transform.position, Yaw = transform.eulerAngles.y, Age = Age, Health = Health,
        Stage = stage, Spell = spell, Second = second, Round = round, From = from, To = to, Focus = focus,
        CastId = castId, Seed = seed, HitSequence = hitSequence, HitHistory = hitHistory, ActiveOrbs = activeOrbs,
        Orb0 = orbs[0].Position, Orb1 = orbs[1].Position, Orb2 = orbs[2].Position, Orb3 = orbs[3].Position
    };

    internal void ApplyState(State state)
    {
        if (!hasRemote) transform.position = state.Position;
        bool changed = !hasRemote || castId != state.CastId;
        remote = state;
        hasRemote = true;
        stage = state.Stage;
        spell = state.Spell;
        second = state.Second;
        round = state.Round;
        from = state.From;
        to = state.To;
        focus = state.Focus;
        started = Time.time - state.Age;
        Health = state.Health;
        castId = state.CastId;
        seed = state.Seed;
        hitSequence = state.HitSequence;
        hitHistory = state.HitHistory;
        activeOrbs = state.ActiveOrbs;
        orbs[0].Position = state.Orb0;
        orbs[1].Position = state.Orb1;
        orbs[2].Position = state.Orb2;
        orbs[3].Position = state.Orb3;
        if (changed && effects != null && stage == Stage.Cast) BuildPattern();
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        effects?.Hide();
        bossHud?.Hide();
        feedback?.Hide();
    }

    private void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        effects?.Dispose();
        bossHud?.Dispose();
        feedback?.Dispose();
    }
}
