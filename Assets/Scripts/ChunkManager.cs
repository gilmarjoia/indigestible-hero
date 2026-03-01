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

        // Spawn each object within the chunk
        foreach (ChunkObjectData obj in data.Objects)
        {
            GameObject prefab = Resources.Load<GameObject>($"Prefabs/{obj.PrefabName}");
            if (prefab == null)
            {
                // Fallback: placeholder cube
                prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                prefab.name = obj.PrefabName + "_Placeholder";
            }

            float worldX = (obj.Lane - 1) * laneOffset;
            Vector3 localPos = new Vector3(worldX, 0f, obj.Z);

            GameObject spawned = Instantiate(prefab, container.transform);
            spawned.transform.localPosition = localPos;

            if (!string.IsNullOrEmpty(obj.Tag))
                spawned.tag = obj.Tag;
        }

        _activeChunks.Enqueue(new ActiveChunk
        {
            Container = container,
            EndZ      = _nextSpawnZ + data.Length
        });

        _nextSpawnZ += data.Length;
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
            ReturnContainer(front.Container);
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
