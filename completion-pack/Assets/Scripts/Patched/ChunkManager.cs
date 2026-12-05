// =============================================================================
// VERSÃO CORRIGIDA — Indigestible Hero (completion-pack)
// Copie este arquivo por cima de Assets/Scripts/ChunkManager.cs (faça backup
// do original antes, se quiser comparar depois).
//
// O que mudou em relação ao original:
//  1. CACHE DE PREFABS: o original fazia Resources.Load<GameObject> para
//     CADA objeto de CADA chunk — o mesmo prefab era carregado do disco
//     dezenas de vezes por segundo. Agora os prefabs ficam num
//     Dictionary<string, GameObject> e cada um é carregado uma só vez.
//  2. CHÃO: os chunks só geravam obstáculos e moedas, então o jogador
//     caía no vazio. Agora cada chunk gera também um Floor (prefab
//     "Floor" em Resources/Prefabs, criado pelo PrefabBuilder), com o
//     comprimento do chunk, no centro dele. Sem o prefab Floor, registra
//     um aviso e continua (o chão inicial da cena cobre o começo).
//  3. MOEDAS PERDIDAS: RegisterMissedCoin() nunca era chamado em lugar
//     nenhum, então o DDA ignorava moedas perdidas. Agora, ao reciclar
//     um chunk, as moedas (tag Coin) que ainda estão ativas dentro dele
//     — ou seja, que o jogador não coletou — contam como perdidas, uma
//     chamada a RegisterMissedCoin() para cada uma. Moedas coletadas
//     estão desativadas (SetActive(false)) e não contam.
//  4. DESVIOS: na mesma reciclagem, obstáculos (tag Obstacle) que ainda
//     estão ativos e não são paredes laterais contam como desvio
//     (RegisterDodge), então o DDA passa a enxergar os desvios também.
//     Só conta enquanto o jogo está em Playing, para não contar desvios
//     depois da morte.
//  5. PLACEHOLDER SEM VAZAMENTO: o original criava um cubo com
//     CreatePrimitive e o usava como "prefab", deixando o cubo original
//     solto na cena. Agora existe um único cubo reserva, criado uma vez
//     e mantido desativado; só as cópias instanciadas entram na cena.
//  6. Tag inexistente não derruba mais o jogo: a atribuição de tag é
//     protegida com try/catch (o PrefabBuilder garante as tags, mas se
//     alguém rodar sem ele, o jogo continua com um aviso no console).
// A API pública não mudou: StartSpawning(phase) e ChangePhase(phase)
// continuam iguais.
// =============================================================================

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages procedural chunk spawning, pooling, and recycling.
///
/// Flow:
///   1. On Start, load all XML chunks for the current biome via ChunkParser.
///   2. Maintain a pool of <poolSize> active chunk GameObjects ahead of the player.
///   3. Every frame, check if the last chunk has moved within <despawnDistance>
///      behind the player → despawn it and spawn a new one ahead.
///   4. New chunks are chosen by filtering the loaded data by max difficultyTag
///      (sourced from VariableManager) then picking at random.
/// </summary>
public class ChunkManager : MonoBehaviour
{
    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("References")]
    [SerializeField] private Transform playerTransform;

    [Header("Pooling")]
    [SerializeField] private int   poolSize        = 4;
    [SerializeField] private float despawnDistance = -20f; // Z behind player

    [Header("Lane")]
    [SerializeField] private float laneOffset = 2.0f;

    // ─── Internal ─────────────────────────────────────────────────────────────
    private string                    _currentBiome;
    private List<ChunkData>           _availableChunks = new List<ChunkData>();
    private Queue<ActiveChunk>        _activeChunks    = new Queue<ActiveChunk>();
    private float                     _nextSpawnZ      = 0f;

    private bool                      _spawning;

    // CORREÇÃO (1): cache de prefabs carregados de Resources/Prefabs.
    private readonly Dictionary<string, GameObject> _prefabCache = new Dictionary<string, GameObject>();

    // CORREÇÃO (2): comprimento do prefab Floor (ver PrefabBuilder).
    // O Floor é um cubo de 10m; o eixo Z é escalado para o chunk.
    private const float FloorPrefabLength = 10f;
    private bool _floorWarningShown;

    // CORREÇÃO (5): cubo reserva único, criado uma vez e mantido desativado.
    private GameObject _fallbackCube;

    // ─── Pooled GameObject containers ─────────────────────────────────────────
    // Each chunk is a plain empty parent; children are dynamically spawned prefabs.
    private readonly Stack<GameObject> _chunkContainerPool = new Stack<GameObject>();

    private struct ActiveChunk
    {
        public GameObject Container;
        public float      EndZ;       // World Z where this chunk ends
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    public void StartSpawning(GameManager.BiomePhase phase)
    {
        _currentBiome = phase.ToString();
        _availableChunks = ChunkParser.LoadBiomeChunks(_currentBiome);
        _spawning = true;
        _nextSpawnZ = playerTransform != null ? playerTransform.position.z + 10f : 10f;

        // Prime the pool
        for (int i = 0; i < poolSize; i++) SpawnNextChunk();
    }

    public void ChangePhase(GameManager.BiomePhase phase)
    {
        _currentBiome    = phase.ToString();
        _availableChunks = ChunkParser.LoadBiomeChunks(_currentBiome);
        Debug.Log($"[ChunkManager] Biome changed to {_currentBiome}, loaded {_availableChunks.Count} chunks.");
    }

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Update()
    {
        if (!_spawning || playerTransform == null) return;

        RecycleBehindPlayer();

        // Keep the pool full
        while (_activeChunks.Count < poolSize) SpawnNextChunk();
    }

    // ─── Chunk Spawning ───────────────────────────────────────────────────────
    private void SpawnNextChunk()
    {
        ChunkData data = PickChunk();
        if (data == null) return;

        GameObject container = GetOrCreateContainer();
        container.transform.position = new Vector3(0f, 0f, _nextSpawnZ);
        container.SetActive(true);

        // CORREÇÃO (2): chão do chunk, para o jogador não cair no vazio.
        SpawnFloor(container, data.Length);

        // Spawn each object within the chunk
        foreach (ChunkObjectData obj in data.Objects)
        {
            GameObject prefab = GetPrefab(obj.PrefabName);
            if (prefab == null) continue;

            float worldX = (obj.Lane - 1) * laneOffset;
            Vector3 localPos = new Vector3(worldX, 0f, obj.Z);

            GameObject spawned = Instantiate(prefab, container.transform);
            spawned.transform.localPosition = localPos;
            spawned.SetActive(true);

            // CORREÇÃO (6): tag inexistente não derruba o jogo.
            if (!string.IsNullOrEmpty(obj.Tag))
            {
                try
                {
                    spawned.tag = obj.Tag;
                }
                catch (System.Exception)
                {
                    Debug.LogWarning($"[ChunkManager] Tag '{obj.Tag}' não existe no projeto " +
                        $"(objeto {obj.PrefabName}). Rode o PrefabBuilder para criar as tags Coin/Obstacle.");
                }
            }
        }

        _activeChunks.Enqueue(new ActiveChunk
        {
            Container = container,
            EndZ      = _nextSpawnZ + data.Length
        });

        _nextSpawnZ += data.Length;
    }

    /// <summary>
    /// CORREÇÃO (2): instancia o prefab Floor no centro do chunk, com o
    /// comprimento do chunk. O topo do chão fica em y = 0, onde o jogador corre.
    /// </summary>
    private void SpawnFloor(GameObject container, float chunkLength)
    {
        GameObject floorPrefab = GetPrefab("Floor");
        if (floorPrefab == null)
        {
            if (!_floorWarningShown)
            {
                _floorWarningShown = true;
                Debug.LogWarning("[ChunkManager] Prefab 'Floor' não encontrado em Resources/Prefabs. " +
                    "O jogador vai cair no vazio fora do chão inicial. Rode o PrefabBuilder.");
            }
            return;
        }

        GameObject floor = Instantiate(floorPrefab, container.transform);
        floor.name = "Floor";
        floor.transform.localPosition = new Vector3(0f, 0f, chunkLength / 2f);
        floor.transform.localScale = new Vector3(1f, 1f, chunkLength / FloorPrefabLength);
        floor.SetActive(true);
    }

    /// <summary>
    /// CORREÇÃO (1): carrega o prefab uma só vez e reutiliza nas próximas.
    /// Se não existir em Resources/Prefabs, usa o cubo reserva.
    /// </summary>
    private GameObject GetPrefab(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName)) return null;

        if (_prefabCache.TryGetValue(prefabName, out GameObject cached))
            return cached;

        GameObject prefab = Resources.Load<GameObject>($"Prefabs/{prefabName}");
        if (prefab == null)
        {
            Debug.LogWarning($"[ChunkManager] Prefab 'Prefabs/{prefabName}' não encontrado. Usando cubo reserva.");
            prefab = GetFallbackCube();
        }

        _prefabCache[prefabName] = prefab;
        return prefab;
    }

    /// <summary>
    /// CORREÇÃO (5): um único cubo reserva, criado uma vez e desativado.
    /// Só as cópias instanciadas entram na cena; o original nunca fica solto.
    /// </summary>
    private GameObject GetFallbackCube()
    {
        if (_fallbackCube == null)
        {
            _fallbackCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _fallbackCube.name = "_FallbackCube (não apagar — reserva do ChunkManager)";
            _fallbackCube.SetActive(false);
        }
        return _fallbackCube;
    }

    // ─── Recycling ────────────────────────────────────────────────────────────
    private void RecycleBehindPlayer()
    {
        if (_activeChunks.Count == 0) return;

        ActiveChunk front = _activeChunks.Peek();
        float relativeZ   = front.EndZ - playerTransform.position.z;

        if (relativeZ < despawnDistance)
        {
            _activeChunks.Dequeue();
            // CORREÇÃO (3 e 4): conta moedas perdidas e desvios antes de
            // devolver o container ao pool (que destrói os filhos depois).
            CountMissedCoinsAndDodges(front.Container);
            ReturnContainer(front.Container);
        }
    }

    /// <summary>
    /// CORREÇÃO (3 e 4): percorre os filhos DIRETOS do chunk que está saindo
    /// da tela (só eles são objetos do XML; filhos de molduras como o
    /// PeristalsisRing não contam, senão um anel valeria 4 desvios).
    ///   - Moeda (tag Coin) ainda ativa = o jogador não coletou → perdida.
    ///   - Obstáculo (tag Obstacle) ainda ativo, que não seja parede lateral
    ///     (nome com "Wall"), = o jogador passou por ele → desvio.
    /// Moedas coletadas estão desativadas e não contam. Só conta durante
    /// o jogo (Playing), para não contar nada depois da morte.
    /// </summary>
    private void CountMissedCoinsAndDodges(GameObject container)
    {
        if (VariableManager.Instance == null) return;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Playing)
            return;

        foreach (Transform child in container.transform)
        {
            GameObject go = child.gameObject;

            // Só conta objetos ainda ativos: coletados já estão desativados.
            if (!go.activeInHierarchy) continue;

            if (go.CompareTag("Coin"))
            {
                VariableManager.Instance.RegisterMissedCoin();
            }
            else if (go.CompareTag("Obstacle") && !go.name.Contains("Wall"))
            {
                VariableManager.Instance.RegisterDodge();
            }
        }
    }

    // ─── Pool Helpers ─────────────────────────────────────────────────────────
    private GameObject GetOrCreateContainer()
    {
        if (_chunkContainerPool.Count > 0)
        {
            GameObject reused = _chunkContainerPool.Pop();
            // Destroy old children
            foreach (Transform child in reused.transform)
                Destroy(child.gameObject);
            return reused;
        }

        GameObject go = new GameObject("ChunkContainer");
        return go;
    }

    private void ReturnContainer(GameObject container)
    {
        container.SetActive(false);
        _chunkContainerPool.Push(container);
    }

    // ─── DDA-aware Selection ──────────────────────────────────────────────────
    private ChunkData PickChunk()
    {
        if (_availableChunks.Count == 0) return null;

        int maxTier = VariableManager.Instance != null
            ? VariableManager.Instance.CurrentDifficultyTier
            : 1;

        // Filter chunks whose difficultyTag <= current tier
        var eligible = _availableChunks.FindAll(c => c.DifficultyTag <= maxTier);
        if (eligible.Count == 0) eligible = _availableChunks; // Fallback: use all

        return eligible[Random.Range(0, eligible.Count)];
    }
}
