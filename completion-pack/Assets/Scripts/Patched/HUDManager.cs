// =============================================================================
// VERSÃO CORRIGIDA — Indigestible Hero (completion-pack)
// Copie este arquivo por cima de Assets/Scripts/HUDManager.cs (faça backup
// do original antes, se quiser comparar depois).
//
// O que mudou em relação ao original:
//  1. MENU PRINCIPAL: novos campos opcionais menuRoot e bestLabel, e o
//     método ShowMenu(), que esconde HUD/game over/pausa e mostra o menu
//     com o recorde salvo (SaveManager.BestDistance).
//  2. PAUSA: novos campos opcionais pauseRoot, pauseButton e resumeButton,
//     e os métodos ShowPause()/HidePause(). O botão de pausa é ligado no
//     Awake (pausa o jogo) e o de continuar também (retoma o jogo).
//     GameManager.PauseGame()/ResumeGame() chamam estes métodos.
//  3. GAME OVER COM RECORDE: novo overload ShowGameOver(distance, coins,
//     isNewRecord). A versão antiga ShowGameOver(distance, coins) continua
//     existindo e chama a nova com isNewRecord = false (compatibilidade).
//     A tela passa a mostrar o recorde (gameOverBestLabel) e um texto
//     "🎉 Novo recorde!" (newRecordLabel) quando aplicável.
//  4. ShowHUD() agora também esconde menu, pausa e o selo de recorde.
// Todos os campos novos são opcionais (null checks em tudo): se a cena
// antiga não tiver menu/pausa ligados, o HUD continua funcionando como
// antes, só sem esses recursos.
// =============================================================================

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

    // CORREÇÃO (3): recorde no game over (opcionais).
    [Header("Game Over - Recorde (opcional)")]
    [SerializeField] private TextMeshProUGUI gameOverBestLabel;
    [SerializeField] private TextMeshProUGUI newRecordLabel;

    // CORREÇÃO (1): menu principal (opcionais).
    [Header("Menu Principal (opcional)")]
    [SerializeField] private GameObject      menuRoot;
    [SerializeField] private TextMeshProUGUI bestLabel;

    // CORREÇÃO (2): pausa (opcionais).
    [Header("Pausa (opcional)")]
    [SerializeField] private GameObject      pauseRoot;
    [SerializeField] private Button          pauseButton;
    [SerializeField] private Button          resumeButton;

    [Header("Phase Label")]
    [SerializeField] private float phaseLabelDuration    = 2.5f;
    [SerializeField] private float comicLabelDuration    = 3.0f;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        restartButton?.onClick.AddListener(() => GameManager.Instance?.RestartGame());

        // CORREÇÃO (2): botões de pausa ligados aqui (listeners de runtime
        // não são serializados, então o Awake garante que existam sempre).
        pauseButton?.onClick.AddListener(() => GameManager.Instance?.PauseGame());
        resumeButton?.onClick.AddListener(() => GameManager.Instance?.ResumeGame());

        gameOverRoot?.SetActive(false);
        pauseRoot?.SetActive(false);
        newRecordLabel?.gameObject.SetActive(false);
        comicDeathLabel?.gameObject.SetActive(false);
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    public void ShowHUD()
    {
        hudRoot?.SetActive(true);
        gameOverRoot?.SetActive(false);
        // CORREÇÃO (4): entrar no jogo esconde menu, pausa e selo de recorde.
        menuRoot?.SetActive(false);
        pauseRoot?.SetActive(false);
        newRecordLabel?.gameObject.SetActive(false);
        UpdateCoins(0);
        UpdateDistance(0f);
    }

    /// <summary>
    /// CORREÇÃO (1): mostra o menu principal e esconde todo o resto.
    /// Atualiza o recorde com o valor salvo.
    /// </summary>
    public void ShowMenu()
    {
        hudRoot?.SetActive(false);
        gameOverRoot?.SetActive(false);
        pauseRoot?.SetActive(false);
        newRecordLabel?.gameObject.SetActive(false);

        if (bestLabel != null)
            bestLabel.text = $"Recorde: {SaveManager.BestDistance:F0}m";

        menuRoot?.SetActive(true);
    }

    /// <summary>CORREÇÃO (2): mostra a tela de pausa (o jogo já está pausado).</summary>
    public void ShowPause()
    {
        pauseRoot?.SetActive(true);
    }

    /// <summary>CORREÇÃO (2): esconde a tela de pausa.</summary>
    public void HidePause()
    {
        pauseRoot?.SetActive(false);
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

    /// <summary>
    /// Versão antiga, mantida por compatibilidade: chama a nova com
    /// isNewRecord = false. Quem chama com recorde é o GameManager
    /// corrigido, que já salvou a partida no SaveManager antes.
    /// </summary>
    public void ShowGameOver(float distance, int coins)
    {
        ShowGameOver(distance, coins, false);
    }

    /// <summary>
    /// CORREÇÃO (3): game over com recorde. O recorde exibido já é o
    /// atualizado, porque GameManager.OnPlayerDead() salva a partida
    /// antes de chamar este método.
    /// </summary>
    public void ShowGameOver(float distance, int coins, bool isNewRecord)
    {
        hudRoot?.SetActive(false);
        pauseRoot?.SetActive(false);
        gameOverRoot?.SetActive(true);

        if (gameOverDistanceLabel != null)
            gameOverDistanceLabel.text = $"Você viajou {distance:F0}m pelo trato digestório!";

        if (gameOverCoinsLabel != null)
            gameOverCoinsLabel.text = $"Milhos coletados: {coins}";

        if (gameOverBestLabel != null)
            gameOverBestLabel.text = $"Recorde: {SaveManager.BestDistance:F0}m";

        if (newRecordLabel != null)
            newRecordLabel.gameObject.SetActive(isNewRecord);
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
