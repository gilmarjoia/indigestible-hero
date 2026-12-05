// =============================================================================
// VERSÃO CORRIGIDA — Indigestible Hero (completion-pack)
// Copie este arquivo por cima de Assets/Scripts/PlayerController.cs (faça
// backup do original antes, se quiser comparar depois).
//
// O que mudou em relação ao original:
//  1. NULL-SAFETY NO ANIMATOR: o original chamava _anim.SetTrigger /
//     SetInteger direto. Se o Animator não existir (ou o parâmetro não
//     existir no controller), isso gera erro no console. Agora toda
//     chamada passa por SafeTrigger()/SafeSetInteger(), que só chamam
//     quando _anim != null E o parâmetro existe no controller.
//     (O PrefabBuilder cria o controller já com os parâmetros Jump,
//     Slide, Dead e ComicDeathIndex, mas a proteção fica mesmo assim.)
//  2. _gameManager agora é buscado com preguiça: o Awake guardava
//     GameManager.Instance, que podia ainda ser null dependendo da ordem
//     de Awake dos objetos. O Update tenta de novo se estiver null.
//  3. PROTEÇÃO NO CHARACTERCONTROLLER: o Awake não assume mais que _cc
//     existe; sem ele, o jogador não se move (e registra erro) em vez
//     de estourar NullReferenceException.
//  4. BUG DO CONTADOR DE MOEDAS: o original registrava a moeda no
//     VariableManager mas nunca atualizava o texto do HUD — o contador
//     ficava sempre em 0 durante a partida. Agora o OnTriggerEnter
//     atualiza HUDManager.Instance.UpdateCoins() com o total coletado.
//  5. OnTriggerEnter continua coletando moedas (trigger, tag Coin) e
//     OnControllerColliderHit continua matando em obstáculo sólido.
// Todo o resto (pistas, pulo, deslize, swipe, teclado) é igual ao original.
// =============================================================================

using UnityEngine;

/// <summary>
/// Manages player input (touch / keyboard), lateral lane movement,
/// jump, slide, and the running state machine.
/// 
/// Three lanes are defined by world-space X offsets:
///   Lane 0 (left)  = -LaneOffset
///   Lane 1 (center) = 0
///   Lane 2 (right) = +LaneOffset
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    // ─── Inspector ────────────────────────────────────────────────────────────
    [Header("Lane Settings")]
    [SerializeField] private float laneOffset      = 2.0f;   // World-X distance between lanes
    [SerializeField] private float laneSwitchSpeed = 10.0f;  // Lerp speed for lane transitions

    [Header("Physics")]
    [SerializeField] private float jumpForce       = 12.0f;
    [SerializeField] private float gravity         = -28.0f;
    [SerializeField] private float slideHeight     = 0.5f;   // CharacterController height during slide
    [SerializeField] private float slideDuration   = 0.6f;   // Seconds

    [Header("Touch")]
    [SerializeField] private float swipeThreshold  = 50.0f;  // Pixels for a valid swipe

    // ─── State ────────────────────────────────────────────────────────────────
    public enum PlayerState { Running, Jumping, Sliding, Dead }
    public PlayerState State { get; private set; } = PlayerState.Running;

    private int               _currentLane = 1;          // 0, 1, 2
    private float             _targetX;
    private float             _verticalVelocity;
    private float             _slideTimer;
    private float             _defaultControllerHeight;
    private Vector3           _defaultControllerCenter;

    private CharacterController _cc;
    private Animator            _anim;
    private GameManager         _gameManager;

    // Touch tracking
    private Vector2 _touchStart;
    private bool    _trackingTouch;

    // ─── Animation Hashes ─────────────────────────────────────────────────────
    private static readonly int AnimJump  = Animator.StringToHash("Jump");
    private static readonly int AnimSlide = Animator.StringToHash("Slide");
    private static readonly int AnimDead  = Animator.StringToHash("Dead");
    private static readonly int AnimComicDeath = Animator.StringToHash("ComicDeathIndex");

    // ─── Unity Lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        _cc          = GetComponent<CharacterController>();
        _anim        = GetComponent<Animator>();
        _gameManager = GameManager.Instance;

        // CORREÇÃO (3): sem CharacterController não há jogo — registra erro
        // claro em vez de estourar NullReferenceException no primeiro Update.
        if (_cc == null)
        {
            Debug.LogError("[PlayerController] CharacterController não encontrado no Player.");
            return;
        }

        _defaultControllerHeight = _cc.height;
        _defaultControllerCenter = _cc.center;

        _targetX = LaneToWorldX(_currentLane);
    }

    private void Update()
    {
        if (State == PlayerState.Dead) return;
        if (_cc == null) return;

        // CORREÇÃO (2): se o GameManager ainda não existia no Awake,
        // tenta de novo aqui em vez de assumir que o jogo nunca começou.
        if (_gameManager == null)
            _gameManager = GameManager.Instance;

        if (_gameManager != null && _gameManager.CurrentState != GameManager.GameState.Playing) return;

        HandleInput();
        ApplyLateralMovement();
        ApplyGravityAndJump();
        HandleSlideTimer();
    }

    // ─── Input ────────────────────────────────────────────────────────────────
    private void HandleInput()
    {
        // ---- Touch ----
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            switch (t.phase)
            {
                case TouchPhase.Began:
                    _touchStart    = t.position;
                    _trackingTouch = true;
                    break;

                case TouchPhase.Ended when _trackingTouch:
                    Vector2 delta = t.position - _touchStart;
                    _trackingTouch = false;
                    ProcessSwipe(delta);
                    break;
            }
        }

        // ---- Keyboard (editor proxy) ----
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))  ShiftLane(-1);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) ShiftLane(+1);
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W))      TryJump();
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.LeftControl)) TrySlide();
    }

    private void ProcessSwipe(Vector2 delta)
    {
        if (delta.magnitude < swipeThreshold) return;

        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
        {
            // Horizontal swipe
            ShiftLane(delta.x > 0 ? +1 : -1);
        }
        else
        {
            // Vertical swipe
            if (delta.y > 0) TryJump();
            else             TrySlide();
        }
    }

    // ─── Lane ─────────────────────────────────────────────────────────────────
    private void ShiftLane(int direction)
    {
        if (State == PlayerState.Dead) return;
        _currentLane = Mathf.Clamp(_currentLane + direction, 0, 2);
        _targetX     = LaneToWorldX(_currentLane);
    }

    private float LaneToWorldX(int lane) => (lane - 1) * laneOffset;

    private void ApplyLateralMovement()
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(pos.x, _targetX, Time.deltaTime * laneSwitchSpeed);
        transform.position = pos;
    }

    // ─── Jump ─────────────────────────────────────────────────────────────────
    private void TryJump()
    {
        if (!_cc.isGrounded && State != PlayerState.Running) return;
        if (State == PlayerState.Sliding) EndSlide();

        _verticalVelocity = jumpForce;
        State = PlayerState.Jumping;
        SafeTrigger(AnimJump);
    }

    private void ApplyGravityAndJump()
    {
        if (_cc.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -2f; // Small grounding force
            if (State == PlayerState.Jumping)
                State = PlayerState.Running;
        }

        _verticalVelocity += gravity * Time.deltaTime;
        Vector3 forward   = Vector3.forward * (_gameManager != null ? _gameManager.PeristaticSpeed : 5f);
        Vector3 vertical  = Vector3.up * _verticalVelocity;
        _cc.Move((forward + vertical) * Time.deltaTime);
    }

    // ─── Slide ────────────────────────────────────────────────────────────────
    private void TrySlide()
    {
        if (State != PlayerState.Running) return;

        State      = PlayerState.Sliding;
        _slideTimer = slideDuration;
        SafeTrigger(AnimSlide);

        // Shrink collider
        _cc.height = slideHeight;
        _cc.center = new Vector3(_cc.center.x, slideHeight * 0.5f, _cc.center.z);
    }

    private void HandleSlideTimer()
    {
        if (State != PlayerState.Sliding) return;

        _slideTimer -= Time.deltaTime;
        if (_slideTimer <= 0f) EndSlide();
    }

    private void EndSlide()
    {
        State       = PlayerState.Running;
        _cc.height  = _defaultControllerHeight;
        _cc.center  = _defaultControllerCenter;
    }

    // ─── Death ────────────────────────────────────────────────────────────────
    /// <summary>Called by ComicDeathHandler or obstacle trigger.</summary>
    public void Die(int comicAnimIndex = 0)
    {
        if (State == PlayerState.Dead) return;

        State = PlayerState.Dead;
        SafeSetInteger(AnimComicDeath, comicAnimIndex);
        SafeTrigger(AnimDead);
    }

    // ─── Collision ───────────────────────────────────────────────────────────
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.gameObject.CompareTag("Obstacle"))
        {
            VariableManager.Instance?.RegisterCollision();
            ComicDeathHandler deathHandler = GetComponent<ComicDeathHandler>();
            deathHandler?.TriggerDeath();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Coin"))
        {
            VariableManager.Instance?.RegisterCoin();
            other.gameObject.SetActive(false); // Pooled — just hide it

            // CORREÇÃO (4): o contador do HUD nunca era atualizado durante
            // a partida. Atualiza com o total de moedas desta partida.
            if (VariableManager.Instance != null)
                HUDManager.Instance?.UpdateCoins(VariableManager.Instance.TotalCoinsCollected);
        }
    }

    // ─── Animator seguro ──────────────────────────────────────────────────────
    // CORREÇÃO (1): SetTrigger/SetInteger com parâmetro inexistente geram
    // erro no console ("Parameter ... does not exist"). Estas proteções
    // verificam o Animator e o parâmetro antes de chamar.

    private void SafeTrigger(int hash)
    {
        if (_anim == null || !HasParameter(hash)) return;
        _anim.SetTrigger(hash);
    }

    private void SafeSetInteger(int hash, int value)
    {
        if (_anim == null || !HasParameter(hash)) return;
        _anim.SetInteger(hash, value);
    }

    private bool HasParameter(int hash)
    {
        if (_anim == null) return false;
        foreach (AnimatorControllerParameter p in _anim.parameters)
        {
            if (p.nameHash == hash)
                return true;
        }
        return false;
    }
}
