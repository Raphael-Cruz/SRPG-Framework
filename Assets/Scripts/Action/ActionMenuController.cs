using UnityEngine;

public class ActionMenuController : MonoBehaviour
{
    public static ActionMenuController Instance { get; private set; }

    /// <summary>Frame of the last pick in this menu. The same click / confirm must not also land on the battlefield
    /// (the menu hides at once, so the press fell through to the unit under it and reopened the menu: Move did nothing).</summary>
    public static int LastPickFrame = -10;
    public static bool PickedJustNow => Time.frameCount - LastPickFrame <= 1;

    [SerializeField] private ActionMenuUI menuUI;

    private Unit currentUnit;

    private void Awake()
    {
        if (Instance != null && Instance != this) 
        { 
            Destroy(gameObject); 
            return; 
        }
        Instance = this;
    }

    private void Start()
    {
        SubscribeMovementEvents();
    }

    private void SubscribeMovementEvents()
    {
        UnitMovementController moveCtrl = UnitMovementController.Instance;
        if (moveCtrl == null)
            moveCtrl = FindObjectOfType<UnitMovementController>();

        if (moveCtrl != null)
        {
            moveCtrl.OnPreviewStarted -= HandlePreviewStarted;
            moveCtrl.OnPreviewStarted += HandlePreviewStarted;

            moveCtrl.OnPreviewEnded -= HandlePreviewEnded;
            moveCtrl.OnPreviewEnded += HandlePreviewEnded;
            Debug.Log("[ActionMenuController] Subscribed to UnitMovementController preview events successfully.");
        }
        else
        {
            Debug.LogWarning("[ActionMenuController] UnitMovementController not found during Start!");
        }
    }

    private void OnDestroy()
    {
        if (UnitMovementController.Instance != null)
        {
            UnitMovementController.Instance.OnPreviewStarted -= HandlePreviewStarted;
            UnitMovementController.Instance.OnPreviewEnded -= HandlePreviewEnded;
        }
    }

    // Mostra os botões de ação normais (Move, Attack, Skill, Wait)
    public void Show(Unit unit)
    {
        currentUnit = unit;
        menuUI?.ShowActions(unit);
    }

    // Mostra apenas o botão de confirmar o movimento dentro da mesma moldura com as engrenagens
    public void ShowConfirm()
    {
        Debug.Log("[ActionMenuController] ShowConfirm requested.");
        if (menuUI == null)
        {
            Debug.LogError("[ActionMenuController] menuUI is NULL! Assign it in Inspector.");
            return;
        }
        menuUI.ShowConfirm();
    }

    public void Hide()
    {
        currentUnit = null;
        menuUI?.Hide();
    }

    private void HandlePreviewStarted(Unit unit)
    {
        Debug.Log($"[ActionMenuController] HandlePreviewStarted received for unit: {unit?.name}");
        currentUnit = unit;
        ShowConfirm();
    }

    private void HandlePreviewEnded()
    {
        // Se a preview acabou por cancelamento ou confirmação, fecha o modo de confirmação
        Hide();
    }

    public void ConfirmMovement()
    {
        if (UnitMovementController.Instance != null)
        {
            UnitMovementController.Instance.ConfirmMove();
        }
    }

    public void SelectMove()
    {
        if (currentUnit == null) return;
        LastPickFrame = Time.frameCount;
        UnitActionController.Instance.StartMoveFromMenu();
    }

    public void SelectAttack()
    {
        if (currentUnit == null) return;
        LastPickFrame = Time.frameCount;
        UnitActionController.Instance.StartAttack();
    }

    public void SelectSkill()
    {
        if (currentUnit == null) return;
        LastPickFrame = Time.frameCount;
        UnitActionController.Instance.OpenSkills();
    }

    public void SelectItem()
    {
        if (currentUnit == null) return;
        LastPickFrame = Time.frameCount;
        UnitActionController.Instance.OpenItems();
    }

    public void SelectWait()
    {
        if (currentUnit == null) return;
        LastPickFrame = Time.frameCount;
        UnitActionController.Instance.FinishTurn();
    }
}
