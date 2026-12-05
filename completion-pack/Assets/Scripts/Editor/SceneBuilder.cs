using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Construtor da cena principal do Indigestible Hero (somente Editor).
///
/// Menu: Indigestible Hero / Build Main Scene
///
/// O que ele faz:
///   1. Cria (ou recria) a cena Assets/Scenes/Main.unity, com câmera,
///      luz direcional, EventSystem e um chão inicial.
///   2. Cria _GameManager (GameManager + VariableManager) e
///      _ChunkManager (ChunkManager).
///   3. Instancia o Player a partir do prefab criado pelo PrefabBuilder.
///      Se o prefab não existir, registra um erro claro pedindo para rodar
///      o PrefabBuilder primeiro e cria um jogador provisório (cápsula)
///      para a cena não ficar vazia.
///   4. Monta o HUD Canvas completo: HUD em jogo, tela de Game Over,
///      pausa e menu principal (com MainMenuManager).
///   5. Liga as referências entre os componentes via SerializedObject.
///   6. Adiciona a cena às Build Settings (sem remover as existentes).
///
/// Pode rodar quantas vezes quiser: ele recria a cena do zero.
///
/// IMPORTANTE — ordem de execução: os campos novos de menu/pausa do
/// HUDManager só existem na versão corrigida (pasta Patched). Se você
/// rodar o SceneBuilder antes de substituir os scripts Patched, ele
/// avisa no console quais referências não puderam ser ligadas. Nesse
/// caso, substitua os scripts Patched e rode o SceneBuilder novamente.
///
/// Os botões são ligados no Awake dos próprios componentes (HUDManager e
/// MainMenuManager). Isso é de propósito: listeners adicionados por
/// código durante a construção da cena NÃO são serializados, então
/// ligar onClick aqui não sobreviveria ao salvar a cena.
/// </summary>
public static class SceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string PlayerPrefabPath = "Assets/Resources/Prefabs/Player.prefab";
    private const string FloorPrefabPath = "Assets/Resources/Prefabs/Floor.prefab";

    // Resolução de referência do Canvas (paisagem, celular).
    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    [MenuItem("Indigestible Hero/Build Main Scene")]
    public static void BuildMainScene()
    {
        EnsureFolder("Assets/Scenes");

        // ─── Cena nova (com câmera e luz padrão) ──────────────────────────────
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera cam = Object.FindObjectOfType<Camera>();
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 3.2f, -7f);
            cam.transform.LookAt(new Vector3(0f, 1f, 5f));
            cam.backgroundColor = new Color(0.35f, 0.08f, 0.12f); // Vermelho escuro: dentro do corpo
            cam.farClipPlane = 200f;
            if (cam.clearFlags != CameraClearFlags.SolidColor)
                cam.clearFlags = CameraClearFlags.SolidColor;
        }
        else
        {
            Debug.LogWarning("[SceneBuilder] Nenhuma câmera encontrada na cena nova.");
        }

        Light light = Object.FindObjectOfType<Light>();
        if (light != null)
        {
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            light.intensity = 1.1f;
        }

        // EventSystem é obrigatório para os botões de UI funcionarem.
        if (Object.FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // ─── Chão inicial (do z = -5 até z = 10, onde o primeiro chunk nasce) ─
        BuildStartFloor();

        // ─── Managers ─────────────────────────────────────────────────────────
        GameObject gameManagerGO = new GameObject("_GameManager");
        GameManager gameManager = gameManagerGO.AddComponent<GameManager>();
        VariableManager variableManager = gameManagerGO.AddComponent<VariableManager>();

        GameObject chunkManagerGO = new GameObject("_ChunkManager");
        ChunkManager chunkManager = chunkManagerGO.AddComponent<ChunkManager>();

        // ─── Player ───────────────────────────────────────────────────────────
        GameObject player = BuildPlayer();
        Transform playerTransform = player.transform;

        // ─── HUD Canvas ───────────────────────────────────────────────────────
        HudBuildResult hud = BuildHudCanvas();

        // ─── Liga as referências ──────────────────────────────────────────────
        SetRef(gameManager, "playerTransform", playerTransform);
        SetRef(gameManager, "cameraTransform", cam != null ? cam.transform : null);
        SetRef(gameManager, "chunkManager", chunkManager);
        SetRef(gameManager, "variableManager", variableManager);
        SetRef(gameManager, "hudManager", hud.hudManager);

        SetRef(chunkManager, "playerTransform", playerTransform);

        SetRef(hud.hudManager, "distanceLabel", hud.distanceLabel);
        SetRef(hud.hudManager, "coinLabel", hud.coinLabel);
        SetRef(hud.hudManager, "phaseLabel", hud.phaseLabel);
        SetRef(hud.hudManager, "comicDeathLabel", hud.comicDeathLabel);
        SetRef(hud.hudManager, "hudRoot", hud.hudRoot);
        SetRef(hud.hudManager, "gameOverRoot", hud.gameOverRoot);
        SetRef(hud.hudManager, "gameOverDistanceLabel", hud.gameOverDistanceLabel);
        SetRef(hud.hudManager, "gameOverCoinsLabel", hud.gameOverCoinsLabel);
        SetRef(hud.hudManager, "restartButton", hud.restartButton);
        // Campos novos (só existem no HUDManager corrigido; se faltarem,
        // o SetRef avisa e basta rodar o SceneBuilder de novo após o patch).
        SetRef(hud.hudManager, "menuRoot", hud.menuRoot);
        SetRef(hud.hudManager, "bestLabel", hud.menuBestLabel);
        SetRef(hud.hudManager, "pauseButton", hud.pauseButton);
        SetRef(hud.hudManager, "pauseRoot", hud.pauseRoot);
        SetRef(hud.hudManager, "resumeButton", hud.resumeButton);
        SetRef(hud.hudManager, "newRecordLabel", hud.newRecordLabel);
        SetRef(hud.hudManager, "gameOverBestLabel", hud.gameOverBestLabel);

        SetRef(hud.mainMenuManager, "menuRoot", hud.menuRoot);
        SetRef(hud.mainMenuManager, "playButton", hud.playButton);
        SetRef(hud.mainMenuManager, "bestLabel", hud.menuBestLabel);
        SetRef(hud.mainMenuManager, "totalCoinsLabel", hud.menuTotalCoinsLabel);
        SetRef(hud.mainMenuManager, "resetButton", hud.resetButton);

        // ─── Estados iniciais: menu visível, resto escondido ─────────────────
        hud.hudRoot.SetActive(false);
        hud.gameOverRoot.SetActive(false);
        hud.pauseRoot.SetActive(false);
        hud.menuRoot.SetActive(true);

        // ─── Salva a cena e registra nas Build Settings ───────────────────────
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuildSettings(ScenePath);

        Debug.Log("[SceneBuilder] Cena pronta: " + ScenePath +
            " — abra ela e aperte Play. Se houve avisos de campo não encontrado, " +
            "substitua os scripts da pasta Patched e rode o SceneBuilder novamente.");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Player e chão inicial
    // ═══════════════════════════════════════════════════════════════════════════

    private static GameObject BuildPlayer()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.name = "Player";
            player.transform.position = Vector3.zero;
            return player;
        }

        // Erro claro, como pedido: sem o prefab, o jogador não existe.
        Debug.LogError("[SceneBuilder] Prefab do Player não encontrado em " + PlayerPrefabPath +
            ". Rode primeiro o menu Indigestible Hero > Build Playable Game (PrefabBuilder). " +
            "Um jogador provisório foi criado para a cena não ficar vazia, mas troque-o pelo prefab.");

        GameObject fallback = new GameObject("Player (PROVISORIO - rode o PrefabBuilder)");
        fallback.transform.position = Vector3.zero;

        CharacterController cc = fallback.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.9f, 0f);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "VisualProvisorio";
        visual.transform.SetParent(fallback.transform, false);
        visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        // Remove o collider do visual: só o CharacterController da raiz
        // deve gerar colisão/trigger (senão a moeda conta duas vezes).
        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
            Object.DestroyImmediate(visualCollider);

        fallback.AddComponent<Animator>();
        fallback.AddComponent<AudioSource>();
        fallback.AddComponent<PlayerController>();
        fallback.AddComponent<ComicDeathHandler>();
        return fallback;
    }

    private static void BuildStartFloor()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FloorPrefabPath);
        if (prefab != null)
        {
            GameObject floor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            floor.name = "StartFloor";
            floor.transform.position = new Vector3(0f, 0f, 2.5f);
            // O prefab tem 10m; com escala 1,5 cobre de z = -5 até z = 10.
            floor.transform.localScale = new Vector3(1f, 1f, 1.5f);
            return;
        }

        Debug.LogWarning("[SceneBuilder] Prefab Floor não encontrado; criando chão provisório com cubo.");
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "StartFloor (PROVISORIO)";
        cube.transform.position = new Vector3(0f, -0.1f, 2.5f);
        cube.transform.localScale = new Vector3(7f, 0.2f, 15f);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // HUD Canvas
    // ═══════════════════════════════════════════════════════════════════════════

    private class HudBuildResult
    {
        public HUDManager hudManager;
        public MainMenuManager mainMenuManager;
        public GameObject hudRoot;
        public GameObject gameOverRoot;
        public GameObject pauseRoot;
        public GameObject menuRoot;
        public TextMeshProUGUI distanceLabel;
        public TextMeshProUGUI coinLabel;
        public TextMeshProUGUI phaseLabel;
        public TextMeshProUGUI comicDeathLabel;
        public TextMeshProUGUI gameOverDistanceLabel;
        public TextMeshProUGUI gameOverCoinsLabel;
        public TextMeshProUGUI gameOverBestLabel;
        public TextMeshProUGUI newRecordLabel;
        public Button restartButton;
        public Button pauseButton;
        public Button resumeButton;
        public Button playButton;
        public Button resetButton;
        public TextMeshProUGUI menuBestLabel;
        public TextMeshProUGUI menuTotalCoinsLabel;
    }

    private static HudBuildResult BuildHudCanvas()
    {
        HudBuildResult r = new HudBuildResult();

        GameObject canvasGO = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        r.hudManager = canvasGO.AddComponent<HUDManager>();

        // ─── HUD em jogo ──────────────────────────────────────────────────────
        r.hudRoot = FullScreenRect("HUD Root", canvasGO.transform);
        r.distanceLabel = AddText(r.hudRoot, "DistanceLabel", "0m", 48, Color.white,
            TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(30f, -30f), new Vector2(400f, 80f));
        r.coinLabel = AddText(r.hudRoot, "CoinLabel", "🌽 0", 48, Color.yellow,
            TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-30f, -30f), new Vector2(400f, 80f));
        r.pauseButton = AddButton(r.hudRoot, "PauseButton", "II", 40,
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-60f, -120f), new Vector2(100f, 70f));
        r.phaseLabel = AddText(r.hudRoot, "PhaseLabel", "", 56, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -140f), new Vector2(900f, 90f));
        r.phaseLabel.gameObject.SetActive(false);
        r.comicDeathLabel = AddText(r.hudRoot, "ComicDeathLabel", "", 44, Color.yellow,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 180f), new Vector2(1200f, 80f));
        r.comicDeathLabel.gameObject.SetActive(false);

        // ─── Game Over ────────────────────────────────────────────────────────
        r.gameOverRoot = FullScreenRect("GameOver Root", canvasGO.transform);
        AddDimBackground(r.gameOverRoot);
        AddText(r.gameOverRoot, "Titulo", "FIM DE JOGO", 72, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 220f), new Vector2(900f, 110f));
        r.gameOverDistanceLabel = AddText(r.gameOverRoot, "DistanceText", "", 44, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 110f), new Vector2(1200f, 70f));
        r.gameOverCoinsLabel = AddText(r.gameOverRoot, "CoinsText", "", 44, Color.yellow,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 40f), new Vector2(1200f, 70f));
        r.gameOverBestLabel = AddText(r.gameOverRoot, "BestText", "", 36, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -30f), new Vector2(1200f, 60f));
        r.newRecordLabel = AddText(r.gameOverRoot, "NewRecordText", "🎉 Novo recorde!", 48, Color.yellow,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -100f), new Vector2(900f, 80f));
        r.newRecordLabel.gameObject.SetActive(false);
        r.restartButton = AddButton(r.gameOverRoot, "RestartButton", "JOGAR NOVAMENTE", 40,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -200f), new Vector2(480f, 90f));

        // ─── Pausa ────────────────────────────────────────────────────────────
        r.pauseRoot = FullScreenRect("Pause Root", canvasGO.transform);
        AddDimBackground(r.pauseRoot);
        AddText(r.pauseRoot, "Titulo", "PAUSADO", 72, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 120f), new Vector2(900f, 110f));
        r.resumeButton = AddButton(r.pauseRoot, "ResumeButton", "CONTINUAR", 40,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -40f), new Vector2(420f, 90f));

        // ─── Menu principal ───────────────────────────────────────────────────
        r.menuRoot = FullScreenRect("Menu Root", canvasGO.transform);
        AddDimBackground(r.menuRoot);
        AddText(r.menuRoot, "Titulo", "🌽 INDIGESTIBLE HERO", 64, Color.yellow,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 260f), new Vector2(1400f, 100f));
        AddText(r.menuRoot, "Subtitulo", "Ele é indigestível. Ele é inevitável.", 36, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 180f), new Vector2(1200f, 60f));
        r.menuBestLabel = AddText(r.menuRoot, "BestText", "Recorde: 0m", 40, Color.white,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 100f), new Vector2(900f, 60f));
        r.menuTotalCoinsLabel = AddText(r.menuRoot, "TotalCoinsText", "🌽 0 moedas", 40, Color.yellow,
            TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 40f), new Vector2(900f, 60f));
        r.playButton = AddButton(r.menuRoot, "PlayButton", "▶  JOGAR", 48,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -80f), new Vector2(480f, 100f));
        r.resetButton = AddButton(r.menuRoot, "ResetButton", "Apagar progresso", 28,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -200f), new Vector2(380f, 70f));

        r.mainMenuManager = r.menuRoot.AddComponent<MainMenuManager>();

        return r;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Utilitários de UI
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Cria um RectTransform de tela cheia como filho de parent.</summary>
    private static GameObject FullScreenRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    /// <summary>Fundo escuro semitransparente para telas de menu, pausa e game over.</summary>
    private static void AddDimBackground(GameObject parent)
    {
        GameObject bg = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
        RectTransform rt = bg.GetComponent<RectTransform>();
        rt.SetParent(parent.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
    }

    /// <summary>
    /// Cria um texto TextMeshPro. Se o TMP Essentials ainda não foi importado,
    /// a fonte fica nula e o texto pode não aparecer: importe o TMP Essentials
    /// quando o Unity pedir (ver SETUP.md) e rode o SceneBuilder novamente.
    /// </summary>
    private static TextMeshProUGUI AddText(GameObject parent, string name, string text,
        int fontSize, Color color, TextAlignmentOptions alignment,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent.transform, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false; // Texto não deve bloquear clique nos botões.

        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;
        else
            Debug.LogWarning("[SceneBuilder] TMP Essentials não importado (fonte padrão nula). " +
                "Importe o TextMeshPro Essentials e rode o SceneBuilder novamente.");

        return tmp;
    }

    /// <summary>Cria um botão com texto. O clique é ligado no Awake do componente dono.</summary>
    private static Button AddButton(GameObject parent, string name, string label, int fontSize,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent.transform, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = sizeDelta;

        Image image = go.GetComponent<Image>();
        image.color = new Color(0.95f, 0.75f, 0.15f); // Amarelo milho

        Button button = go.GetComponent<Button>();

        GameObject labelGO = new GameObject("Texto", typeof(RectTransform));
        RectTransform labelRT = labelGO.GetComponent<RectTransform>();
        labelRT.SetParent(go.transform, false);
        labelRT.anchorMin = Vector2.zero;
        labelRT.anchorMax = Vector2.one;
        labelRT.offsetMin = Vector2.zero;
        labelRT.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = labelGO.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = fontSize;
        tmp.color = Color.black;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;

        return button;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Utilitários gerais
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Atribui um campo serializado por nome. Se o campo não existir (ex.:
    /// HUDManager ainda é a versão original, sem os campos de menu/pausa),
    /// registra um aviso e continua — basta rodar o SceneBuilder de novo
    /// depois de substituir os scripts Patched.
    /// </summary>
    private static void SetRef(Object target, string fieldName, Object value)
    {
        if (target == null || value == null)
            return;

        SerializedObject so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(fieldName);
        if (prop == null)
        {
            Debug.LogWarning($"[SceneBuilder] Campo '{fieldName}' não existe em {target.GetType().Name}. " +
                "Se for um campo novo de menu/pausa, substitua os scripts da pasta Patched e rode o SceneBuilder novamente.");
            return;
        }

        prop.objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = "Assets";
        foreach (string part in path.Substring("Assets/".Length).Split('/'))
        {
            string child = parent + "/" + part;
            if (!AssetDatabase.IsValidFolder(child))
                AssetDatabase.CreateFolder(parent, part);
            parent = child;
        }
    }

    /// <summary>Adiciona a cena às Build Settings, sem remover as que já estão lá.</summary>
    private static void AddSceneToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        foreach (EditorBuildSettingsScene s in scenes)
        {
            if (s.path == scenePath)
            {
                s.enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[SceneBuilder] Cena adicionada às Build Settings: " + scenePath);
    }
}
