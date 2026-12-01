using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MenuAudio : MonoBehaviour
{
    private const string VolumeKey = "Purgatory.Audio.Volume";
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const float MusicVolume = 0.20f;
    private const float AmbienceVolume = 0.15f;
    private const float BossMusicVolume = 0.26f;

    private static MenuAudio instance;
    private readonly System.Random variation = new System.Random();
    private AudioSource clicks, music, ambience, bossMusic, bossVictory;
    private readonly HashSet<GiantKing> activeBosses = new HashSet<GiantKing>();
    private AudioClip[] clickClips;
    private int lastClick = -1;
    private bool inMenu, inArena, runDefeated;

    internal static void SetRunDefeated(bool defeated)
    {
        if (instance != null) instance.runDefeated = defeated;
    }

    internal static float MasterVolume
    {
        get => AudioListener.volume;
        set
        {
            AudioListener.volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
            PlayerPrefs.Save();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        if (instance != null)
            return;
        var root = new GameObject("Menu Audio");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<MenuAudio>();
    }

    private void Awake()
    {
        clicks = CreateSource(false, 32);
        clicks.volume = 0.25f;
        clickClips = Resources.LoadAll<AudioClip>("GameAudio/UI");
        music = CreateSource(true, 120);
        ambience = CreateSource(true, 134);
        bossMusic = CreateSource(true, 110);
        bossVictory = CreateSource(false, 36);
        bossVictory.volume = 0.44f;
        SceneManager.sceneLoaded += BindScene;
        SceneManager.activeSceneChanged += FollowActiveScene;
    }

    private AudioSource CreateSource(bool loop, int priority)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = loop;
        source.volume = 0f;
        source.priority = priority;
        return source;
    }

    private void BindScene(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) runDefeated = false;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                BindClick(button);

        if (mode == LoadSceneMode.Single || scene == SceneManager.GetActiveScene())
            SetSoundscape(scene);
    }

    private void FollowActiveScene(Scene previous, Scene current) => SetSoundscape(current);

    private void SetSoundscape(Scene scene)
    {
        inMenu = scene.path == MenuScene;
        inArena = scene.path == CoopSession.GameScene;
        if (!inArena)
        {
            activeBosses.Clear();
            bossVictory.Stop();
        }
        if (inMenu && music.clip == null)
            music.clip = Resources.Load<AudioClip>("GameAudio/QuietVigil");
        if (inArena && ambience.clip == null)
            ambience.clip = Resources.Load<AudioClip>("GameAudio/ArenaAmbience");
    }

    internal static void BeginBossFight(GiantKing boss)
    {
        if (instance == null || !instance.inArena) return;
        if (instance.bossMusic.clip == null)
            instance.bossMusic.clip = Resources.Load<AudioClip>("GameAudio/GiantKingFight");
        instance.bossVictory.Stop();
        instance.activeBosses.Add(boss);
    }

    internal static void EndBossFight(GiantKing boss, bool defeated)
    {
        if (instance == null || !instance.activeBosses.Remove(boss) ||
            instance.activeBosses.Count != 0 || !defeated) return;

        instance.bossMusic.Stop();
        instance.bossMusic.volume = 0f;
        if (instance.bossVictory.clip == null)
            instance.bossVictory.clip = Resources.Load<AudioClip>("GameAudio/GiantKingVictory");
        if (instance.bossVictory.clip != null)
            instance.bossVictory.Play();
    }

    internal static bool PlayingBossFinale => instance != null &&
        (instance.activeBosses.Count > 0 || instance.bossVictory.isPlaying);

    internal static void BindClick(Button button)
    {
        button.onClick.RemoveListener(PlayBoundClick);
        button.onClick.AddListener(PlayBoundClick);
    }

    private static void PlayBoundClick()
    {
        if (instance != null)
            instance.PlayClick();
    }

    public void PlayClick()
    {
        if (clickClips.Length == 0)
            return;

        int choices = lastClick < 0 || clickClips.Length == 1 ? clickClips.Length : clickClips.Length - 1;
        int index = variation.Next(choices);
        if (clickClips.Length > 1 && lastClick >= 0 && index >= lastClick)
            index++;
        lastClick = index;
        clicks.PlayOneShot(clickClips[index]);
    }

    private void Update()
    {
        FadeLoop(music, inMenu ? MusicVolume : 0f, 0.17f);
        bool fighting = inArena && activeBosses.Count > 0;
        FadeLoop(bossMusic, fighting && !runDefeated ? BossMusicVolume : 0f, 0.50f);
        FadeLoop(ambience, inArena && !runDefeated ? (fighting ? 0.06f : AmbienceVolume) : 0f, 0.35f);
    }

    private static void FadeLoop(AudioSource source, float target, float speed)
    {
        if (target > 0f && source.clip != null && !source.isPlaying)
            source.Play();
        source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * speed);
        if (target == 0f && source.volume == 0f && source.isPlaying)
            source.Stop();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= BindScene;
        SceneManager.activeSceneChanged -= FollowActiveScene;
        if (instance == this)
            instance = null;
    }
}
