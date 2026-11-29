using UnityEngine;

[DefaultExecutionOrder(-300)]
[DisallowMultipleComponent]
[AddComponentMenu("Purgatory/Testing/Game Cheats")]
public sealed class GameCheats : MonoBehaviour
{
    private static GameCheats active;
    [Header("Map")]
    [SerializeField, Tooltip("Editor / Development only. Enable before Play to start in the second map (library). Solo or host only.")]
    private bool startInSecondMapForTesting;
    [Header("Upgrades")]
    [SerializeField, Tooltip("Browse all upgrades without granting buffs. Pauses solo while open.")]
    private bool showAllUpgradesForTesting;
    [Header("Current wave")]
    [SerializeField, Tooltip("Play Mode: defeat ONLY the current wave, including pending spawns. Resets after use. Solo or host only.")]
    private bool defeatCurrentWaveForTesting;

    private static bool Available=>Application.isPlaying && (Application.isEditor || Debug.isDebugBuild)
        && active!=null && active.isActiveAndEnabled;
    internal static bool StartInSecondMap=>Available && active.startInSecondMapForTesting;
    internal static bool PreviewAllUpgrades=>Available && active.showAllUpgradesForTesting;

    private void OnEnable()=>active=this;
    private void OnDisable(){if(active==this)active=null;defeatCurrentWaveForTesting=false;}
    private void Update()
    {
        if(!defeatCurrentWaveForTesting)return;
        defeatCurrentWaveForTesting=false;
        DefeatCurrentWave();
    }
    [ContextMenu("Defeat current wave (Play Mode)")]
    public void DefeatCurrentWave()
    {
        if(!Available)return;
        var waves=GetComponent<WaveDirector>();
        if(waves==null)waves=FindAnyObjectByType<WaveDirector>();
        waves?.DefeatCurrentWaveForTesting();
    }
    [ContextMenu("Preview library (Play Mode)")]
    public void PreviewLibrary()
    {
        if(!Available)return;
        var session=FindAnyObjectByType<CoopSession>();
        if(session!=null && session.InMatch && !session.IsHost)return;
        FindAnyObjectByType<LibraryStageTransition>()?.BeginTransition();
    }
}
