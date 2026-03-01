using UnityEngine;

/// <summary>
/// Singleton that tracks gameplay statistics and drives the Dynamic Difficulty
/// Adjustment (DDA) algorithm.
///
/// Every <see cref="DdaIntervalSeconds"/> seconds, the performance score is
/// recalculated and the difficulty tier (1–5) is updated, which the
/// ChunkManager reads to filter chunk complexity.
/// </summary>
public class VariableManager : MonoBehaviour
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static VariableManager Instance { get; private set; }

    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("DDA Settings")]
    [SerializeField] private float ddaIntervalSeconds    = 10f;
    [SerializeField] private float speedIncreasePerTier  = 0.5f;   // m/s added per difficulty tick
    [SerializeField] private float baseSpeed             = 5f;
    [SerializeField] private float maxSpeed              = 18f;

    [Header("Performance Weights")]
    [SerializeField] private float coinWeight    = 1.5f;
    [SerializeField] private float dodgeWeight   = 1.0f;
    [SerializeField] private float missedPenalty = 1.0f;

    [Header("Tier Thresholds (ascending)")]
    [SerializeField] private float[] tierThresholds = { 0f, 3f, 7f, 12f, 20f };

    // ─── Public Read State ────────────────────────────────────────────────────
    public int   CurrentDifficultyTier  { get; private set; } = 1;
    public float PeristaticSpeed        { get; private set; }
    public float TimeSurvived           { get; private set; }
    public float LastPerformanceScore   { get; private set; }

    // ─── Private Interval Accumulators ────────────────────────────────────────
    private int   _coinsCollectedInterval;
    private int   _coinsMissedInterval;
    private int   _successfulDodgesInterval;

    // ─── Lifetime Stats ───────────────────────────────────────────────────────
    public int TotalCoinsCollected { get; private set; }
    public int TotalCoinsMissed    { get; private set; }
    public int TotalDodges         { get; private set; }
    public int TotalCollisions     { get; private set; }

    private float _ddaTimer;
    private bool  _active;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        PeristaticSpeed = baseSpeed;
    }

    // Editor accessor for the interval (used by ChunkManager)
    public float DdaIntervalSeconds => ddaIntervalSeconds;

    public void StartTracking() => _active = true;
    public void StopTracking()  => _active = false;

    private void Update()
    {
        if (!_active) return;

        TimeSurvived += Time.deltaTime;
        _ddaTimer    += Time.deltaTime;

        if (_ddaTimer >= ddaIntervalSeconds)
        {
            _ddaTimer = 0f;
            EvaluatePerformance();
        }
    }

    // ─── Stat Registration (called externally) ────────────────────────────────
    public void RegisterCoin()
    {
        TotalCoinsCollected++;
        _coinsCollectedInterval++;
    }

    public void RegisterMissedCoin()
    {
        TotalCoinsMissed++;
        _coinsMissedInterval++;
    }

    public void RegisterDodge()
    {
        TotalDodges++;
        _successfulDodgesInterval++;
    }

    public void RegisterCollision()
    {
        TotalCollisions++;
    }

    // ─── DDA Core ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Performance = (coins * coinWeight + dodges * dodgeWeight) / (missedCoins + missedPenalty)
    /// Tier is determined by comparing the score against tierThresholds array.
    /// </summary>
    private void EvaluatePerformance()
    {
        float score = (_coinsCollectedInterval * coinWeight + _successfulDodgesInterval * dodgeWeight)
                      / (_coinsMissedInterval + missedPenalty);

        LastPerformanceScore = score;

        int newTier = 1;
        for (int i = tierThresholds.Length - 1; i >= 0; i--)
        {
            if (score >= tierThresholds[i])
            {
                newTier = i + 1;
                break;
            }
        }

        newTier = Mathf.Clamp(newTier, 1, 5);

        if (newTier != CurrentDifficultyTier)
        {
            Debug.Log($"[DDA] Tier changed: {CurrentDifficultyTier} → {newTier}  (score={score:F2})");
            CurrentDifficultyTier = newTier;
        }
        else
        {
            Debug.Log($"[DDA] Tier stable: {CurrentDifficultyTier}  (score={score:F2})");
        }

        // Ramp speed
        float targetSpeed = Mathf.Clamp(baseSpeed + (CurrentDifficultyTier - 1) * speedIncreasePerTier, baseSpeed, maxSpeed);
        PeristaticSpeed   = targetSpeed;

        // Reset interval accumulators
        _coinsCollectedInterval  = 0;
        _coinsMissedInterval     = 0;
        _successfulDodgesInterval = 0;
    }

    // ─── Debug / Inspector Helper ─────────────────────────────────────────────
    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    public void LogStats()
    {
        Debug.Log($"[VariableManager] Tier={CurrentDifficultyTier}, Speed={PeristaticSpeed:F1}, " +
                  $"Coins={TotalCoinsCollected}, Missed={TotalCoinsMissed}, " +
                  $"Dodges={TotalDodges}, Collisions={TotalCollisions}, Time={TimeSurvived:F1}s");
    }
}
