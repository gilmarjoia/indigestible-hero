using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Construtor dos prefabs do Indigestible Hero (somente Editor).
///
/// Menu: Indigestible Hero / Build Playable Game
///
/// O que ele faz, nesta ordem:
///   1. Garante as tags "Coin" e "Obstacle" no TagManager.
///   2. Cria os materiais (shader IndigestibleHero/ToonLit se existir,
///      senão URP/Lit) em Assets/Materials/.
///   3. Cria os 16 prefabs listados no README em Assets/Resources/Prefabs/,
///      mais um prefab "Floor" (chão) e um prefab "Player" (milho).
///
/// Os prefabs são montados a partir de primitivas do Unity (cubo, esfera,
/// cápsula, cilindro): são placeholders visuais funcionais, não modelos
/// finais. Dá para jogar com eles e depois trocar o visual mantendo os
/// mesmos nomes, tags e colliders.
///
/// Regras que os prefabs seguem (o código do jogo depende delas):
///   - "Coin": SphereCollider com isTrigger = true e tag "Coin".
///     O PlayerController coleta moedas no OnTriggerEnter.
///   - Obstáculos: collider NÃO-trigger e tag "Obstacle".
///     O PlayerController morre no OnControllerColliderHit, que só dispara
///     com collider sólido (trigger não gera ControllerColliderHit).
///   - "VillusLow": barra suspensa a 1,0m–1,5m de altura. O jogador em pé
///     (1,8m) bate nela; deslizando (0,5m) passa por baixo.
///   - "Floor": cubo de 7m de largura x 10m de comprimento, topo em y = 0.
///     O ChunkManager escala o comprimento por chunk.
///
/// Pode rodar quantas vezes quiser: materiais e prefabs existentes são
/// reutilizados/sobrescritos, sem duplicar nada.
/// </summary>
public static class PrefabBuilder
{
    private const string PrefabFolder = "Assets/Resources/Prefabs";
    private const string MaterialFolder = "Assets/Materials";
    private const string AnimationFolder = "Assets/Animations";

    // O prefab Floor é um cubo de 10m de comprimento; o ChunkManager escala
    // o eixo Z dele para o comprimento de cada chunk.
    private const float FloorPrefabLength = 10f;

    [MenuItem("Indigestible Hero/Build Playable Game")]
    public static void BuildAll()
    {
        EnsureTags();
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(AnimationFolder);

        Shader shader = GetToonShader();
        Debug.Log($"[PrefabBuilder] Shader usado nos materiais: {shader.name}");

        // ─── Materiais ────────────────────────────────────────────────────────
        Material matCorn    = GetOrCreateMaterial("CornYellow",  new Color(1f, 0.85f, 0.10f), shader);
        Material matCornTip = GetOrCreateMaterial("CornTip",     new Color(0.35f, 0.70f, 0.25f), shader);
        Material matMucus   = GetOrCreateMaterial("MucusGreen",  new Color(0.45f, 0.85f, 0.40f), shader);
        Material matWall    = GetOrCreateMaterial("WallPink",    new Color(0.85f, 0.45f, 0.55f), shader);
        Material matAcid    = GetOrCreateMaterial("AcidGreen",   new Color(0.65f, 1.00f, 0.15f), shader);
        Material matEnzyme  = GetOrCreateMaterial("EnzymeOrange", new Color(1.00f, 0.55f, 0.10f), shader);
        Material matVillus  = GetOrCreateMaterial("VillusPink",  new Color(0.95f, 0.55f, 0.65f), shader);
        Material matBacteria = GetOrCreateMaterial("BacteriaPurple", new Color(0.60f, 0.30f, 0.85f), shader);
        Material matBacteriaLarge = GetOrCreateMaterial("BacteriaDark", new Color(0.40f, 0.15f, 0.60f), shader);
        Material matGas     = GetOrCreateMaterial("GasPale",     new Color(0.80f, 0.95f, 0.60f), shader);
        Material matCoin    = GetOrCreateMaterial("CoinGold",    new Color(1.00f, 0.80f, 0.15f), shader);
        Material matFloor   = GetOrCreateMaterial("FloorFlesh",  new Color(0.75f, 0.35f, 0.40f), shader);
        Material matRing    = GetOrCreateMaterial("RingRed",     new Color(0.85f, 0.20f, 0.30f), shader);

        // ─── Prefabs de chunk (16 do README) ──────────────────────────────────
        BuildPeristalsisRing(matRing);
        BuildMucusBlob(matMucus);
        BuildMucusWall(matWall);
        BuildAcidPool(matAcid);
        BuildEnzymeGlob(matEnzyme);
        BuildGastricGeyser(matEnzyme);
        BuildVillus(matVillus);
        BuildVillusLow(matVillus);
        BuildMicroviliWall(matWall);
        BuildPeyerPatch(matVillus);
        BuildBacterium(matBacteria);
        BuildBacteriumLarge(matBacteriaLarge);
        BuildGasCloud(matGas);
        BuildGasBurst(matGas);
        BuildMethaneBubble(matGas);
        BuildCoin(matCoin);

        // ─── Prefabs de suporte ───────────────────────────────────────────────
        BuildFloor(matFloor);
        BuildPlayer(matCorn, matCornTip);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PrefabBuilder] Concluído: 16 prefabs de chunk + Floor + Player em " + PrefabFolder);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Tags
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Adiciona "Coin" e "Obstacle" ao TagManager, se ainda não existirem.</summary>
    private static void EnsureTags()
    {
        Object tagManager = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/TagManager.asset");
        if (tagManager == null)
        {
            Debug.LogWarning("[PrefabBuilder] TagManager.asset não encontrado. Verifique as tags Coin/Obstacle à mão.");
            return;
        }

        SerializedObject so = new SerializedObject(tagManager);
        SerializedProperty tags = so.FindProperty("tags");
        if (tags == null)
        {
            Debug.LogWarning("[PrefabBuilder] Propriedade 'tags' não encontrada no TagManager.");
            return;
        }

        foreach (string tag in new[] { "Coin", "Obstacle" })
        {
            bool exists = false;
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tags.GetArrayElementAtIndex(i).stringValue == tag)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
                Debug.Log($"[PrefabBuilder] Tag criada: {tag}");
            }
        }

        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Pastas, shader e materiais
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Cria a pasta (e os pais) se não existir. Ex.: "Assets/Resources/Prefabs".</summary>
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

    /// <summary>Shader ToonLit do projeto; se não existir, URP/Lit; se nem ele, Standard.</summary>
    private static Shader GetToonShader()
    {
        Shader shader = Shader.Find("IndigestibleHero/ToonLit");
        if (shader != null)
            return shader;

        shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null)
        {
            Debug.LogWarning("[PrefabBuilder] Shader IndigestibleHero/ToonLit não encontrado; usando URP/Lit. " +
                "Confira se o ToonLit.shader está no projeto e aplique-o depois nos materiais.");
            return shader;
        }

        return Shader.Find("Standard");
    }

    /// <summary>Reutiliza o material se já existir; senão cria um novo com a cor dada.</summary>
    private static Material GetOrCreateMaterial(string name, Color color, Shader shader)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        Material mat = new Material(shader);
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        else
            mat.color = color;

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Utilitários de construção
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>Salva o GameObject temporário como prefab e o remove da cena.</summary>
    private static void SavePrefab(GameObject root, string prefabName)
    {
        string path = $"{PrefabFolder}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        Debug.Log($"[PrefabBuilder] Prefab criado: {path}");
    }

    /// <summary>
    /// Cria uma primitiva como filha de parent, com posição, escala, material,
    /// tag e collider (trigger ou sólido). Com keepCollider = false o collider
    /// da primitiva é removido — usado nos visuais do Player, onde só o
    /// CharacterController da raiz pode gerar colisão/trigger.
    /// </summary>
    private static GameObject AddPrimitive(GameObject parent, PrimitiveType type, string name,
        Vector3 localPos, Vector3 localScale, Material mat, string tag, bool isTrigger = false,
        bool keepCollider = true)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && mat != null)
            renderer.sharedMaterial = mat;

        Collider collider = go.GetComponent<Collider>();
        if (collider != null)
        {
            if (keepCollider)
                collider.isTrigger = isTrigger;
            else
                Object.DestroyImmediate(collider);
        }

        SetTagSafe(go, tag);
        return go;
    }

    /// <summary>Atribui a tag sem estourar se ela não existir no projeto.</summary>
    private static void SetTagSafe(GameObject go, string tag)
    {
        if (string.IsNullOrEmpty(tag))
            return;

        try
        {
            go.tag = tag;
        }
        catch (System.Exception)
        {
            Debug.LogWarning($"[PrefabBuilder] Tag '{tag}' não existe no projeto para '{go.name}'. " +
                "Rode o passo de tags novamente ou crie a tag em Edit > Project Settings > Tags and Layers.");
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Prefabs de chunk (16)
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Anel peristáltico: moldura de 4 barras com um vão central de ~2,4m x 1,8m.
    /// O jogador em pé (1,8m) passa pelo vão; quem estiver na pista errada
    /// ou pular na hora errada bate na moldura.
    /// </summary>
    private static void BuildPeristalsisRing(Material mat)
    {
        GameObject root = new GameObject("PeristalsisRing");
        AddPrimitive(root, PrimitiveType.Cube, "Topo",    new Vector3(0f, 2.35f, 0f), new Vector3(3.4f, 0.5f, 0.5f), mat, "Obstacle");
        AddPrimitive(root, PrimitiveType.Cube, "Base",    new Vector3(0f, 0.15f, 0f), new Vector3(3.4f, 0.3f, 0.5f), mat, "Obstacle");
        AddPrimitive(root, PrimitiveType.Cube, "Esquerda", new Vector3(-1.45f, 1.25f, 0f), new Vector3(0.5f, 2.2f, 0.5f), mat, "Obstacle");
        AddPrimitive(root, PrimitiveType.Cube, "Direita",  new Vector3(1.45f, 1.25f, 0f), new Vector3(0.5f, 2.2f, 0.5f), mat, "Obstacle");
        SavePrefab(root, "PeristalsisRing");
    }

    private static void BuildMucusBlob(Material mat)
    {
        GameObject root = new GameObject("MucusBlob");
        AddPrimitive(root, PrimitiveType.Sphere, "Blob", new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1.0f, 1.6f), mat, "Obstacle");
        SavePrefab(root, "MucusBlob");
    }

    private static void BuildMucusWall(Material mat)
    {
        GameObject root = new GameObject("MucusWall");
        AddPrimitive(root, PrimitiveType.Cube, "Parede", new Vector3(0f, 1.25f, 0f), new Vector3(0.3f, 2.5f, 6f), mat, "Obstacle");
        SavePrefab(root, "MucusWall");
    }

    private static void BuildAcidPool(Material mat)
    {
        GameObject root = new GameObject("AcidPool");
        // Cilindro achatado no chão: raio ~0,9m, altura 0,3m.
        AddPrimitive(root, PrimitiveType.Cylinder, "Poca", new Vector3(0f, 0.15f, 0f), new Vector3(1.8f, 0.15f, 1.8f), mat, "Obstacle");
        SavePrefab(root, "AcidPool");
    }

    private static void BuildEnzymeGlob(Material mat)
    {
        GameObject root = new GameObject("EnzymeGlob");
        AddPrimitive(root, PrimitiveType.Sphere, "Globo", new Vector3(0f, 1.0f, 0f), new Vector3(0.9f, 0.9f, 0.9f), mat, "Obstacle");
        SavePrefab(root, "EnzymeGlob");
    }

    private static void BuildGastricGeyser(Material mat)
    {
        GameObject root = new GameObject("GastricGeyser");
        AddPrimitive(root, PrimitiveType.Cylinder, "Geiser", new Vector3(0f, 0.8f, 0f), new Vector3(1.2f, 0.8f, 1.2f), mat, "Obstacle");
        SavePrefab(root, "GastricGeyser");
    }

    private static void BuildVillus(Material mat)
    {
        GameObject root = new GameObject("Villus");
        // Vilosidade alta: ocupa a pista inteira na vertical, tem que desviar.
        AddPrimitive(root, PrimitiveType.Cylinder, "Vilo", new Vector3(0f, 1.1f, 0f), new Vector3(0.9f, 1.1f, 0.9f), mat, "Obstacle");
        SavePrefab(root, "Villus");
    }

    private static void BuildVillusLow(Material mat)
    {
        GameObject root = new GameObject("VillusLow");
        // Barra suspensa entre 1,0m e 1,5m: em pé bate, deslizando passa por baixo.
        AddPrimitive(root, PrimitiveType.Cube, "Barra", new Vector3(0f, 1.25f, 0f), new Vector3(2.0f, 0.5f, 0.5f), mat, "Obstacle");
        SavePrefab(root, "VillusLow");
    }

    private static void BuildMicroviliWall(Material mat)
    {
        GameObject root = new GameObject("MicroviliWall");
        AddPrimitive(root, PrimitiveType.Cube, "Parede", new Vector3(0f, 1.0f, 0f), new Vector3(0.3f, 2.0f, 4f), mat, "Obstacle");
        SavePrefab(root, "MicroviliWall");
    }

    private static void BuildPeyerPatch(Material mat)
    {
        GameObject root = new GameObject("PeyerPatch");
        // Saliência baixa no chão (0,7m): dá para pular por cima.
        AddPrimitive(root, PrimitiveType.Cylinder, "Placa", new Vector3(0f, 0.35f, 0f), new Vector3(1.6f, 0.35f, 1.6f), mat, "Obstacle");
        SavePrefab(root, "PeyerPatch");
    }

    private static void BuildBacterium(Material mat)
    {
        GameObject root = new GameObject("Bacterium");
        AddPrimitive(root, PrimitiveType.Sphere, "Bacteria", new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 0.9f), mat, "Obstacle");
        SavePrefab(root, "Bacterium");
    }

    private static void BuildBacteriumLarge(Material mat)
    {
        GameObject root = new GameObject("BacteriumLarge");
        AddPrimitive(root, PrimitiveType.Sphere, "BacteriaGrande", new Vector3(0f, 0.75f, 0f), new Vector3(1.5f, 1.5f, 1.5f), mat, "Obstacle");
        SavePrefab(root, "BacteriumLarge");
    }

    private static void BuildGasCloud(Material mat)
    {
        GameObject root = new GameObject("GasCloud");
        // Collider sólido de propósito: nuvem é um obstáculo letal, não só visual.
        AddPrimitive(root, PrimitiveType.Sphere, "Nuvem", new Vector3(0f, 1.0f, 0f), new Vector3(2.0f, 1.2f, 2.0f), mat, "Obstacle");
        SavePrefab(root, "GasCloud");
    }

    private static void BuildGasBurst(Material mat)
    {
        GameObject root = new GameObject("GasBurst");
        AddPrimitive(root, PrimitiveType.Cylinder, "Erupcao", new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.2f, 1.4f), mat, "Obstacle");
        SavePrefab(root, "GasBurst");
    }

    private static void BuildMethaneBubble(Material mat)
    {
        GameObject root = new GameObject("MethaneBubble");
        AddPrimitive(root, PrimitiveType.Sphere, "Bolha", new Vector3(0f, 0.55f, 0f), new Vector3(1.1f, 1.1f, 1.1f), mat, "Obstacle");
        SavePrefab(root, "MethaneBubble");
    }

    private static void BuildCoin(Material mat)
    {
        GameObject root = new GameObject("Coin");
        // Moeda: collider TRIGGER e tag Coin. O PlayerController coleta no
        // OnTriggerEnter e desativa o objeto (o chunk é reciclado depois).
        AddPrimitive(root, PrimitiveType.Sphere, "Moeda", new Vector3(0f, 1.0f, 0f), new Vector3(0.7f, 0.7f, 0.7f), mat, "Coin", isTrigger: true);
        SavePrefab(root, "Coin");
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Chão e jogador
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Chão: cubo de 7m de largura x 10m de comprimento, topo em y = 0.
    /// O ChunkManager instancia um por chunk e escala o eixo Z para o
    /// comprimento do chunk. Tag Untagged: o CharacterController anda
    /// sobre ele sem disparar morte.
    /// </summary>
    private static void BuildFloor(Material mat)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name = "Floor";
        root.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        root.transform.localScale = new Vector3(7f, 0.2f, FloorPrefabLength);

        Renderer renderer = root.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = mat;

        // Sem tag: o chão não é obstáculo nem moeda.
        SavePrefab(root, "Floor");
    }

    /// <summary>
    /// Jogador: caroço de milho amarelo (esfera achatada + pontinha verde),
    /// CharacterController (altura 1,8 / raio 0,4), Animator com um
    /// AnimatorController vazio mas com os parâmetros que o código usa
    /// (Jump, Slide, Dead, ComicDeathIndex), PlayerController,
    /// ComicDeathHandler e AudioSource.
    ///
    /// Limitação conhecida: o controller não tem estados nem clips de
    /// animação — o milho se move sem animar os membros (ele é um caroço,
    /// então isso é aceitável no protótipo). Os SetTrigger/SetInteger do
    /// código são protegidos no PlayerController corrigido, então não
    /// geram erro no console. Adicione clips e transições depois, no
    /// Animator, sem mudar o código.
    /// </summary>
    private static void BuildPlayer(Material matCorn, Material matCornTip)
    {
        GameObject root = new GameObject("Player");

        CharacterController cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.08f;
        cc.minMoveDistance = 0.001f;

        // Visual: corpo do milho + pontinha verde. Os colliders das
        // primitivas visuais são removidos: só o CharacterController da
        // raiz deve gerar colisão/trigger, senão a moeda seria coletada
        // duas vezes (uma pelo CC, outra pela esfera visual).
        AddPrimitive(root, PrimitiveType.Sphere, "Corpo", new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 1.0f, 0.7f), matCorn, "", keepCollider: false);
        AddPrimitive(root, PrimitiveType.Sphere, "Ponta", new Vector3(0f, 1.45f, 0f), new Vector3(0.3f, 0.25f, 0.3f), matCornTip, "", keepCollider: false);

        // Animator com controller vazio, mas com os parâmetros usados no código.
        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = GetOrCreatePlayerController();

        root.AddComponent<AudioSource>();
        // RequireComponent do PlayerController já garante CharacterController
        // e Animator; eles foram adicionados acima, nesta ordem.
        root.AddComponent<PlayerController>();
        root.AddComponent<ComicDeathHandler>();

        SavePrefab(root, "Player");
    }

    /// <summary>
    /// Cria (ou reutiliza) Assets/Animations/Player.controller com os
    /// parâmetros Jump/Slide/Dead (Trigger) e ComicDeathIndex (Int).
    /// Sem parâmetros, os SetTrigger do código gerariam erro no console.
    /// </summary>
    private static AnimatorController GetOrCreatePlayerController()
    {
        string path = $"{AnimationFolder}/Player.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        AddParameterIfMissing(controller, "Jump", AnimatorControllerParameterType.Trigger);
        AddParameterIfMissing(controller, "Slide", AnimatorControllerParameterType.Trigger);
        AddParameterIfMissing(controller, "Dead", AnimatorControllerParameterType.Trigger);
        AddParameterIfMissing(controller, "ComicDeathIndex", AnimatorControllerParameterType.Int);

        return controller;
    }

    private static void AddParameterIfMissing(AnimatorController controller, string name,
        AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in controller.parameters)
        {
            if (p.name == name)
                return;
        }

        controller.AddParameter(name, type);
    }
}
