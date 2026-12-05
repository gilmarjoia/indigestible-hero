// =============================================================================
// VERSÃO CORRIGIDA — Indigestible Hero (completion-pack)
// Copie este arquivo por cima de Assets/Scripts/GameManager.cs (faça backup
// do original antes, se quiser comparar depois).
//
// O que mudou em relação ao original:
//  1. OnPlayerDead() salva a partida em SaveManager.RecordRun() e informa
//     ao HUD se foi novo recorde (ShowGameOver com 3 argumentos).
//  2. RestartGame() destrói o singleton DontDestroyOnLoad com DestroyImmediate
//     ANTES de recarregar a cena. O Destroy() normal é adiado para o fim do
//     frame: a cena nova carregaria com o singleton antigo ainda vivo, o
//     Awake do GameManager novo se autodestruiria, e no fim do frame o
//     antigo também morreria — ou seja, o jogo ficaria sem GameManager.
//     Com DestroyImmediate o antigo some na hora e o novo assume limpo.
//     Além disso, o restart volta jogando direto (flag _autoStartAfterRestart).
//  3. StartGame() reseta Time.timeScale = 1 e zera as estatísticas da
//     partida (VariableManager.ResetRun), para uma morte anterior pausada
//     ou com timeScale alterado não vazar para a próxima partida.
//  4. PauseGame()/ResumeGame() atualizam o HUD (ShowPause/HidePause).
//  5. Novo: propriedade pública DistanceTravelled (leitura da distância).
//  6. Novo: Start() com auto-início após restart.
// Todo o resto (estados, biomas, limiares de fase, câmera) é igual ao original.
// =============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Central singleton that owns the game state machine and drives biome
/// phase transitions.
///
/// Phases (in order):
///   Esofago → Estomago → IntetinoDelgado → IntetinoGrosso → Loop
///
/// Each phase has a distance threshold after which the next phase begins.
/// </summary>
public class GameManager : MonoBehaviour
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static GameManager Instance { get; private set; }

    // ─── State ────────────────────────────────────────────────────────────────
    public enum GameState { Menu, Playing, Dead, Paused }
    public GameState CurrentState { get; private set; } = GameState.Menu;

    public enum BiomePhase { Esofago, Estomago, IntetinoDelgado, IntetinoGrosso }
    public BiomePhase CurrentPhase { get; private set; } = BiomePhase.Esofago;

    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("References")]
    [SerializeField] private Transform  playerTransform;
    [SerializeField] private Transform  cameraTransform;
    [SerializeField] private ChunkManager  chunkManager;
    [SerializeField] private VariableManager variableManager;
    [SerializeField] private HUDManager    hudManager;

    [Header("Camera Follow")]
    [SerializeField] private Vector3 cameraOffset    = new Vector3(0f, 3f, -7f);
    [SerializeField] private float   cameraSmoothing = 5f;

    [Header("Phase Distance Thresholds (meters)")]
    [SerializeField] private float[] phaseThresholds = { 150f, 350f, 600f, 900f };

    // ─── Events ───────────────────────────────────────────────────────────────
    public UnityEvent          OnGameStarted;
    public UnityEvent          OnPlayerDied;
    public UnityEvent<BiomePhase> OnPhaseChanged;

    // ─── Internal ─────────────────────────────────────────────────────────────
    private float _distanceTravelled;
    private int   _phaseIndex;

    // CORREÇÃO (2): restart volta jogando direto. A flag é estática porque
    // o GameManager atual é destruído antes do LoadScene e um novo é criado.
    private static bool _autoStartAfterRestart;

    // CORREÇÃO (5): leitura pública da distância (usada por save/HUD).
    public float DistanceTravelled => _distanceTravelled;

    // Public accessor used by PlayerController for forward movement speed
    public float PeristaticSpeed => variableManager != null
        ? variableManager.PeristaticSpeed
        : 5f;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // CORREÇÃO (6): após um RestartGame, a cena nova já abre jogando.
    private void Start()
    {
        if (_autoStartAfterRestart)
        {
            _autoStartAfterRestart = false;
            StartGame();
        }
    }

    private void Update()
    {
        if (CurrentState != GameState.Playing) return;

        TrackDistance();
        CheckPhaseTransition();
        SmoothCameraFollow();
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    public void StartGame()
    {
        if (CurrentState == GameState.Playing) return;

        // CORREÇÃO (3): nada de uma partida anterior vaza para a próxima.
        Time.timeScale = 1f;

        CurrentState    = GameState.Playing;
        CurrentPhase    = BiomePhase.Esofago;
        _distanceTravelled = 0f;
        _phaseIndex     = 0;

        variableManager?.ResetRun();
        variableManager?.StartTracking();
        chunkManager?.StartSpawning(CurrentPhase);
        hudManager?.HidePause();
        hudManager?.ShowHUD();

        OnGameStarted?.Invoke();
        Debug.Log("[GameManager] Game started.");
    }

    public void PauseGame()
    {
        if (CurrentState != GameState.Playing) return;
        CurrentState   = GameState.Paused;
        Time.timeScale = 0f;
        // CORREÇÃO (4): mostra a tela de pausa.
        hudManager?.ShowPause();
    }

    public void ResumeGame()
    {
        if (CurrentState != GameState.Paused) return;
        CurrentState   = GameState.Playing;
        Time.timeScale = 1f;
        // CORREÇÃO (4): esconde a tela de pausa.
        hudManager?.HidePause();
    }

    /// <summary>Called by ComicDeathHandler after death animation finishes.</summary>
    public void OnPlayerDead()
    {
        if (CurrentState == GameState.Dead) return;

        CurrentState = GameState.Dead;
        variableManager?.StopTracking();
        variableManager?.LogStats();

        // CORREÇÃO (1): salva a partida e descobre se foi novo recorde.
        int coins = variableManager?.TotalCoinsCollected ?? 0;
        bool newRecord = SaveManager.RecordRun(_distanceTravelled, coins);
        hudManager?.ShowGameOver(_distanceTravelled, coins, newRecord);
        OnPlayerDied?.Invoke();

        Debug.Log($"[GameManager] Player died at {_distanceTravelled:F1}m. New record: {newRecord}");
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;

        // CORREÇÃO (2): destrói o singleton DontDestroyOnLoad AGORA, antes
        // de recarregar. Se usássemos Destroy() (adiado), o GameManager da
        // cena nova veria Instance != null no Awake e se autodestruiria, e
        // as referências do antigo (player, chunks, HUD destruídos com a
        // cena) ficariam penduradas. Com DestroyImmediate o novo assume limpo.
        if (Instance != null)
        {
            GameObject old = Instance.gameObject;
            Instance = null;
            DestroyImmediate(old);
        }

        _autoStartAfterRestart = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // ─── Distance & Phase ─────────────────────────────────────────────────────
    private void TrackDistance()
    {
        _distanceTravelled += PeristaticSpeed * Time.deltaTime;
        hudManager?.UpdateDistance(_distanceTravelled);
    }

    private void CheckPhaseTransition()
    {
        if (_phaseIndex >= phaseThresholds.Length) return; // All phases visited

        if (_distanceTravelled >= phaseThresholds[_phaseIndex])
        {
            _phaseIndex++;
            BiomePhase next = (BiomePhase)Mathf.Min(_phaseIndex, (int)BiomePhase.IntetinoGrosso);
            ChangePhase(next);
        }
    }

    private void ChangePhase(BiomePhase newPhase)
    {
        if (CurrentPhase == newPhase) return;

        Debug.Log($"[GameManager] Phase: {CurrentPhase} → {newPhase}");
        CurrentPhase = newPhase;
        chunkManager?.ChangePhase(newPhase);
        hudManager?.ShowPhaseLabel(newPhase.ToString());
        OnPhaseChanged?.Invoke(newPhase);
    }

    // ─── Camera ───────────────────────────────────────────────────────────────
    private void SmoothCameraFollow()
    {
        if (playerTransform == null || cameraTransform == null) return;

        Vector3 target = playerTransform.position + cameraOffset;
        cameraTransform.position = Vector3.Lerp(
            cameraTransform.position, target, cameraSmoothing * Time.deltaTime);

        cameraTransform.LookAt(playerTransform.position);
    }
}
