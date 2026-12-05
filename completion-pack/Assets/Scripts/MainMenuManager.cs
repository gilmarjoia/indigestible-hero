using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu principal do Indigestible Hero.
///
/// Responsabilidades:
///   - Mostrar o menu quando o jogo abre (o GameManager começa em Menu).
///   - Exibir o recorde (melhor distância) e o total de moedas acumuladas.
///   - Botão Jogar: esconde o menu e chama GameManager.Instance.StartGame().
///   - Botão "Apagar progresso": zera o save via SaveManager.ResetAll().
///
/// Este script NÃO depende do HUDManager, de propósito: assim ele compila
/// mesmo antes de os scripts da pasta Patched substituírem os originais.
/// Ele só mexe no próprio menuRoot; o HUD é ligado pelo GameManager ao
/// começar a partida (HUDManager.ShowHUD).
///
/// Montagem (feita pelo SceneBuilder, ou à mão):
///   - Anexar este componente ao GameObject do menu (ex.: "Menu Root").
///   - Ligar menuRoot, playButton, bestLabel, totalCoinsLabel e resetButton.
///   - Os botões são ligados no Awake; não é preciso ligar eventos no
///     Inspector (listeners de runtime adicionados por código não são
///     serializados, por isso o Awake faz isso toda vez que a cena abre).
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("Referências do menu")]
    [SerializeField] private GameObject menuRoot;
    [SerializeField] private Button playButton;
    [SerializeField] private TextMeshProUGUI bestLabel;
    [SerializeField] private TextMeshProUGUI totalCoinsLabel;

    [Header("Opcional")]
    [SerializeField] private Button resetButton;

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        // Se ninguém ligou o menuRoot, o próprio GameObject é o menu.
        if (menuRoot == null)
            menuRoot = gameObject;

        // Liga os botões aqui (e não no Inspector): listeners adicionados
        // por código em build de cena não são salvos; o Awake garante que
        // eles existam em toda abertura da cena.
        playButton?.onClick.AddListener(Play);
        resetButton?.onClick.AddListener(ResetProgress);
    }

    private void Start()
    {
        // Garante que o jogo não comece pausado por causa de uma partida anterior.
        Time.timeScale = 1f;
        RefreshLabels();

        // Se o GameManager já está jogando (ex.: auto-início após um
        // RestartGame), não mostra o menu por cima do jogo. A ordem de
        // execução dos Start() não é garantida, então os dois lados se
        // protegem: o GameManager esconde o menu ao começar, e o menu não
        // se mostra se o jogo já começou.
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Playing)
        {
            if (menuRoot != null)
                menuRoot.SetActive(false);
            return;
        }

        if (menuRoot != null)
            menuRoot.SetActive(true);
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    /// <summary>Chamado pelo botão Jogar. Começa a partida.</summary>
    public void Play()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("[MainMenu] GameManager.Instance é null. " +
                "Verifique se a cena tem o GameObject _GameManager com o componente GameManager.");
            return;
        }

        if (menuRoot != null)
            menuRoot.SetActive(false);

        GameManager.Instance.StartGame();
    }

    /// <summary>Atualiza os textos de recorde e moedas com os valores salvos.</summary>
    public void RefreshLabels()
    {
        if (bestLabel != null)
            bestLabel.text = $"Recorde: {SaveManager.BestDistance:F0}m";

        if (totalCoinsLabel != null)
            totalCoinsLabel.text = $"🌽 {SaveManager.TotalCoins} moedas";
    }

    /// <summary>
    /// Apaga todo o progresso salvo e atualiza os textos.
    /// Não pede confirmação: se quiser confirmar, ligue este método a um
    /// diálogo de confirmação em vez de ligar o botão direto nele.
    /// </summary>
    public void ResetProgress()
    {
        SaveManager.ResetAll();
        RefreshLabels();
        Debug.Log("[MainMenu] Progresso apagado pelo jogador.");
    }
}
