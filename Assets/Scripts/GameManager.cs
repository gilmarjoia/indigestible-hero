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

        CurrentState    = GameState.Playing;
        CurrentPhase    = BiomePhase.Esofago;
        _distanceTravelled = 0f;
        _phaseIndex     = 0;

        variableManager?.StartTracking();
        chunkManager?.StartSpawning(CurrentPhase);
        hudManager?.ShowHUD();

        OnGameStarted?.Invoke();
        Debug.Log("[GameManager] Game started.");
    }

    public void PauseGame()
    {
        if (CurrentState != GameState.Playing) return;
        CurrentState   = GameState.Paused;
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        if (CurrentState != GameState.Paused) return;
        CurrentState   = GameState.Playing;
        Time.timeScale = 1f;
    }

    /// <summary>Called by ComicDeathHandler after death animation finishes.</summary>
    public void OnPlayerDead()
    {
        if (CurrentState == GameState.Dead) return;

        CurrentState = GameState.Dead;
        variableManager?.StopTracking();
        variableManager?.LogStats();
        hudManager?.ShowGameOver(_distanceTravelled, variableManager?.TotalCoinsCollected ?? 0);
        OnPlayerDied?.Invoke();

        Debug.Log($"[GameManager] Player died at {_distanceTravelled:F1}m.");
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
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
