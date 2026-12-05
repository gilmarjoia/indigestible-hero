// =============================================================================
// VERSÃO CORRIGIDA — Indigestible Hero (completion-pack)
// Copie este arquivo por cima de Assets/Scripts/VariableManager.cs (faça
// backup do original antes, se quiser comparar depois).
//
// O que mudou em relação ao original:
//  1. BUG DA VELOCIDADE: o aumento era 0,5 m/s por tier, então a velocidade
//     máxima real era 5 + 4*0,5 = 7 m/s — o teto de 18 m/s do README era
//     inalcançável. Agora o passo padrão é 3,25 m/s (5 + 4*3,25 = 18) e,
//     com autoComputeSpeedStep = true (padrão), o passo é calculado a
//     partir de baseSpeed e maxSpeed: (maxSpeed - baseSpeed) / (tiers - 1).
//     O cálculo fica exposto em SpeedForTier(tier), usado pelo DDA.
//  2. Novo: ResetRun(), que zera estatísticas, tier, velocidade e
//     acumuladores no início de cada partida. Chamado por
//     GameManager.StartGame(). Antes, os totais de uma partida vazavam
//     para a próxima.
//  3. A fórmula do performanceScore não mudou:
//     (coins * 1,5 + dodges * 1,0) / (missedCoins + 1,0), avaliada a
//     cada 10 segundos.
// Todo o resto é igual ao original.
// =============================================================================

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
    // CORREÇÃO (1): 3,25 m/s por tier → tier 5 chega a 5 + 4*3,25 = 18 m/s.
    [SerializeField] private float speedIncreasePerTier  = 3.25f;
    [SerializeField] private float baseSpeed             = 5f;
    [SerializeField] private float maxSpeed              = 18f;
    // CORREÇÃO (1): quando true, o passo é recalculado em Awake a partir de
    // baseSpeed/maxSpeed e do número de tiers, então mudar maxSpeed no
    // Inspector continua funcionando sem precisar ajustar o passo à mão.
    [SerializeField] private bool autoComputeSpeedStep   = true;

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

        // CORREÇÃO (1): garante que o tier máximo alcance maxSpeed.
        // 5 tiers → 4 intervalos: (18 - 5) / 4 = 3,25 m/s por tier.
        if (autoComputeSpeedStep && tierThresholds != null && tierThresholds.Length > 1)
            speedIncreasePerTier = (maxSpeed - baseSpeed) / (tierThresholds.Length - 1);

        PeristaticSpeed = baseSpeed;
    }

    // Editor accessor for the interval (used by ChunkManager)
    public float DdaIntervalSeconds => ddaIntervalSeconds;

    public void StartTracking() => _active = true;
    public void StopTracking()  => _active = false;

    /// <summary>
    /// CORREÇÃO (2): zera tudo o que é "da partida" para a próxima começar
    /// limpa. Chamado por GameManager.StartGame() antes de StartTracking().
    /// </summary>
    public void ResetRun()
    {
        TotalCoinsCollected = 0;
        TotalCoinsMissed = 0;
        TotalDodges = 0;
        TotalCollisions = 0;
        TimeSurvived = 0f;
        LastPerformanceScore = 0f;
        CurrentDifficultyTier = 1;
        PeristaticSpeed = baseSpeed;

        _coinsCollectedInterval = 0;
        _coinsMissedInterval = 0;
        _successfulDodgesInterval = 0;
        _ddaTimer = 0f;
        _active = false;
    }

    /// <summary>
    /// CORREÇÃO (1): velocidade de um tier, sempre dentro de [baseSpeed, maxSpeed].
    /// Ex.: tier 1 → 5 m/s; tier 5 → 18 m/s (com os valores padrão).
    /// </summary>
    public float SpeedForTier(int tier)
    {
        int clampedTier = Mathf.Clamp(tier, 1, tierThresholds != null ? tierThresholds.Length : 5);
        return Mathf.Clamp(baseSpeed + (clampedTier - 1) * speedIncreasePerTier, baseSpeed, maxSpeed);
    }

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

        // CORREÇÃO (1): a rampa agora usa SpeedForTier e alcança o teto.
        PeristaticSpeed = SpeedForTier(CurrentDifficultyTier);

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
