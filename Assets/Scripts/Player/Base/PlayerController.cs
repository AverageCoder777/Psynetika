using UnityEngine;
using UnityEngine.Animations;

//Скрипты
[RequireComponent(typeof(PlayerDynSettings))]
[RequireComponent(typeof(PlayerCharacterManager))]
[RequireComponent(typeof(PlayerActions))]
[RequireComponent(typeof(PlayerHealth))]
[RequireComponent(typeof(PlayerMoving))]
[RequireComponent(typeof(PlayerAttack))]
[RequireComponent(typeof(SpellController))]

/*
Скрипт лишь владеет ссылками на кирпичики, из которых строится вся работа игрока. 
Сюда не стоит прямо реализовывать определенную логику, а лишь делегировать её для какого-то другого класса.
*/
public class PlayerController : MonoBehaviour
{
    private static readonly int XVelHash = Animator.StringToHash("XVel");
    #region Fields
    private static readonly int YVelHash = Animator.StringToHash("YVel");
    private PlayerMoving movement;
    private PlayerAttack attack;
    private PlayerHealth health;
    private PlayerStaticSettings settings;
    private PlayerDynSettings status;
    private SpellController spellController;
    private InteractionDetector interactionDetector;
    public bool debugMessages = false;
    private PlayerActions playerActions;
    private PlayerCharacterManager playerCharManager;
    private bool isVisibleToEnemies = true;

    #endregion
    #region Publlic Fields
    public PlayerAnimationEvents AnimEvents {get; private set;}
    public bool IsVisibleToEnemies => isVisibleToEnemies;
    public SpellController SpellController => spellController;
    public PlayerMoving Movement => movement;
    public PlayerAttack Attack => attack;
    public PlayerDynSettings Status => status;
    public PlayerCharacterManager PlayerCharManager { get => playerCharManager; set => playerCharManager = value; }
    #endregion
    #region State Machine Variables
    public StateMachine PlayerSM { get; set; }
    public IdleState IdleState { get; set; }
    public JumpingState JumpingState { get; set; }
    public CrouchingState CrouchingState { get; set; }
    public RollingState RollingState { get; set; }
    public FlyingState FlyingState { get; set; }
    public SwitchState SwitchState { get; set; }
    public HittingState HittingState { get; set; }
    public SpellCastState SpellCastState { get; set; }
    public SpellSlot PendingSpellSlot { get; set; }
    public WallState WallState { get; set; }
    public LadderState LadderState { get; set; }
    public RopeState RopeState { get; set; }
    public DyingState DyingState { get; set; }
    public GrabbedState GrabbedState { get; set; }
    #endregion
    #region Unity MonoBehaviour Callbacks
    void Awake()
    {
        settings = Resources.Load<PlayerStaticSettings>("PlayerDefaultSettings");
        status = GetComponent<PlayerDynSettings>();
        AnimEvents = GetComponentInChildren<PlayerAnimationEvents>();
        Debug.Log("Anim Events установлен в Controller: " + AnimEvents);
        playerActions = GetComponent<PlayerActions>();
        movement = GetComponent<PlayerMoving>();
        attack = GetComponent<PlayerAttack>();
        health = GetComponent<PlayerHealth>();
        spellController = GetComponent<SpellController>();
        interactionDetector = GetComponentInChildren<InteractionDetector>();
        playerCharManager = GetComponent<PlayerCharacterManager>();
    }

    private void Start()
    {
        PlayerSM = new StateMachine();
        new PlayerStateFactory().InitializeAllStates(this, PlayerSM, settings);
        PlayerSM.Initialize(IdleState);
    }

    private void OnEnable()
    {
        if (playerActions != null)
        {
            playerActions.OnInteract += OnInteractPerformed;
        }
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        if (playerActions != null)
        {
            playerActions.OnInteract -= OnInteractPerformed;
        }
        health.Died -= OnDied;
    }

    void Update()
    {
        PlayerSM.CurrentPlayerState.HandleInput();
        PlayerSM.CurrentPlayerState.LogicUpdate();
    }
    void FixedUpdate()
    {
        PlayerSM.CurrentPlayerState.PhysicsUpdate();
        playerCharManager.ActiveAnimator.SetFloat(YVelHash, movement.Rb.linearVelocity.y);
        playerCharManager.ActiveAnimator.SetFloat(XVelHash, movement.Rb.linearVelocity.x);
    }

    private void OnDied(PlayerCharacterType type)
    {
        PlayerSM.ChangeState(DyingState);
    }

    public void OnAttackAnimationEnded()
    {
        
    }

    private void OnInteractPerformed()
    {
        if (DialogueManager.HasInstance && DialogueManager.Instance.IsDialogueActive)
        {
            return;
        }

        // Схваченный герой ничего не может, а F бывает кнопкой QTE.
        if (PlayerSM != null && PlayerSM.CurrentPlayerState == GrabbedState)
        {
            return;
        }

        if (interactionDetector == null)
        {
            return;
        }

        IInteractable interactable = interactionDetector.GetClosestInteractable(transform.position);
        interactable?.Interact();
    }

    public void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Ladder") && PlayerSM.CurrentPlayerState == LadderState)
        {
            PlayerSM.ChangeState(FlyingState);
        }
    }

    #endregion
    #region Abilities functions
    public void DisableEnemyVisibility()
    {
        isVisibleToEnemies = false;
    }
    public void EnableEnemyVisibility()
    {
        isVisibleToEnemies = true;
    }
    #endregion
    #region Grab
    // Захват врагом (нейрончик на лице) с QTE. False — схватить нельзя: игрок мёртв или уже схвачен.
    public bool TryGrab(IPlayerGrabber grabber, QteSettings qte) => GrabbedState != null && GrabbedState.TryGrab(grabber, qte);

    // Захватчик отпускает игрока сам (погиб и т.п.) — без последствий для игрока.
    public void ReleaseGrab(IPlayerGrabber grabber) => GrabbedState?.Release(grabber);
    #endregion
}
