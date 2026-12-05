using UnityEngine;

/// <summary>
/// Save simples do Indigestible Hero, usando PlayerPrefs.
/// Não depende de nenhum pacote externo: funciona no editor e no Android.
///
/// O que é salvo (todas as chaves começam com "IH_"):
///   BestDistance  - maior distância alcançada em uma partida (metros)
///   BestCoins     - maior número de moedas em uma partida
///   TotalCoins    - moedas acumuladas em todas as partidas (moeda do jogo)
///   TotalRuns     - número total de partidas jogadas
///   TotalDistance - distância total percorrida em todas as partidas
///
/// Uso típico:
///   bool novoRecorde = SaveManager.RecordRun(distancia, moedas);
///   float recorde    = SaveManager.BestDistance;
/// </summary>
public static class SaveManager
{
    // ─── Chaves do PlayerPrefs ────────────────────────────────────────────────
    private const string KeyBestDistance  = "IH_BestDistance";
    private const string KeyBestCoins     = "IH_BestCoins";
    private const string KeyTotalCoins    = "IH_TotalCoins";
    private const string KeyTotalRuns     = "IH_TotalRuns";
    private const string KeyTotalDistance = "IH_TotalDistance";

    // ─── Estado em memória (carregado uma vez no primeiro acesso) ────────────
    public static float BestDistance  { get; private set; }
    public static int   BestCoins     { get; private set; }
    public static int   TotalCoins    { get; private set; }
    public static int   TotalRuns     { get; private set; }
    public static float TotalDistance { get; private set; }

    // Construtor estático: carrega os valores assim que a classe é usada.
    static SaveManager()
    {
        Load();
    }

    /// <summary>Carrega todos os valores do PlayerPrefs para a memória.</summary>
    public static void Load()
    {
        BestDistance  = PlayerPrefs.GetFloat(KeyBestDistance, 0f);
        BestCoins     = PlayerPrefs.GetInt(KeyBestCoins, 0);
        TotalCoins    = PlayerPrefs.GetInt(KeyTotalCoins, 0);
        TotalRuns     = PlayerPrefs.GetInt(KeyTotalRuns, 0);
        TotalDistance = PlayerPrefs.GetFloat(KeyTotalDistance, 0f);
    }

    /// <summary>Grava todos os valores da memória no PlayerPrefs.</summary>
    public static void Save()
    {
        PlayerPrefs.SetFloat(KeyBestDistance, BestDistance);
        PlayerPrefs.SetInt(KeyBestCoins, BestCoins);
        PlayerPrefs.SetInt(KeyTotalCoins, TotalCoins);
        PlayerPrefs.SetInt(KeyTotalRuns, TotalRuns);
        PlayerPrefs.SetFloat(KeyTotalDistance, TotalDistance);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Registra o fim de uma partida: atualiza recorde e totais e salva.
    /// Retorna true se a distância desta partida bateu o recorde anterior.
    /// </summary>
    public static bool RecordRun(float distance, int coins)
    {
        bool newRecord = distance > BestDistance;

        if (newRecord)
            BestDistance = distance;

        if (coins > BestCoins)
            BestCoins = coins;

        // Moedas entram no "banco" do jogador e podem ser gastas depois
        // (loja de skins, por exemplo). Nunca são zeradas aqui.
        TotalCoins += Mathf.Max(0, coins);
        TotalRuns++;
        TotalDistance += Mathf.Max(0f, distance);

        Save();
        return newRecord;
    }

    /// <summary>
    /// Apaga todo o progresso salvo (recorde, moedas, estatísticas).
    /// Usado pelo botão "Apagar progresso" do menu principal.
    /// </summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(KeyBestDistance);
        PlayerPrefs.DeleteKey(KeyBestCoins);
        PlayerPrefs.DeleteKey(KeyTotalCoins);
        PlayerPrefs.DeleteKey(KeyTotalRuns);
        PlayerPrefs.DeleteKey(KeyTotalDistance);
        PlayerPrefs.Save();

        BestDistance  = 0f;
        BestCoins     = 0;
        TotalCoins    = 0;
        TotalRuns     = 0;
        TotalDistance = 0f;

        Debug.Log("[SaveManager] Progresso apagado.");
    }
}
