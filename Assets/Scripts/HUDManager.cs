using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages the in-game HUD and screens (Game Over, Phase Label).
/// Uses TextMeshPro for crisp cel-shaded-friendly typography.
/// </summary>
public class HUDManager : MonoBehaviour
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static HUDManager Instance { get; private set; }

    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("HUD Elements")]
    [SerializeField] private TextMeshProUGUI distanceLabel;
    [SerializeField] private TextMeshProUGUI coinLabel;
    [SerializeField] private TextMeshProUGUI phaseLabel;
    [SerializeField] private TextMeshProUGUI comicDeathLabel;
    [SerializeField] private GameObject      hudRoot;

    [Header("Game Over Screen")]
    [SerializeField] private GameObject      gameOverRoot;
    [SerializeField] private TextMeshProUGUI gameOverDistanceLabel;
    [SerializeField] private TextMeshProUGUI gameOverCoinsLabel;
    [SerializeField] private Button          restartButton;

    [Header("Phase Label")]
    [SerializeField] private float phaseLabelDuration    = 2.5f;
    [SerializeField] private float comicLabelDuration    = 3.0f;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        restartButton?.onClick.AddListener(() => GameManager.Instance?.RestartGame());
        gameOverRoot?.SetActive(false);
        comicDeathLabel?.gameObject.SetActive(false);
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    public void ShowHUD()
    {
        hudRoot?.SetActive(true);
        gameOverRoot?.SetActive(false);
        UpdateCoins(0);
        UpdateDistance(0f);
    }

    public void UpdateDistance(float meters)
    {
        if (distanceLabel != null)
            distanceLabel.text = $"{meters:F0}m";
    }

    public void UpdateCoins(int count)
    {
        if (coinLabel != null)
            coinLabel.text = $"🌽 {count}";
    }

    public void ShowPhaseLabel(string phaseName)
    {
        StartCoroutine(FlashLabel(phaseLabel, FormatPhaseName(phaseName), phaseLabelDuration));
    }

    public void ShowComicDeathLabel(string quip)
    {
        StartCoroutine(FlashLabel(comicDeathLabel, quip, comicLabelDuration));
    }

    public void ShowGameOver(float distance, int coins)
    {
        hudRoot?.SetActive(false);
        gameOverRoot?.SetActive(true);

        if (gameOverDistanceLabel != null)
            gameOverDistanceLabel.text = $"Você viajou {distance:F0}m pelo trato digestório!";

        if (gameOverCoinsLabel != null)
            gameOverCoinsLabel.text = $"Milhos coletados: {coins}";
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    private IEnumerator FlashLabel(TextMeshProUGUI label, string text, float duration)
    {
        if (label == null) yield break;

        label.gameObject.SetActive(true);
        label.text = text;

        // Fade in
        for (float t = 0; t < 0.3f; t += Time.deltaTime)
        {
            label.alpha = t / 0.3f;
            yield return null;
        }
        label.alpha = 1f;

        yield return new WaitForSeconds(duration);

        // Fade out
        for (float t = 0; t < 0.5f; t += Time.deltaTime)
        {
            label.alpha = 1f - (t / 0.5f);
            yield return null;
        }

        label.gameObject.SetActive(false);
    }

    private string FormatPhaseName(string raw) => raw switch
    {
        "Esofago"          => "🫁 ESÔFAGO",
        "Estomago"         => "💧 ESTÔMAGO",
        "IntetinoDelgado"  => "🌿 INTESTINO DELGADO",
        "IntetinoGrosso"   => "💨 INTESTINO GROSSO",
        _                  => raw.ToUpper()
    };
}
