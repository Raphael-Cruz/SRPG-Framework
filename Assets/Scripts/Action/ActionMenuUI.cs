using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ActionMenuUI : MonoBehaviour
{
    public static ActionMenuUI Instance { get; private set; }

    [Header("Frames Visuais")]
    [Tooltip("O frame visual próprio do Side Action Menu.")]
    [SerializeField] private GameObject sideMenuPanel;

    [Tooltip("O frame visual próprio exclusivo do botão de Confirmar Movimento.")]
    [SerializeField] private GameObject confirmPanel;

    [Header("Modo de Ação (Move/Attack/Skill/Wait)")]
    [Tooltip("O grupo que contém os botões de ação.")]
    [SerializeField] private GameObject actionButtonsGroup;
    [SerializeField] private Button moveButton;
    [SerializeField] private Button attackButton;
    [SerializeField] private Button skillButton;
    [SerializeField] private Button waitButton;

    [Header("Modo de Confirmação (Confirm Movement)")]
    [Tooltip("O grupo que contém o botão de confirmar movimento.")]
    [SerializeField] private GameObject confirmButtonGroup;
    [SerializeField] private Button confirmButton;

    private Unit currentUnit;

    public bool IsOpen => (actionButtonsGroup != null && actionButtonsGroup.activeSelf) ||
                          (confirmButtonGroup != null && confirmButtonGroup.activeSelf) ||
                          (sideMenuPanel != null && sideMenuPanel.activeSelf) ||
                          (confirmPanel != null && confirmPanel.activeSelf);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Garante que tudo começa desligado
        if (sideMenuPanel != null) sideMenuPanel.SetActive(false);
        if (confirmPanel != null) confirmPanel.SetActive(false);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(false);

        // Botões de Ação → chamam o ActionMenuController
        moveButton.onClick.AddListener(() => ActionMenuController.Instance.SelectMove());
        attackButton.onClick.AddListener(() => ActionMenuController.Instance.SelectAttack());
        if (skillButton != null)
            skillButton.onClick.AddListener(() => ActionMenuController.Instance.SelectSkill());
        waitButton.onClick.AddListener(() => ActionMenuController.Instance.SelectWait());

        // Botão de Confirmar Movimento → chama o ActionMenuController
        if (confirmButton != null)
            confirmButton.onClick.AddListener(() => ActionMenuController.Instance.ConfirmMovement());
    }

    private void OnDestroy()
    {
        moveButton.onClick.RemoveAllListeners();
        attackButton.onClick.RemoveAllListeners();
        if (skillButton != null) skillButton.onClick.RemoveAllListeners();
        waitButton.onClick.RemoveAllListeners();
        if (confirmButton != null) confirmButton.onClick.RemoveAllListeners();
    }

    // =========================================================
    // MODO AÇÃO: Mostra Move / Attack / Skill / Wait + Frame do Side Menu
    // =========================================================
    public void ShowActions(Unit unit)
    {
        currentUnit = unit;

        if (!gameObject.activeSelf) gameObject.SetActive(true);

        // Desliga o modo de confirmação
        if (confirmPanel != null) confirmPanel.SetActive(false);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(false);

        // Liga o Side Menu e seus botões
        if (sideMenuPanel != null) sideMenuPanel.SetActive(true);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(true);

        RefreshAvailability();
        FocusFirstAvailableButton();
    }

    // =========================================================
    // MODO CONFIRMAÇÃO: Mostra apenas o botão de Confirm + Frame Próprio de Confirmação
    // =========================================================
    public void ShowConfirm()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        // Desliga o Side Menu e seus botões
        if (sideMenuPanel != null) sideMenuPanel.SetActive(false);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);

        // Liga o painel exclusivo de confirmação e seu botão
        if (confirmPanel != null) confirmPanel.SetActive(true);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(true);

        if (confirmButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
    }

    // =========================================================
    // ESCONDE TUDO
    // =========================================================
    public void Hide()
    {
        currentUnit = null;

        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(false);
        if (sideMenuPanel != null) sideMenuPanel.SetActive(false);
        if (confirmPanel != null) confirmPanel.SetActive(false);

        ClearFocusIfOwnedByThisMenu();
    }

    // =========================================================
    // Helpers internos
    // =========================================================
    private void RefreshAvailability()
    {
        if (currentUnit == null) return;

        moveButton.interactable = currentUnit.CanMove;
        attackButton.interactable = currentUnit.CanAct;

        if (skillButton != null)
            skillButton.interactable = false; // Placeholder até o sistema de skills

        waitButton.interactable = true;
    }

    private void FocusFirstAvailableButton()
    {
        if (EventSystem.current == null) return;

        Button target =
            moveButton.interactable   ? moveButton   :
            attackButton.interactable ? attackButton  :
            waitButton;

        EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    private void ClearFocusIfOwnedByThisMenu()
    {
        if (EventSystem.current == null) return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }
}
