using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

internal sealed class PlayerRunPresentation
{
    private enum View { Hidden, Spectating, SoloDefeat, TeamDefeat }
    private readonly GameplayHud hud;
    private readonly WasdBlockMovement player;
    private readonly CoopSession session;
    private readonly Camera camera;
    private readonly Vector3 cameraRest;
    private readonly PlayerLifeVfx life;
    private readonly PlayerRunOverlay overlay;
    private readonly Volume grayscale;
    private readonly VolumeProfile profile;
    private View current;
    private byte watching;
    private bool spectatingCamera;
    private Vector3 cameraPosition;

    internal PlayerRunPresentation(GameplayHud hud, WasdBlockMovement player, CoopSession session, Camera camera)
    {
        this.hud = hud;
        this.player = player;
        this.session = session;
        this.camera = camera;
        if (camera != null) cameraRest = camera.transform.localPosition;
        Transform visual = player != null ? player.transform.Find("Player_Character") : null;
        if (visual != null && player.WindMaterial != null)
            life = new PlayerLifeVfx(player.transform, visual, player.WindMaterial);

        overlay = new PlayerRunOverlay(hud.gameObject.scene, RetryRun,
            () => SceneManager.LoadScene("Assets/Scenes/MainMenu.unity"), () => Cycle(-1), () => Cycle(1));

        var volumeObject = new GameObject("Defeat grayscale");
        volumeObject.transform.SetParent(hud.transform, false);
        grayscale = volumeObject.AddComponent<Volume>();
        grayscale.isGlobal = true;
        grayscale.priority = 1000f;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.Add<ColorAdjustments>().saturation.Override(-100f);
        grayscale.sharedProfile = profile;
        grayscale.weight = 0f;
    }

    private void RetryRun()
    {
        if (session != null && session.InMatch) session.VoteForRetry();
        else SceneManager.LoadScene(CoopSession.GameScene);
    }

    internal void OnHealthChanged(int before, int health)
    {
        if ((before > 0) == (health > 0)) return;
        player?.SetDefeated(true);
        life?.SetAlive(health > 0);
        if (health > 0 && life == null) player?.SetDefeated(false);
    }

    internal void Tick(int health)
    {
        life?.Advance();
        if (health > 0 && life?.Reforming != true) player?.SetDefeated(false);
        bool online = session != null && session.InMatch;
        View desired = health > 0 ? View.Hidden : !online ? View.SoloDefeat :
            session.TeamDefeated ? View.TeamDefeat : View.Spectating;

        if (current != desired)
        {
            current = desired;
            bool gameOver = current == View.SoloDefeat || current == View.TeamDefeat;
            MenuAudio.SetRunDefeated(gameOver);
            grayscale.weight = gameOver ? 1f : 0f;
            if (gameOver)
            {
                CombatAudio.PlayerDefeat();
                Cursor.visible = true;
                overlay.ShowDefeat(current == View.TeamDefeat, hud.CurrentWave, hud.TotalWaves);
            }
            else if (current == View.Spectating) overlay.ShowSpectator();
            else overlay.Hide();
        }

        if (current == View.SoloDefeat || current == View.TeamDefeat) overlay.UpdateDefeat();
        if (current == View.TeamDefeat)
            overlay.UpdateVotes(session.RetryVotes, session.Count, session.HasRetryVote);

        if (current == View.Spectating && FollowSpectator()) return;
        if (spectatingCamera && camera != null) camera.transform.localPosition = cameraRest;
        spectatingCamera = false;
        if (current == View.Hidden) watching = 0;
    }

    private bool FollowSpectator()
    {
        if (!session.TryGetSpectatorTarget(watching, out _)) Cycle(1);
        var keys = Keyboard.current;
        if (keys?.leftArrowKey.wasPressedThisFrame == true) Cycle(-1);
        if (keys?.rightArrowKey.wasPressedThisFrame == true) Cycle(1);
        bool hasTarget = session.TryGetSpectatorTarget(watching, out var target);
        overlay.UpdateSpectator(hasTarget ? watching : (byte)0, session.LivingSpectatorTargets > 1);
        if (!hasTarget) return false;

        if (camera != null)
        {
            Vector3 offset = camera.transform.parent != null
                ? camera.transform.parent.TransformVector(cameraRest) :
                cameraRest - (player != null ? player.transform.position : Vector3.zero);
            Vector3 goal = target.position + offset;
            if (!spectatingCamera) cameraPosition = camera.transform.position;
            cameraPosition = Vector3.Lerp(cameraPosition, goal, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            camera.transform.position = cameraPosition;
            spectatingCamera = true;
        }
        return true;
    }

    private void Cycle(int direction)
    {
        if (session != null) watching = session.NextSpectator(watching, direction);
    }

    internal void Dispose()
    {
        life?.Dispose();
        overlay.Dispose();
        if (grayscale != null) Object.Destroy(grayscale.gameObject);
        if (profile != null) Object.Destroy(profile);
    }
}
