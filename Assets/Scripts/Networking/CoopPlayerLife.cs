using System.Collections.Generic;
using Unity.Networking.Transport;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed partial class CoopSession
{
    private uint runNumber;
    private bool teamDefeated, retryVote;
    private int retryVotes;
    private float retryAt = float.PositiveInfinity;
    private float reviveAt = float.PositiveInfinity;
    private int revivalWave;

    internal bool TeamDefeated => teamDefeated;
    internal bool HasRetryVote => retryVote;
    internal int RetryVotes => retryVotes;
    private bool RevivalPending => !float.IsPositiveInfinity(reviveAt);
    internal bool HasLivingTeam
    {
        get
        {
            if (gameplayHud == null || gameplayHud.Health > 0) return true;
            foreach (var peer in peers.Values)
                if (peer.Health > 0) return true;
            return false;
        }
    }

    internal int LivingSpectatorTargets
    {
        get
        {
            int count = 0;
            foreach (var avatar in avatars.Values)
                if (CanSpectate(avatar)) count++;
            return count;
        }
    }

    private static bool CanSpectate(Avatar avatar) => avatar.Object != null && avatar.Alive;

    internal bool TryGetSpectatorTarget(byte id, out Transform target)
    {
        target = null;
        if (!avatars.TryGetValue(id, out var avatar) || !CanSpectate(avatar)) return false;
        target = avatar.Object.transform;
        return true;
    }

    internal byte NextSpectator(byte current, int direction)
    {
        int first = current == 0 ? (direction > 0 ? -1 : 0) : current - 1;
        for (int step = 1; step <= MaxPlayers; step++)
        {
            byte id = (byte)(((first + direction * step) % MaxPlayers + MaxPlayers) % MaxPlayers + 1);
            if (TryGetSpectatorTarget(id, out _)) return id;
        }
        return 0;
    }

    internal void QueueRoundRevival()
    {
        if (!InMatch || !IsHost || waveDirector == null || teamDefeated || !HasLivingTeam) return;
        bool anyoneDown = gameplayHud != null && gameplayHud.Health == 0;
        foreach (var peer in peers.Values) anyoneDown |= peer.Health == 0;
        if (!anyoneDown) return;
        revivalWave = waveDirector.CurrentWave;
        reviveAt = Time.unscaledTime + 0.72f;
    }

    private void TryReviveTeam()
    {
        if (!RevivalPending || Time.unscaledTime < reviveAt) return;
        reviveAt = float.PositiveInfinity;
        if (!HasLivingTeam) return;
        if (gameplayHud != null && gameplayHud.Health == 0)
        {
            if (RunUpgradeController.LocalState != null)
                RunUpgradeController.LocalState.Runtime.LastHealedWave = revivalWave;
            gameplayHud.SetHealth(RevivalHealth(gameplayHud.MaxHealth));
        }
        foreach (var peer in peers.Values)
        {
            if (peer.Health > 0) continue;
            int maximum = GameplayHud.StartingHealth + RunUpgradeController.HealthBonus(peer.Perks);
            peer.Health = RevivalHealth(maximum);
            peer.Perks.Runtime.Health = peer.Health;
            peer.Perks.Runtime.LastHealedWave = revivalWave;
            if (avatars.TryGetValue(peer.Id, out var avatar) && avatar.Object != null)
                PresentAvatarLife(avatar, true, true);
        }
        if (RunUpgradeController.LocalState != null && gameplayHud != null)
            RunUpgradeController.LocalState.Runtime.Health = gameplayHud.Health;
    }

    private static int RevivalHealth(int maximum) => Mathf.Max(1, Mathf.CeilToInt(maximum * 0.1f));

    internal void VoteForRetry()
    {
        if (InMatch && teamDefeated) retryVote = true;
    }

    private void TickTeamDefeat()
    {
        if (!started || gameplayHud == null || waveDirector == null)
            return;
        TryReviveTeam();
        if (!teamDefeated)
        {
            if (HasLivingTeam) return;
            teamDefeated = true;
            reviveAt = float.PositiveInfinity;
        }

        retryVotes = retryVote ? 1 : 0;
        foreach (var peer in peers.Values)
            if (peer.RetryVote) retryVotes++;
        if (retryVotes != Count)
        {
            retryAt = float.PositiveInfinity;
            return;
        }

        if (float.IsPositiveInfinity(retryAt))
            retryAt = Time.unscaledTime + 0.60f;
        else if (Time.unscaledTime >= retryAt)
        {
            runNumber++;
            var connections = new List<NetworkConnection>(peers.Keys);
            foreach (var connection in connections)
            {
                var old = peers[connection];
                peers[connection] = new Peer
                {
                    Id = old.Id, Appearance = old.Appearance, SupportsWardrobe = old.SupportsWardrobe,
                    Position = Spawn(old.Id)
                };
            }
            LoadRetryScene();
        }
    }

    private void LoadRetryScene()
    {
        ClearRunPresentation();
        SceneManager.sceneLoaded += OnGameLoaded;
        SceneManager.LoadScene(GameScene);
    }

    private void ClearRunPresentation()
    {
        teamDefeated = retryVote = false;
        retryVotes = 0;
        retryAt = float.PositiveInfinity;
        reviveAt = float.PositiveInfinity;
        revivalWave = 0;
        foreach (var avatar in avatars.Values)
        {
            avatar.Life?.Dispose();
            if (avatar.Object != null) Destroy(avatar.Object);
        }
        avatars.Clear();
        localBlock = null;
        localMovement = null;
        localMelee = null;
        gameplayHud = null;
        waveDirector = null;
        lungeMan = null;
        giant = null;
        ninja = null;
        healer = null;
        libraryTransition = null;
        lastEnemySnapshots.Clear();
        meleeSequence = lastDodge = 0;
        meleeYaw = 0f;
        meleeStrike = meleeImpactFlash = localSprintHit = lastSprintHit = 0;
        localMeleeSwingAudio = localMeleeHitAudio = lastLocalHitAudio = 0;
        lastLibraryHazard = libraryHazardAcknowledgement = 0;
        nextUpgradeBroadcast = 0f;
    }

    private static void PresentAvatarLife(Avatar avatar, bool alive, bool play)
    {
        if (avatar.Alive == alive) return;
        avatar.Alive = alive;
        avatar.WhiteFlash.Reset();
        PlayerMeleeCombo.ResetPose(avatar.Animator);
        avatar.Life?.SetAlive(alive, play);
    }
}
