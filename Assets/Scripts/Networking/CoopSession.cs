using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class CoopSession : MonoBehaviour
{
    internal const string GameScene = "Assets/Scenes/SampleScene.unity";
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const int MaxPlayers = 4;
    private const float ConnectionTimeout = 20f;
    private const string Protocol = "dtls";
    private const byte PositionMessage = 1;
    private const byte SnapshotMessage = 2;
    private const byte WardrobePositionMessage = 5;
    private const byte WardrobeSnapshotMessage = 6;
    private const int SnapshotHeaderBytes = 14;
    private const int PlayerBytes = 37;
    private const int PositionBytes = 64;
    private const int WardrobeBytes = sizeof(uint) - sizeof(byte);
    private const int CombatSnapshotBytes = 118 + 63 + 42;
    private const float RemoteDodgeGrace = 0.15f;
    private const float MeleePacketSlack = 0.10f;
    private const byte NoDash = byte.MaxValue;

    private sealed class Peer
    {
        public byte Id;
        public bool RetryVote;
        public Vector2 Position;
        public uint LibraryHazardSequence;
        public Vector3 LibraryHazardDestination;
        public float LibraryHazardStarted;
        public bool LibraryHazardApplied;
        public uint LastSequence;
        public uint Appearance = new CharacterProfile("").Appearance;
        public bool SupportsWardrobe;
        public byte MeleeFlash;
        public byte MeleeSwingAudio, MeleeHitAudio;
        public int Health = GameplayHud.StartingHealth;
        public uint LastMelee;
        public float NextMelee;
        public bool MeleeArmed;
        public uint LastLungeRequest, LungeSequence; public float LungeYaw, NextLungeAt; public float LungeStartedAt=float.NegativeInfinity; public Vector3 LungePrevious; public bool LungeHit;
        public readonly RunPerkState Perks = new RunPerkState();
        public bool VitalityApplied;
        public uint LastAreaRequest, AreaSequence;
        public float NextAreaAttack;
        public float AreaStartedAt = float.NegativeInfinity;
        public Vector3 AreaOrigin;
        public Vector3 DashOrigin, DashEnd;
        public float DashStartedAt = float.NegativeInfinity;
        public readonly List<PendingLungeHit> PendingLunges = new List<PendingLungeHit>();
        public uint DodgeSequence;
        public readonly Dictionary<GiantChargeAttack, uint> LastGiantSprints = new Dictionary<GiantChargeAttack, uint>();
        public byte SprintHit;
        public Vector3 SprintPush;
    }

    private sealed class Avatar
    {
        public GameObject Object;
        public Animator Animator;
        public PlayerLifeVfx Life;
        public bool Alive = true;
        public uint Appearance;
        public byte MeleeFlash;
        public CharacterWhiteFlash WhiteFlash;
        public uint AreaSequence;
        public uint LungeSequence;
        public byte SprintHit;
        public byte MeleeSwingAudio, MeleeHitAudio;
    }

    private readonly Dictionary<NetworkConnection, Peer> peers = new Dictionary<NetworkConnection, Peer>();
    private readonly Dictionary<byte, Avatar> avatars = new Dictionary<byte, Avatar>();
    private NetworkDriver driver;
    private NetworkConnection server;
    private Transform localBlock;
    private WasdBlockMovement localMovement;
    private PlayerMeleeCombo localMelee;
    private GameplayHud gameplayHud;
    private LungeMan lungeMan;
    private GiantChargeAttack giant;
    private RedNinja ninja;
    private TrueHealer healer;
    private LibraryStageTransition libraryTransition;
    private Task authentication;
    private string pendingInvite;
    private bool hosting, busy, started, previousRunInBackground;
    private int operation;
    private float nextTick, connectionDeadline;
    private uint sequence, lastSnapshot, lastDodge;
    private byte localId, legacyLocalAppearance;
    private uint localAppearance;
    private bool hostSupportsWardrobe;
    private float nextWardrobeProbe;
    private uint meleeSequence;
    private float meleeYaw;
    private byte meleeStrike;
    private byte meleeImpactFlash;
    private byte localSprintHit, lastSprintHit;
    private byte localMeleeSwingAudio, localMeleeHitAudio, lastLocalHitAudio;

    internal bool IsHost => driver.IsCreated && hosting;
    internal bool InMatch => started && driver.IsCreated;
    internal bool Active => busy || driver.IsCreated;
    internal bool CanStart => IsHost && !started && peers.Count > 0;
    internal int Count { get; private set; }
    internal string Status { get; private set; } = "Host a game or enter an invite code.";
    internal string Invite { get; private set; }

    private async Task Authenticate()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private Task EnsureAuthenticated()
    {
        if (authentication == null || authentication.IsCompleted)
            authentication = Authenticate();
        return authentication;
    }

    internal void Host()
    {
        if (!Active)
            Connect(null);
    }

    internal void Join(string input)
    {
        if (Active)
            return;

        string code = input.Trim().ToUpperInvariant();
        if (!IsInviteCode(code))
        {
            Status = "Paste a valid Relay invite code.";
            return;
        }
        Connect(code);
    }

    internal static bool IsInviteCode(string code) => code.Length > 0 && code.Length <= 12 &&
        System.Linq.Enumerable.All(code, c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9');

    private async void Connect(string code)
    {
        int currentOperation = ++operation;
        busy = true;
        var profile = CharacterProfiles.Active;
        localAppearance = profile.Appearance;
        legacyLocalAppearance = profile.LegacyAppearance;
        hostSupportsWardrobe = false;
        nextWardrobeProbe = 0f;
        previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        Status = code == null ? "Creating Relay lobby..." : "Connecting through Relay...";
        try
        {
            await EnsureAuthenticated();
            if (currentOperation != operation)
                return;

            if (code == null)
            {
                var allocation = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                if (currentOperation != operation)
                    return;
                string invite = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                if (currentOperation != operation)
                    return;

                Open(AllocationUtils.ToRelayServerData(allocation, Protocol));
                if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0 || driver.Listen() != 0)
                    throw new InvalidOperationException("Could not bind the Relay host.");
                hosting = true;
                localId = 1;
                Count = 1;
                pendingInvite = invite;
            }
            else
            {
                var allocation = await RelayService.Instance.JoinAllocationAsync(code);
                if (currentOperation != operation)
                    return;

                var relay = AllocationUtils.ToRelayServerData(allocation, Protocol);
                Open(relay);
                server = driver.Connect(relay.Endpoint);
                if (!server.IsCreated)
                    throw new InvalidOperationException("Could not connect to the Relay host.");
            }
        }
        catch (Exception error)
        {
            if (currentOperation == operation)
            {
                Debug.LogWarning($"Co-op Relay setup failed: {error.GetType().Name}: {error.Message}");
                Stop(code == null ? "Could not create a Relay lobby. Check Unity Services and retry."
                    : "Could not join. Check the code and ask the host to keep the lobby open.");
            }
        }
        finally
        {
            if (currentOperation == operation)
                busy = false;
        }
    }

    private void Open(RelayServerData relay)
    {
        var settings = new NetworkSettings();
        try
        {
            settings.WithRelayParameters(ref relay);
            driver = NetworkDriver.Create(settings);
        }
        finally
        {
            settings.Dispose();
        }
        nextTick = 0f;
        connectionDeadline = Time.unscaledTime + ConnectionTimeout;
    }

    internal void StartGame()
    {
        if (CanStart)
            EnterGame();
    }

    private void EnterGame()
    {
        started = true;
        SceneManager.sceneLoaded += OnGameLoaded;
        SceneManager.LoadScene(GameScene);
    }

    private void OnGameLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != GameScene)
            return;
        SceneManager.sceneLoaded -= OnGameLoaded;
        localBlock = GameObject.Find("Personagem").transform;
        localMovement = localBlock.GetComponent<WasdBlockMovement>();
        localMelee = localBlock.GetComponent<PlayerMeleeCombo>();
        gameplayHud = FindAnyObjectByType<GameplayHud>();
        lungeMan = FindAnyObjectByType<LungeMan>();
        giant = FindAnyObjectByType<GiantChargeAttack>();
        ninja = FindAnyObjectByType<RedNinja>();
        healer = FindAnyObjectByType<TrueHealer>();
        waveDirector = FindAnyObjectByType<WaveDirector>();
        libraryTransition = FindAnyObjectByType<LibraryStageTransition>();
        Vector2 spawn = Spawn(localId);
        localBlock.position = new Vector3(spawn.x, localBlock.position.y, spawn.y);
    }

    private static Vector2 Spawn(byte id) => new Vector2((id - 1) * 2f, 0f);
    private Vector2 LocalPosition => localBlock == null ? Spawn(localId) :
        new Vector2(localBlock.position.x, localBlock.position.z);

    private void Update()
    {
        if (!driver.IsCreated)
            return;
#if ENABLE_INPUT_SYSTEM
        if (started && gameplayHud != null && gameplayHud.Health > 0 && !PlayerBindings.Blocked &&
            UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            Stop();
            return;
        }
#endif

        driver.ScheduleUpdate().Complete();
        var relayStatus = driver.GetRelayConnectionStatus();
        if (relayStatus == RelayConnectionStatus.AllocationInvalid)
        {
            Stop("The Relay session expired.");
            return;
        }
        if (IsHost && pendingInvite != null && relayStatus == RelayConnectionStatus.Established)
        {
            Invite = pendingInvite;
            pendingInvite = null;
            Status = "Lobby open. Copy the invite code to share it.";
        }

        if (IsHost)
            AcceptPlayers();

        for (int i = 0; i < 256; i++)
        {
            var kind = driver.PopEvent(out var connection, out var reader);
            if (kind == NetworkEvent.Type.Empty)
                break;

            if (kind == NetworkEvent.Type.Disconnect)
            {
                if (IsHost)
                    RemovePeer(connection);
                else if (connection == server)
                {
                    Stop("Disconnected from the Relay host.");
                    return;
                }
            }
            else if (kind == NetworkEvent.Type.Data)
            {
                var upgradePrefix=reader;
                if(upgradePrefix.Length>0 && upgradePrefix.ReadByte()==UpgradeMessage){ReceiveUpgrade(connection,reader);continue;}
                if (IsHost)
                    ReceivePosition(connection, reader);
                else if (connection == server)
                {
                    var prefix = reader;
                    if (prefix.Length > 0 && prefix.ReadByte() == WaveEnemyMessage) ReceiveWaveEnemy(reader);
                    else ReceiveSnapshot(reader);
                }
            }
        }

        if (IsHost && started)
        {
            ApplyPeerLibraryHazards(Time.time);
            ResolvePeerLunges(Time.time);
            foreach (var peer in peers.Values)
                if (avatars.TryGetValue(peer.Id, out var avatar))
                    PresentAvatarLife(avatar, peer.Health > 0, true);
            TickTeamDefeat();
        }
        foreach (var avatar in avatars.Values)
        {
            avatar.WhiteFlash.Update();
            avatar.Life?.Advance();
        }

        float now = Time.unscaledTime;
        if (now > connectionDeadline && (IsHost ? Invite == null : localId == 0))
        {
            Stop("Relay connection timed out.");
            return;
        }
        if (now < nextTick)
            return;
        nextTick = now + 0.05f;

        if (IsHost)
            Broadcast();
        else if (localId != 0)
        {
            SendPosition(hostSupportsWardrobe);
            // Until the host replies with the new snapshot, keep the old packet for older builds.
            if (!hostSupportsWardrobe && now >= nextWardrobeProbe)
            {
                nextWardrobeProbe = now + 1f;
                SendPosition(true);
            }
        }
    }

    private void AcceptPlayers()
    {
        NetworkConnection connection;
        while ((connection = driver.Accept()).IsCreated)
        {
            if (started || peers.Count >= MaxPlayers - 1)
            {
                driver.Disconnect(connection);
                continue;
            }

            byte id = 2;
            while (System.Linq.Enumerable.Any(peers.Values, peer => peer.Id == id))
                id++;
            peers.Add(connection, new Peer { Id = id, Position = Spawn(id) });
            Count = peers.Count + 1;
        }
    }

    private void RemovePeer(NetworkConnection connection)
    {
        if (!peers.TryGetValue(connection, out var peer))
            return;
        peers.Remove(connection);
        RemoveAvatar(peer.Id);
        Count = peers.Count + 1;
    }

    private void SendPosition(bool wardrobe)
    {
        if (driver.BeginSend(server, out var writer, PositionBytes + (wardrobe ? WardrobeBytes : 0)) != 0)
            return;
        writer.WriteByte(wardrobe ? WardrobePositionMessage : PositionMessage);
        writer.WriteUInt(++sequence);
        writer.WriteUInt(runNumber);
        writer.WriteByte(retryVote ? (byte)1 : (byte)0);
        WritePosition(ref writer, LocalPosition);
        if (wardrobe) writer.WriteUInt(localAppearance);
        else writer.WriteByte(legacyLocalAppearance);
        writer.WriteUInt(meleeSequence);
        writer.WriteFloat(meleeYaw);
        writer.WriteByte(meleeStrike);
        writer.WriteByte(meleeImpactFlash);
        writer.WriteByte(localMovement != null ? localMovement.MeleeFlashSequence : (byte)0);
        Vector3 dashOrigin = Vector3.zero;
        byte dashAge = NoDash;
        if (localMovement != null && localMovement.TryGetDash(out dashOrigin, out float age))
            dashAge = (byte)Mathf.Clamp(Mathf.RoundToInt(age * 1000f), 0, NoDash - 1);
        writer.WriteByte(dashAge);
        WritePosition(ref writer, new Vector2(dashOrigin.x, dashOrigin.z));
        writer.WriteUInt(localMelee != null ? localMelee.AreaAttackSequence : 0u);
        Vector3 areaOrigin = localMelee != null ? localMelee.AreaAttackOrigin : Vector3.zero;
        WritePosition(ref writer, new Vector2(areaOrigin.x, areaOrigin.z));
        writer.WriteByte(localMeleeSwingAudio);
        writer.WriteUInt(libraryHazardAcknowledgement);
        writer.WriteUInt(localMelee!=null?localMelee.LungeSequence:0u);
        writer.WriteFloat(localMelee!=null?Mathf.Atan2(localMelee.LungeDirection.x,localMelee.LungeDirection.z)*Mathf.Rad2Deg:0f);
        driver.EndSend(writer);
    }

    private void ReceivePosition(NetworkConnection connection, DataStreamReader reader)
    {
        if (reader.Length < PositionBytes || !peers.TryGetValue(connection, out var peer))
            return;
        byte message = reader.ReadByte();
        bool wardrobe = message == WardrobePositionMessage;
        if (wardrobe ? reader.Length != PositionBytes + WardrobeBytes :
            message != PositionMessage || reader.Length != PositionBytes || peer.SupportsWardrobe)
            return;

        uint positionSequence = reader.ReadUInt();
        if (reader.ReadUInt() != runNumber) return;
        bool votedToRetry = reader.ReadByte() == 1;
        var position = ReadPosition(ref reader);
        if (!TryReadAppearance(ref reader, wardrobe, out uint appearance))
            return;
        uint melee = reader.ReadUInt();
        float yaw = reader.ReadFloat();
        byte strike = reader.ReadByte();
        byte impactFlash = reader.ReadByte();
        byte meleeFlash = reader.ReadByte();
        byte dashAge = reader.ReadByte();
        var dashOrigin = ReadPosition(ref reader);
        uint areaSequence = reader.ReadUInt();
        var areaOrigin = ReadPosition(ref reader);
        byte swingAudio = reader.ReadByte();
        uint hazardAcknowledgement = reader.ReadUInt();
        uint lungeRequest=reader.ReadUInt();float lungeYaw=reader.ReadFloat();
        if (positionSequence <= peer.LastSequence || !Valid(position))
            return;
        peer.SupportsWardrobe = wardrobe;
        peer.LastSequence = positionSequence;
        peer.Appearance = appearance;
        if (teamDefeated && votedToRetry) peer.RetryVote = true;
        if (started)
        {
            if (peer.Health <= 0 || (libraryTransition != null && libraryTransition.IsTransitioning))
            {
                peer.LastLungeRequest = lungeRequest;
                peer.LastAreaRequest = areaSequence;
                peer.LastMelee = melee;
                peer.MeleeFlash = meleeFlash;
                peer.MeleeSwingAudio = swingAudio;
                peer.MeleeArmed = false;
                return;
            }
            // Old position packets cannot undo the host's teleport before the client has applied it.
            if (peer.LibraryHazardSequence != 0 &&
                (!peer.LibraryHazardApplied || hazardAcknowledgement != peer.LibraryHazardSequence)) return;
            float now = Time.time;
            if (localMovement != null)
            {
                var constrained = localMovement.ClampToMovementBoundary(ToWorld(position));
                position = new Vector2(constrained.x, constrained.z);
            }
            peer.Position = position;
            peer.Perks.Runtime.Position=PlayerSoundPosition(position);peer.Perks.Runtime.Health=peer.Health;
            peer.Perks.Runtime.Forward=Quaternion.Euler(0f,float.IsFinite(yaw)?yaw:0f,0f)*Vector3.forward;
            if(lungeRequest>peer.LastLungeRequest){
                peer.LastLungeRequest=lungeRequest;
                if(peer.Health>0 && localMelee!=null && float.IsFinite(lungeYaw) && Mathf.Abs(lungeYaw)<=360f &&
                    !peer.Perks.Runtime.Stunned && now+MeleePacketSlack>=peer.NextLungeAt && now>=peer.AreaStartedAt+localMelee.AreaDurationFor(peer.Perks)){
                    peer.LungeSequence=lungeRequest;peer.LungeYaw=lungeYaw;peer.LungeStartedAt=now;
                    peer.NextLungeAt=now+localMelee.LungeCooldownFor(peer.Perks);peer.LungePrevious=ToWorld(position);peer.LungeHit=false;
                }
            }
            if(peer.Health>0 && peer.LungeSequence!=0 && localMelee!=null && !peer.LungeHit && now-peer.LungeStartedAt<=localMelee.LungeDurationFor(peer.Perks)+MeleePacketSlack){
                peer.LungeHit=localMelee.TryApplyLungeSegment(peer.LungePrevious,ToWorld(position),Quaternion.Euler(0f,peer.LungeYaw,0f)*Vector3.forward,peer.Perks);
                peer.LungePrevious=ToWorld(position);
            }
            RecordPeerDash(peer, dashAge, dashOrigin, position, now);
            if (peer.Health > 0 && swingAudio != peer.MeleeSwingAudio && ValidMeleeAudio(swingAudio))
            {
                peer.MeleeSwingAudio = swingAudio;
                CombatAudio.Swing(PlayerSoundPosition(position), swingAudio & 3);
            }
            if (meleeFlash != peer.MeleeFlash)
            {
                // Validate the attack start independently of the different clip impact times.
                peer.MeleeArmed = !peer.Perks.Runtime.Stunned && now + MeleePacketSlack >= peer.NextMelee;
                if (peer.MeleeArmed)
                    peer.NextMelee = now + (localMelee != null ? localMelee.AttackCooldownFor(peer.Perks) : PlayerMeleeCombo.DefaultAttackCooldown);
            }
            if (melee > peer.LastMelee)
            {
                peer.LastMelee = melee;
                if (peer.MeleeArmed && impactFlash == meleeFlash)
                {
                    peer.MeleeArmed = false;
                    if (peer.Health > 0 && localMelee != null && now >= peer.AreaStartedAt + localMelee.AreaDurationFor(peer.Perks) &&
                        strike < PlayerMeleeCombo.StrikeCount && Mathf.Abs(yaw) <= 360f &&
                        localMelee.ApplyMeleeAttack(ToWorld(position), Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, strike, peer.Perks))
                        peer.MeleeHitAudio = NextMeleeAudio(peer.MeleeHitAudio, strike);
                }
            }
            if (areaSequence > peer.LastAreaRequest)
            {
                peer.LastAreaRequest = areaSequence;
                if (peer.Health > 0 && localMelee != null && !peer.Perks.Runtime.Stunned && now + MeleePacketSlack >= peer.NextAreaAttack &&
                    Valid(areaOrigin) && (areaOrigin - position).sqrMagnitude <= 1f &&
                    now - peer.DashStartedAt >= WasdBlockMovement.PerfectDodgeWindow)
                {
                    peer.AreaSequence = areaSequence;
                    peer.AreaStartedAt = now;
                    peer.AreaOrigin = ToWorld(areaOrigin);
                    peer.AreaOrigin.y = localBlock.position.y;
                    peer.NextAreaAttack = now + localMelee.AreaCooldownFor(peer.Perks);
                    peer.MeleeArmed = false;
                    peer.NextMelee = Mathf.Max(peer.NextMelee, now + localMelee.AreaDurationFor(peer.Perks));
                    localMelee.SpawnAreaWave(peer.AreaOrigin, true, owner:peer.Perks);
                }
            }
        }
        peer.MeleeFlash = meleeFlash;
        if (localBlock != null)
            SetAvatar(peer.Id, position, appearance, meleeFlash, peer.AreaSequence, peer.AreaOrigin,
                AreaProgress(peer), peer.SprintHit, peer.LungeSequence, peer.LungeYaw, LungeProgress(peer), peer.Health > 0,
                localMelee != null ? localMelee.LungeDurationFor(peer.Perks) : 0f);
    }

    private void Broadcast()
    {
        uint snapshotSequence = ++sequence;
        foreach (var recipient in peers)
        {
            bool wardrobe = recipient.Value.SupportsWardrobe;
            int playerBytes = PlayerBytes + (wardrobe ? WardrobeBytes : 0);
            if (driver.BeginSend(recipient.Key, out var writer, SnapshotHeaderBytes + Count * playerBytes + CombatBytes) != 0)
                continue;
            writer.WriteByte(wardrobe ? WardrobeSnapshotMessage : SnapshotMessage);
            writer.WriteUInt(snapshotSequence);
            writer.WriteByte(recipient.Value.Id);
            writer.WriteByte(started ? (byte)1 : (byte)0);
            writer.WriteByte((byte)Count);
            writer.WriteUInt(runNumber);
            writer.WriteByte((byte)retryVotes);
            writer.WriteByte(teamDefeated ? (byte)1 : (byte)0);
            WritePlayer(ref writer, wardrobe, 1, LocalPosition, localAppearance,
                localMovement != null ? localMovement.MeleeFlashSequence : (byte)0,
                localMelee != null ? localMelee.AreaAttackSequence : 0u,
                localMelee != null ? localMelee.AreaAttackOrigin : Vector3.zero,
                localMelee != null ? localMelee.AreaAttackProgress : 1f, localSprintHit,
                localMeleeSwingAudio, localMeleeHitAudio, localMelee!=null?localMelee.LungeSequence:0u, localMelee!=null?Mathf.Atan2(localMelee.LungeDirection.x,localMelee.LungeDirection.z)*Mathf.Rad2Deg:0f, localMelee!=null?localMelee.LungeProgress:1f,
                gameplayHud == null || gameplayHud.Health > 0);
            foreach (var peer in peers.Values)
                WritePlayer(ref writer, wardrobe, peer.Id, peer.Position, peer.Appearance, peer.MeleeFlash,
                    peer.AreaSequence, peer.AreaOrigin, AreaProgress(peer), peer.SprintHit,
                    peer.MeleeSwingAudio, peer.MeleeHitAudio, peer.LungeSequence, peer.LungeYaw, LungeProgress(peer), peer.Health > 0);
            writer.WriteInt(recipient.Value.Health);
            writer.WriteUInt(recipient.Value.DodgeSequence);
            writer.WriteFloat(Mathf.Atan2(recipient.Value.SprintPush.x, recipient.Value.SprintPush.z));
            WriteLibraryHazard(ref writer, recipient.Value);
            writer.WriteByte(waveDirector != null ? (byte)1 : (byte)0);
            if (waveDirector != null) WriteWaveSnapshot(ref writer);
            else
            {
                WriteEnemy(ref writer, lungeMan != null ? lungeMan.GetState() : default);
                WriteGiant(ref writer, giant != null ? giant.GetState() : default);
                WriteNinja(ref writer, ninja != null ? ninja.GetState() : default);
                WriteHealer(ref writer, healer != null ? healer.GetState() : default);
            }
            driver.EndSend(writer);
        }
        BroadcastWaveEnemies(snapshotSequence);
    }

    private void ReceiveSnapshot(DataStreamReader reader)
    {
        if (reader.Length < SnapshotHeaderBytes)
            return;
        byte message = reader.ReadByte();
        bool wardrobe = message == WardrobeSnapshotMessage;
        if (!wardrobe && (message != SnapshotMessage || hostSupportsWardrobe))
            return;
        int playerBytes = PlayerBytes + (wardrobe ? WardrobeBytes : 0);
        uint snapshotSequence = reader.ReadUInt();
        byte assignedId = reader.ReadByte();
        bool start = reader.ReadByte() == 1;
        int count = reader.ReadByte();
        uint incomingRun = reader.ReadUInt();
        byte votes = reader.ReadByte();
        byte defeated = reader.ReadByte();
        if (count < 2 || count > MaxPlayers || assignedId < 2 || assignedId > MaxPlayers ||
            reader.Length < SnapshotHeaderBytes + count * playerBytes + 13 + LibraryHazardBytes || snapshotSequence <= lastSnapshot ||
            incomingRun < runNumber || votes > count || defeated > 1)
            return;

        hostSupportsWardrobe = wardrobe;
        lastSnapshot = snapshotSequence;
        localId = assignedId;
        Count = count;
        if (started && incomingRun != runNumber)
        {
            runNumber = incomingRun;
            LoadRetryScene();
            return;
        }
        teamDefeated = defeated == 1;
        retryVotes = votes;
        if (!started)
        {
            Status = "Connected. Waiting for the host to start.";
            if (start)
                EnterGame();
        }
        if (localBlock == null)
            return;

        int present = 0;
        byte sprintHit = lastSprintHit;
        for (int i = 0; i < count; i++)
        {
            byte id = reader.ReadByte();
            var position = ReadPosition(ref reader);
            bool validAppearance = TryReadAppearance(ref reader, wardrobe, out uint appearance);
            byte meleeFlash = reader.ReadByte();
            uint areaSequence = reader.ReadUInt();
            var areaOrigin = ToWorld(ReadPosition(ref reader));
            areaOrigin.y = localBlock.position.y;
            float areaProgress = reader.ReadByte() / 255f;
            byte hit = reader.ReadByte();
            byte swingAudio = reader.ReadByte();
            byte hitAudio = reader.ReadByte();
            uint lungeSequence=reader.ReadUInt();float lungeYaw=reader.ReadFloat();float lungeProgress=reader.ReadByte()/255f;
            bool alive = reader.ReadByte() == 1;
            if (id == localId)
            {
                sprintHit = hit;
                if (alive && hitAudio != lastLocalHitAudio && hitAudio != 0)
                    PlayHitAudio(hitAudio, PlayerSoundPosition(position), areaOrigin);
                lastLocalHitAudio = hitAudio;
            }
            if (id < 1 || id > MaxPlayers || id == localId || !Valid(position) || !validAppearance)
                continue;
            present |= 1 << id;
            SetAvatar(id, position, appearance, meleeFlash, areaSequence, areaOrigin, areaProgress, hit, lungeSequence, lungeYaw, lungeProgress, alive);
            if (!avatars.TryGetValue(id, out var avatar)) continue;
            if (alive && swingAudio != avatar.MeleeSwingAudio && ValidMeleeAudio(swingAudio))
                CombatAudio.Swing(avatar.Object.transform.position, swingAudio & 3);
            if (alive && hitAudio != avatar.MeleeHitAudio && hitAudio != 0)
                PlayHitAudio(hitAudio, avatar.Object.transform.position, areaOrigin);
            avatar.MeleeSwingAudio = swingAudio;
            avatar.MeleeHitAudio = hitAudio;
        }
        for (byte id = 1; id <= MaxPlayers; id++)
            if ((present & (1 << id)) == 0)
                RemoveAvatar(id);

        int health = reader.ReadInt();
        gameplayHud?.SetHealth(health);
        uint dodge = reader.ReadUInt();
        if (dodge > lastDodge)
        {
            lastDodge = dodge;
            gameplayHud?.ShowPerfectDodge(localBlock);
        }
        float pushAngle = reader.ReadFloat();
        if (sprintHit != lastSprintHit)
        {
            lastSprintHit = sprintHit;
            localMovement?.ApplySprintKnockback(new Vector3(Mathf.Sin(pushAngle), 0f, Mathf.Cos(pushAngle)));
        }
        if (!ReadLibraryHazard(ref reader)) return;
        byte waveMode = reader.ReadByte();
        if (waveMode == 1) { ReadWaveSnapshot(ref reader); return; }
        if (waveMode != 0 || reader.Length - reader.GetBytesRead() != CombatSnapshotBytes - 12) return;
        var enemyState = ReadEnemy(ref reader);
        lungeMan?.ApplyState(enemyState);
        var giantState = ReadGiant(ref reader);
        giant?.ApplyState(giantState);
        var ninjaState = ReadNinja(ref reader);
        ninja?.ApplyState(ninjaState);
        var healerState = ReadHealer(ref reader);
        healer?.ApplyState(healerState);
    }

    internal void QueueMeleeStrike(Vector3 forward, int strike)
    {
        meleeYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        meleeStrike = (byte)strike;
        meleeImpactFlash = localMovement.MeleeFlashSequence;
        meleeSequence++;
    }

    internal void RegisterMeleeSwing(int strike) =>
        localMeleeSwingAudio = NextMeleeAudio(localMeleeSwingAudio, strike);

    internal void RegisterMeleeHit(int strike) =>
        localMeleeHitAudio = NextMeleeAudio(localMeleeHitAudio, strike);

    private const int AreaHitCue = 3;

    internal void RegisterAreaHit(RunPerkState owner)
    {
        if (owner == RunUpgradeController.LocalState)
        {
            RegisterMeleeHit(AreaHitCue);
            return;
        }

        foreach (var peer in peers.Values)
        {
            if (peer.Perks != owner)
                continue;
            peer.MeleeHitAudio = NextMeleeAudio(peer.MeleeHitAudio, AreaHitCue);
            return;
        }
    }

    private static void PlayHitAudio(byte cue, Vector3 position, Vector3 areaOrigin)
    {
        int kind = cue & 3;
        if (kind == AreaHitCue) CombatAudio.AreaHit(areaOrigin);
        else CombatAudio.Hit(position, kind);
    }

    // Two bits identify the sound. The upper bits let snapshots deliver each sound once.
    private static byte NextMeleeAudio(byte previous, int strike) =>
        (byte)(((previous >> 2) % 63 + 1) << 2 | strike);

    private static bool ValidMeleeAudio(byte cue) => cue != 0 && (cue & 3) < PlayerMeleeCombo.StrikeCount;

    private Vector3 PlayerSoundPosition(Vector2 position) =>
        new Vector3(position.x, localBlock != null ? localBlock.position.y : 0f, position.y);

    internal byte FindNearestLivingPeer(Vector3 origin, ref Vector3 target, ref float bestDistance)
    {
        if (!InMatch || !IsHost)
            return 0;

        byte nearestPeer = 0;
        var originXZ = new Vector2(origin.x, origin.z);
        foreach (var peer in peers.Values)
        {
            float distance = (peer.Position - originXZ).sqrMagnitude;
            if (peer.Health <= 0 || distance >= bestDistance)
                continue;

            target = ToWorld(peer.Position);
            bestDistance = distance;
            nearestPeer = peer.Id;
        }
        return nearestPeer;
    }

    internal bool TryGetLivingPeerPosition(byte id, out Vector3 position)
    {
        foreach (var peer in peers.Values)
        {
            if (peer.Id == id && peer.Health > 0)
            {
                position = ToWorld(peer.Position);
                return true;
            }
        }
        position = default;
        return false;
    }

    private void RecordPeerDash(Peer peer, byte age, Vector2 origin, Vector2 end, float now)
    {
        if (age == NoDash || localMovement == null || !Valid(origin)
            || (end - origin).sqrMagnitude > Mathf.Pow(localMovement.BaseDashReach*RunUpgradeController.DashDistanceMultiplier(peer.Perks) + 0.25f, 2f))
            return;

        peer.DashStartedAt = now - age * 0.001f;
        peer.DashOrigin = ToWorld(origin);
        peer.DashEnd = ToWorld(end);
        foreach (var hit in peer.PendingLunges)
            if (now <= hit.Contact + RemoteDodgeGrace && TimedDodge(peer, hit)) hit.Dodged = true;
    }

    internal void DamagePeersInLane(LungeMan enemy, float contact)
    {
        if (!InMatch || !IsHost)
            return;

        var lane = enemy.CurrentLane;
        foreach (var peer in peers.Values)
        {
            if (peer.Health <= 0)
                continue;

            var hit = new PendingLungeHit { Enemy = enemy, Lane = lane, Contact = contact,
                Hit = lane.Contains(ToWorld(peer.Position)) };
            hit.Dodged = TimedDodge(peer, hit);
            peer.PendingLunges.Add(hit);
        }
    }

    private static bool TimedDodge(Peer peer, PendingLungeHit hit)
    {
        if(peer.Perks.Has("evade") && peer.LungeSequence!=0 && hit.Contact>=peer.LungeStartedAt &&
            hit.Contact-peer.LungeStartedAt<=.1f && hit.Lane.Contains(ToWorld(peer.Position)))return true;
        float ageAtContact = hit.Contact - peer.DashStartedAt;
        return ageAtContact >= -RemoteDodgeGrace && ageAtContact <= WasdBlockMovement.PerfectDodgeWindow
            && hit.Lane.Intersects(peer.DashOrigin, peer.DashEnd);
    }

    private void ResolvePeerLunges(float now)
    {
        // Wait briefly for position packets from players reacting to the same lunge.
        foreach (var peer in peers.Values)
        {
            for (int i = peer.PendingLunges.Count - 1; i >= 0; i--)
            {
                var hit = peer.PendingLunges[i];
                if (hit.Enemy != null && now < hit.Contact + RemoteDodgeGrace) continue;
                peer.PendingLunges.RemoveAt(i);
                if (hit.Enemy == null) continue;
                if (hit.Dodged) RegisterUpgradeDodge(peer);
                else if (hit.Hit && peer.Health > 0)
                    DamageUpgradePeer(peer,hit.Enemy.RollLungeDamage(),hit.Enemy);
            }
        }
    }

    internal void RegisterLocalSprintHit() => localSprintHit++;

    internal void ResolvePeersInGiantSprint(GiantChargeAttack enemy, uint sprint, Vector3 start, Vector3 end)
    {
        if (!InMatch || !IsHost)
            return;

        foreach (var peer in peers.Values)
        {
            var giantId = enemy;
            if (peer.Health <= 0 || (peer.LastGiantSprints.TryGetValue(giantId, out uint lastSprint) && lastSprint == sprint))
                continue;

            var point = ToWorld(peer.Position);
            point.y = localBlock != null ? localBlock.position.y : start.y;
            if (!enemy.TrySprintContact(start, end, point, out var push))
                continue;

            peer.LastGiantSprints[giantId] = sprint;
            if (TryRegisterPeerDodge(peer))
                continue;

            peer.SprintHit++;
            peer.SprintPush = push;
            DamageUpgradePeer(peer,GiantChargeAttack.SprintDamage,enemy);
            if (avatars.TryGetValue(peer.Id, out var avatar))
            {
                avatar.SprintHit = peer.SprintHit;
                avatar.WhiteFlash.Pulse();
            }
        }
    }

    private static Vector3 ToWorld(Vector2 position) => new Vector3(position.x, 0f, position.y);

    internal void ResolvePeersInGiantJump(GiantChargeAttack enemy)
    {
        if (!InMatch || !IsHost || localBlock == null)
            return;

        foreach (var peer in peers.Values)
        {
            if (peer.Health <= 0)
                continue;

            var position = ToWorld(peer.Position);
            position.y = localBlock.position.y;
            if (enemy.IsInJumpSquare(position) && !TryRegisterPeerDodge(peer))
                DamageUpgradePeer(peer,GiantChargeAttack.JumpDamage,enemy);
        }
    }

    internal bool TryResolvePeerFireContact(Vector3 start, Vector3 end, float localFraction, out float fraction,CombatEnemy attacker=null)
    {
        fraction = localFraction;
        if (!InMatch || !IsHost || localBlock == null)
            return false;

        Peer target = null;
        foreach (var peer in peers.Values)
        {
            if (peer.Health <= 0)
                continue;
            var feet = ToWorld(peer.Position);
            feet.y = localBlock.position.y;
            if (localMovement != null && localMovement.TryGetGroundHeight(feet, out float ground))
                feet.y = ground;
            float contact = RedNinja.ContactFraction(start, end, feet);
            if (contact >= fraction)
                continue;
            target = peer;
            fraction = contact;
        }
        if (target == null)
            return false;
        if (!TryRegisterPeerDodge(target))
            DamageUpgradePeer(target,RedNinja.FireDamage,attacker);
        return true;
    }

    private bool TryRegisterPeerDodge(Peer peer)
    {
        if(peer.Perks.Has("evade") && localMelee!=null && peer.LungeSequence!=0 && Time.time-peer.LungeStartedAt<=localMelee.LungeDurationFor(peer.Perks))
        {RegisterUpgradeDodge(peer);return true;}
        float dashAge = Time.time - peer.DashStartedAt;
        if (localMovement == null || dashAge < 0f || dashAge > localMovement.BaseDashDuration*RunUpgradeController.DashTimeMultiplier(peer.Perks))
            return false;

        RegisterUpgradeDodge(peer);
        return true;
    }

    private static void WriteNinja(ref DataStreamWriter writer, RedNinja.State state)
    {
        writer.WriteByte((byte)state.Phase);
        WriteVector(ref writer, state.Position);
        writer.WriteFloat(state.Yaw);
        writer.WriteFloat(state.Elapsed);
        writer.WriteByte((byte)state.Health);
        writer.WriteUInt(state.HitSequence);
        writer.WriteULong(state.HitHistory);
        writer.WriteUInt(state.ShotSequence);
        writer.WriteByte((byte)state.Fire);
        WriteVector(ref writer, state.FirePosition);
        WriteVector(ref writer, state.FireDirection);
    }

    private static RedNinja.State ReadNinja(ref DataStreamReader reader) => new RedNinja.State
    {
        Phase = (RedNinja.Phase)reader.ReadByte(),
        Position = ReadVector(ref reader),
        Yaw = reader.ReadFloat(),
        Elapsed = reader.ReadFloat(),
        Health = reader.ReadByte(),
        HitSequence = reader.ReadUInt(),
        HitHistory = reader.ReadULong(),
        ShotSequence = reader.ReadUInt(),
        Fire = (RedNinja.FireStatus)reader.ReadByte(),
        FirePosition = ReadVector(ref reader),
        FireDirection = ReadVector(ref reader)
    };

    private static void WriteHealer(ref DataStreamWriter writer, TrueHealer.State state)
    {
        writer.WriteByte((byte)state.Phase);
        WriteVector(ref writer, state.Position);
        writer.WriteFloat(state.Yaw);
        writer.WriteFloat(state.Elapsed);
        writer.WriteByte((byte)state.Health);
        writer.WriteUInt(state.HitSequence);
        writer.WriteULong(state.HitHistory);
        writer.WriteUInt(state.HealSequence);
        writer.WriteByte((byte)state.Recipient);
        writer.WriteByte(state.RestoredHealth);
        writer.WriteUShort(state.RecipientId);
    }

    private static TrueHealer.State ReadHealer(ref DataStreamReader reader) => new TrueHealer.State
    {
        Phase = (TrueHealer.Phase)reader.ReadByte(),
        Position = ReadVector(ref reader),
        Yaw = reader.ReadFloat(),
        Elapsed = reader.ReadFloat(),
        Health = reader.ReadByte(),
        HitSequence = reader.ReadUInt(),
        HitHistory = reader.ReadULong(),
        HealSequence = reader.ReadUInt(),
        Recipient = (TrueHealer.HealRecipient)reader.ReadByte(),
        RestoredHealth = reader.ReadByte(),
        RecipientId = reader.ReadUShort()
    };

    private static void WriteGiant(ref DataStreamWriter writer, GiantChargeAttack.State state)
    {
        writer.WriteByte((byte)state.Phase);
        WriteVector(ref writer, state.Position);
        writer.WriteFloat(state.Yaw);
        writer.WriteFloat(state.Progress);
        writer.WriteInt(state.Health);
        writer.WriteUInt(state.HitSequence);
        writer.WriteULong(state.HitHistory);
        WriteVector(ref writer, state.JumpTarget);
        writer.WriteUInt(state.JumpImpact);
    }

    private static GiantChargeAttack.State ReadGiant(ref DataStreamReader reader) => new GiantChargeAttack.State
    {
        Phase = (GiantChargeAttack.Phase)reader.ReadByte(),
        Position = ReadVector(ref reader),
        Yaw = reader.ReadFloat(),
        Progress = reader.ReadFloat(),
        Health = reader.ReadInt(),
        HitSequence = reader.ReadUInt(),
        HitHistory = reader.ReadULong(),
        JumpTarget = ReadVector(ref reader),
        JumpImpact = reader.ReadUInt()
    };

    private static void WriteEnemy(ref DataStreamWriter writer, LungeMan.State state)
    {
        writer.WriteByte((byte)state.Phase);
        WriteVector(ref writer, state.Position);
        writer.WriteFloat(state.Yaw);
        WriteVector(ref writer, state.Origin);
        writer.WriteFloat(state.Length);
        writer.WriteFloat(state.Progress);
        writer.WriteInt(state.Health);
        writer.WriteUInt(state.HitSequence);
        writer.WriteULong(state.HitHistory);
    }

    private static LungeMan.State ReadEnemy(ref DataStreamReader reader) => new LungeMan.State
    {
        Phase = (LungeMan.Phase)reader.ReadByte(),
        Position = ReadVector(ref reader),
        Yaw = reader.ReadFloat(),
        Origin = ReadVector(ref reader),
        Length = reader.ReadFloat(),
        Progress = reader.ReadFloat(),
        Health = reader.ReadInt(),
        HitSequence = reader.ReadUInt(),
        HitHistory = reader.ReadULong()
    };

    private static void WriteVector(ref DataStreamWriter writer, Vector3 point)
    {
        writer.WriteFloat(point.x);
        writer.WriteFloat(point.y);
        writer.WriteFloat(point.z);
    }

    private static Vector3 ReadVector(ref DataStreamReader reader) =>
        new Vector3(reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());

    private float LungeProgress(Peer peer)=>peer.LungeSequence==0 || localMelee==null?1f:Mathf.Clamp01((Time.time-peer.LungeStartedAt)/localMelee.LungeDurationFor(peer.Perks));

    private float AreaProgress(Peer peer) => peer.AreaSequence == 0 || localMelee == null ? 1f :
        Mathf.Clamp01((Time.time - peer.AreaStartedAt) / localMelee.AreaDurationFor(peer.Perks));

    private void SetAvatar(byte id, Vector2 position, uint appearance, byte meleeFlash,
        uint areaSequence, Vector3 areaOrigin, float areaProgress, byte sprintHit, uint lungeSequence, float lungeYaw, float lungeProgress,
        bool alive, float lungeDuration = 0f)
    {
        if(!float.IsFinite(lungeYaw) || Mathf.Abs(lungeYaw)>360f)return;
        bool created = false;
        if (!avatars.TryGetValue(id, out var avatar))
        {
            var character = new GameObject("Co-op Player " + id);
            var visual = Instantiate(localBlock.Find("Player_Character"), character.transform, false);
            visual.localRotation = Quaternion.identity;
            avatar = new Avatar
            {
                Object = character, Appearance = uint.MaxValue, Animator = visual.GetComponent<Animator>(),
                WhiteFlash = new CharacterWhiteFlash(visual),
                Life = localMovement != null && localMovement.WindMaterial != null
                    ? new PlayerLifeVfx(character.transform, visual, localMovement.WindMaterial) : null
            };
            avatars.Add(id, avatar);
            created = true;
        }
        if (avatar.Appearance != appearance)
        {
            avatar.WhiteFlash.Reset();
            CharacterProfiles.ApplyAppearance(avatar.Object, CharacterProfile.FromAppearance("", appearance));
            avatar.Appearance = appearance;
        }
        var nextPosition = new Vector3(position.x, localBlock.position.y, position.y);
        var delta = nextPosition - avatar.Object.transform.position;
        bool moving = !created && delta.sqrMagnitude > 0.000001f && delta.sqrMagnitude < 25f;
        avatar.Object.transform.position = nextPosition;
        PresentAvatarLife(avatar, alive, !created);
        if (!alive || avatar.Life?.Reforming == true)
        {
            avatar.MeleeFlash = meleeFlash;
            avatar.AreaSequence = areaSequence;
            avatar.LungeSequence = lungeSequence;
            avatar.SprintHit = sprintHit;
            return;
        }
        if (avatar.MeleeFlash != meleeFlash)
        {
            avatar.MeleeFlash = meleeFlash;
            avatar.WhiteFlash.Pulse();
        }
        if (avatar.SprintHit != sprintHit)
        {
            avatar.SprintHit = sprintHit;
            avatar.WhiteFlash.Pulse();
        }
        if (avatar.AreaSequence != areaSequence)
        {
            avatar.AreaSequence = areaSequence;
            if (!IsHost && areaSequence != 0 && areaProgress < 1f && localMelee != null)
            {
                localMelee.SpawnAreaWave(areaOrigin, false, areaProgress);
                avatar.WhiteFlash.Pulse();
                localMelee.PlayAreaAnimation(avatar.Animator, areaProgress);
            }
        }
        bool lunging = lungeSequence != 0 && lungeProgress < 1f;
        if (lunging)
        {
            var rotation = Quaternion.Euler(0f, lungeYaw, 0f);
            avatar.Object.transform.rotation = rotation;
            if (avatar.LungeSequence != lungeSequence && localMelee != null)
                localMelee.PresentLunge(avatar.Animator, avatar.Object.transform, rotation * Vector3.forward,
                    lungeProgress, lungeDuration);
        }
        else if (moving)
            avatar.Object.transform.rotation = Quaternion.LookRotation(delta);
        avatar.LungeSequence = lungeSequence;
        if (avatar.Animator != null)
            avatar.Animator.SetBool("IsMoving", moving);
    }

    private void RemoveAvatar(byte id)
    {
        if (!avatars.TryGetValue(id, out var avatar))
            return;
        avatar.Life?.Dispose();
        Destroy(avatar.Object);
        avatars.Remove(id);
    }

    private static bool TryReadAppearance(ref DataStreamReader reader, bool wardrobe, out uint appearance)
    {
        if (wardrobe)
        {
            appearance = reader.ReadUInt();
            return appearance < CharacterProfile.AppearanceCount;
        }
        byte legacy = reader.ReadByte();
        appearance = CharacterProfile.FromLegacyAppearance(legacy).Appearance;
        return legacy < 128;
    }

    private static void WritePlayer(ref DataStreamWriter writer, bool wardrobe, byte id, Vector2 position, uint appearance, byte meleeFlash,
        uint areaSequence, Vector3 areaOrigin, float areaProgress, byte sprintHit, byte swingAudio, byte hitAudio, uint lungeSequence, float lungeYaw, float lungeProgress,
        bool alive)
    {
        writer.WriteByte(id);
        WritePosition(ref writer, position);
        if (wardrobe) writer.WriteUInt(appearance);
        else writer.WriteByte(CharacterProfile.FromAppearance("", appearance).LegacyAppearance);
        writer.WriteByte(meleeFlash);
        writer.WriteUInt(areaSequence);
        WritePosition(ref writer, new Vector2(areaOrigin.x, areaOrigin.z));
        writer.WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(areaProgress * 255f), 0, 255));
        writer.WriteByte(sprintHit);
        writer.WriteByte(swingAudio);
        writer.WriteByte(hitAudio);
        writer.WriteUInt(lungeSequence);writer.WriteFloat(lungeYaw);writer.WriteByte((byte)Mathf.Clamp(Mathf.RoundToInt(lungeProgress*255f),0,255));
        writer.WriteByte(alive ? (byte)1 : (byte)0);
    }

    private static void WritePosition(ref DataStreamWriter writer, Vector2 position)
    {
        writer.WriteFloat(position.x);
        writer.WriteFloat(position.y);
    }

    private static Vector2 ReadPosition(ref DataStreamReader reader) => new Vector2(reader.ReadFloat(), reader.ReadFloat());
    private static bool Valid(Vector2 p) => Mathf.Abs(p.x) <= 10000f && Mathf.Abs(p.y) <= 10000f;

    internal void Stop(string message = "Host a game or enter an invite code.")
    {
        bool returnToMenu = started;
        Close();
        Status = message;
        if (returnToMenu)
            SceneManager.LoadScene(MenuScene);
    }

    private void Close()
    {
        operation++;
        bool wasActive = Active;
        if (driver.IsCreated)
        {
            if (IsHost)
            {
                foreach (var connection in peers.Keys)
                    driver.Disconnect(connection);
            }
            else if (server.IsCreated)
                driver.Disconnect(server);

            driver.ScheduleUpdate().Complete();
            driver.Dispose();
            driver = default;
        }
        if (wasActive)
            Application.runInBackground = previousRunInBackground;
        server = default;
        hosting = busy = started = false;
        Count = localId = 0;
        sequence = lastSnapshot = lastDodge = 0;
        lastLibraryHazard = libraryHazardAcknowledgement = 0;
        Invite = pendingInvite = null;
        SceneManager.sceneLoaded -= OnGameLoaded;
        peers.Clear();
        runNumber = 0;
        ClearRunPresentation();
    }

    private void OnDestroy() => Close();
}
