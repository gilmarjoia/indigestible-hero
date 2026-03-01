using System.Collections;
using UnityEngine;

/// <summary>
/// Handles slapstick / comic death sequences when the player collides with an
/// obstacle, transforming failure into an entertaining moment (Crash Bandicoot style).
///
/// Call <see cref="TriggerDeath"/> to start the sequence.
/// When the animation finishes, notifies GameManager.OnPlayerDead().
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(Animator))]
public class ComicDeathHandler : MonoBehaviour
{
    // ─── Death Types ──────────────────────────────────────────────────────────
    public enum DeathType
    {
        Squish          = 0,  // Flattened by peristaltic contraction
        Melt            = 1,  // Dissolved in gastric acid (but corn is indestructible — comic!)
        BacteriaGulp    = 2,  // Swallowed by a bacteria colony
        GasBlast        = 3,  // Launched by methane gas burst
    }

    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("Timing")]
    [SerializeField] private float deathAnimDuration   = 2.5f;  // Seconds before GameManager notified
    [SerializeField] private float cameraShakeMagnitude = 0.3f;
    [SerializeField] private float cameraShakeDuration  = 0.4f;

    [Header("Effects")]
    [SerializeField] private ParticleSystem deathParticlePrefab; // Optional particle burst
    [SerializeField] private AudioClip[]    deathSounds;          // One per DeathType

    // ─── Private ──────────────────────────────────────────────────────────────
    private PlayerController _playerController;
    private Animator          _animator;
    private AudioSource       _audioSource;
    private bool              _triggered;

    // Animator hash
    private static readonly int AnimComicDeathIndex = Animator.StringToHash("ComicDeathIndex");
    private static readonly int AnimDead            = Animator.StringToHash("Dead");

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        _playerController = GetComponent<PlayerController>();
        _animator         = GetComponent<Animator>();
        _audioSource      = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
    }

    // ─── Public API ───────────────────────────────────────────────────────────
    /// <summary>
    /// Entry point. Call this when a fatal obstacle is hit.
    /// A random DeathType is chosen to keep each death fresh.
    /// </summary>
    public void TriggerDeath()
    {
        if (_triggered) return;
        _triggered = true;

        DeathType type = PickRandomDeathType();
        StartCoroutine(PlayDeathSequence(type));
    }

    /// <summary>Trigger a specific death type (e.g., driven by obstacle logic).</summary>
    public void TriggerDeath(DeathType type)
    {
        if (_triggered) return;
        _triggered = true;
        StartCoroutine(PlayDeathSequence(type));
    }

    // ─── Sequence ─────────────────────────────────────────────────────────────
    private IEnumerator PlayDeathSequence(DeathType type)
    {
        // 1. Play animation
        _animator.SetInteger(AnimComicDeathIndex, (int)type);
        _animator.SetTrigger(AnimDead);
        _playerController.Die((int)type);

        // 2. Sound
        PlayDeathSound(type);

        // 3. Particle burst
        if (deathParticlePrefab != null)
            Instantiate(deathParticlePrefab, transform.position, Quaternion.identity);

        // 4. Camera shake
        StartCoroutine(ShakeCamera(cameraShakeDuration, cameraShakeMagnitude));

        // 5. Show comic subtitle text (via HUD)
        HUDManager.Instance?.ShowComicDeathLabel(GetDeathQuip(type));

        // 6. Wait for animation to finish, then notify GameManager
        yield return new WaitForSeconds(deathAnimDuration);

        GameManager.Instance?.OnPlayerDead();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    private DeathType PickRandomDeathType()
    {
        System.Array values = System.Enum.GetValues(typeof(DeathType));
        return (DeathType)values.GetValue(Random.Range(0, values.Length));
    }

    private void PlayDeathSound(DeathType type)
    {
        if (deathSounds == null || deathSounds.Length == 0) return;
        int idx = Mathf.Clamp((int)type, 0, deathSounds.Length - 1);
        if (deathSounds[idx] != null)
            _audioSource.PlayOneShot(deathSounds[idx]);
    }

    private string GetDeathQuip(DeathType type) => type switch
    {
        DeathType.Squish       => "ACHATADO! Mas o milho persiste!",
        DeathType.Melt         => "HCl? Só engordou o caroço!",
        DeathType.BacteriaGulp => "Ingerido pelas bactérias... de novo.",
        DeathType.GasBlast     => "PROPULSÃO METÂNICA!",
        _                      => "O herói indigerível cai... mas não desiste!"
    };

    private IEnumerator ShakeCamera(float duration, float magnitude)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null) yield break;

        Vector3 originalPos = mainCam.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float x = Random.Range(-1f, 1f) * magnitude;
            float y = Random.Range(-1f, 1f) * magnitude;
            mainCam.transform.localPosition = originalPos + new Vector3(x, y, 0f);
            elapsed += Time.deltaTime;
            yield return null;
        }

        mainCam.transform.localPosition = originalPos;
    }
}
