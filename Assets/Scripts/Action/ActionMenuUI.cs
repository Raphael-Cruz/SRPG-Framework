using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ActionMenuUI : MonoBehaviour
{
    public static ActionMenuUI Instance { get; private set; }

    /// <summary>The side action menu's panel (the battle menu opens at the same place).</summary>
    public RectTransform SideMenuRect => sideMenuPanel != null ? sideMenuPanel.transform as RectTransform : null;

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
    [Tooltip("Opcional: botão que abre a janela de itens.")]
    [SerializeField] private Button itemButton;

    [Header("Modo de Confirmação (Confirm Movement)")]
    [Tooltip("O grupo que contém o botão de confirmar movimento.")]
    [SerializeField] private GameObject confirmButtonGroup;
    [SerializeField] private Button confirmButton;

    [Header("Foco ao abrir")]
    [Tooltip("DESLIGADO (padrão): ao abrir o menu nenhum botão aparece selecionado/destacado; o destaque só aparece " +
             "quando o mouse passa por cima. LIGADO: o primeiro botão disponível já abre selecionado (útil para joystick/teclado).")]
    [SerializeField] private bool autoSelectOnOpen = false;

    [Header("Navegação por teclado / joystick")]
    [Tooltip("Imagem do seletor do menu lateral (como a das janelas). W/S ou D-pad/analógico esquerdo movem, " +
             "Enter/A confirma. Sem seletor o menu ainda navega, mas não mostra onde está.")]
    [SerializeField] private Image selector;

    private Unit currentUnit;
    private int menuIndex = -1;
    // the cursor starts on: the action last chosen by this unit (e.g. back from the Skill window), else the first one available
    private Button lastChosen;
    private Unit lastChosenUnit;
    private Button pendingFocus;
    private Vector2Int lastDir;
    private float nextRepeat;
    private int shownFrame;

    // True while the side action menu or a Skill/Item window is open: W A S D then belong to them,
    // not to the grid cursor.
    public bool IsNavigatingMenus =>
        (actionButtonsGroup != null && actionButtonsGroup.activeSelf) ||
        (SkillWindowUI.Find() != null && SkillWindowUI.Find().IsOpen) ||
        (ItemWindowUI.Find() != null && ItemWindowUI.Find().IsOpen);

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
        Button[] remember = { moveButton, attackButton, skillButton, itemButton, waitButton };
        foreach (Button rb in remember)
        {
            if (rb == null) continue;
            Button captured = rb;
            rb.onClick.AddListener(() => { lastChosen = captured; lastChosenUnit = currentUnit; UiSounds.Confirm(); });
        }
        moveButton.onClick.AddListener(() => ActionMenuController.Instance.SelectMove());
        attackButton.onClick.AddListener(() => ActionMenuController.Instance.SelectAttack());
        if (skillButton != null)
            skillButton.onClick.AddListener(() => ActionMenuController.Instance.SelectSkill());
        waitButton.onClick.AddListener(() => ActionMenuController.Instance.SelectWait());
        if (itemButton != null)
            itemButton.onClick.AddListener(() => ActionMenuController.Instance.SelectItem());

        // Botão de Confirmar Movimento → chama o ActionMenuController
        if (confirmButton != null)
            confirmButton.onClick.AddListener(() => { UiSounds.Confirm(); ActionMenuController.Instance.ConfirmMovement(); });
    }

    private void OnDestroy()
    {
        moveButton.onClick.RemoveAllListeners();
        attackButton.onClick.RemoveAllListeners();
        if (skillButton != null) skillButton.onClick.RemoveAllListeners();
        if (itemButton != null) itemButton.onClick.RemoveAllListeners();
        waitButton.onClick.RemoveAllListeners();
        if (confirmButton != null) confirmButton.onClick.RemoveAllListeners();
    }

    // =========================================================
    // MODO AÇÃO: Mostra Move / Attack / Skill / Wait + Frame do Side Menu
    // =========================================================
    public void ShowActions(Unit unit)
    {
        currentUnit = unit;

        // Limpa qualquer seleção antiga ANTES de ligar os botões, para nenhum deles abrir "selecionado".
        ClearSelection();

        if (!gameObject.activeSelf) gameObject.SetActive(true);

        // Desliga o modo de confirmação
        if (confirmPanel != null) confirmPanel.SetActive(false);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(false);

        // Liga o Side Menu e seus botões
        if (sideMenuPanel != null) sideMenuPanel.SetActive(true);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(true);

        RefreshAvailability();

        menuIndex = -1;
        shownFrame = Time.frameCount;
        HideSelector();

        if (lastChosenUnit != unit) { lastChosen = null; lastChosenUnit = null; }
        pendingFocus = (lastChosen != null && lastChosen.interactable) ? lastChosen : FirstAvailable();

        if (autoSelectOnOpen)
            FocusFirstAvailableButton();
    }

    // =========================================================
    // NavegaÃ§Ã£o: W/S (ou D-pad / analÃ³gico esquerdo) move o seletor, Enter / A confirma.
    // =========================================================
    private void Update()
    {
        // Movement confirmation: the Confirm button is lit and selected right away, Enter / A presses it
        if (confirmButtonGroup != null && confirmButtonGroup.activeInHierarchy && confirmButton != null)
        {
            if (InputManager.Instance != null && InputManager.Instance.GameplayBlocked) return;
            ClearFocusIfOwnedByThisMenu();                 // no double press through the EventSystem's Submit
            UpdateSelector(confirmButton);
            var cv = confirmButton.GetComponent<MenuButtonVisual>();
            if (cv != null) cv.SetFocused(true);
            if (Time.frameCount > shownFrame && confirmButton.interactable && ConfirmPressed())
                confirmButton.onClick.Invoke();
            return;
        }

        if (actionButtonsGroup == null || !actionButtonsGroup.activeInHierarchy) return;
        if (InputManager.Instance != null && InputManager.Instance.GameplayBlocked) return;

        // Os atalhos do EventSystem (Enter = Submit) nÃ£o podem disparar o botÃ£o por conta prÃ³pria.
        ClearFocusIfOwnedByThisMenu();

        // Com uma janela de skill/item aberta, ela Ã© quem recebe W/S e Enter.
        bool windowOpen = (SkillWindowUI.Find() != null && SkillWindowUI.Find().IsOpen) ||
                          (ItemWindowUI.Find() != null && ItemWindowUI.Find().IsOpen);
        if (windowOpen) { HideSelector(); UnfocusAll(); return; }

        System.Collections.Generic.List<Button> buttons = ActionButtons();
        if (buttons.Count == 0) return;

        // back from a window (or just opened): put the cursor on the remembered / first available action
        if (pendingFocus == null && menuIndex < 0 && lastChosen != null && lastChosenUnit == currentUnit && lastChosen.interactable)
            pendingFocus = lastChosen;
        if (pendingFocus != null)
        {
            int i = buttons.IndexOf(pendingFocus);
            if (i < 0) i = buttons.IndexOf(FirstAvailable());
            if (i >= 0) menuIndex = i;
            pendingFocus = null;
        }

        int dir = ReadVertical();
        if (dir != 0)
        {
            Vector2Int d = new Vector2Int(0, dir);
            bool fresh = d != lastDir;
            lastDir = d;

            if (fresh || Time.unscaledTime >= nextRepeat)
            {
                nextRepeat = Time.unscaledTime + (fresh ? 0.35f : 0.12f);
                int before = menuIndex;
                menuIndex = NextIndex(buttons, menuIndex, -dir); // W (dir +1) goes up the list
                if (menuIndex != before) UiSounds.UpDown();
            }
        }
        else
        {
            lastDir = Vector2Int.zero;
        }

        if (menuIndex >= buttons.Count) menuIndex = -1;
        UpdateSelector(menuIndex >= 0 ? buttons[menuIndex] : null);
        // the same glow + scale the mouse hover gives (MenuButtonVisual)
        for (int i = 0; i < buttons.Count; i++)
        {
            var v = buttons[i] != null ? buttons[i].GetComponent<MenuButtonVisual>() : null;
            if (v != null) v.SetFocused(i == menuIndex);
        }
        // buttons that left the list (disabled / hidden) keep no focus glow
        foreach (Button b in new[] { moveButton, attackButton, skillButton, itemButton, waitButton })
        {
            if (b == null || buttons.Contains(b)) continue;
            var v = b.GetComponent<MenuButtonVisual>();
            if (v != null) v.SetFocused(false);
        }

        // Never confirm on the same frame the menu opened (that Enter belonged to the grid).
        if (menuIndex >= 0 && Time.frameCount > shownFrame && ConfirmPressed())
        {
            Button b = buttons[menuIndex];
            if (b != null && b.interactable) b.onClick.Invoke();
        }
    }

    // The visible, usable buttons ordered from the top of the screen down.
    private System.Collections.Generic.List<Button> ActionButtons()
    {
        var list = new System.Collections.Generic.List<Button>();
        Button[] all = { moveButton, attackButton, skillButton, itemButton, waitButton };
        foreach (Button b in all)
            if (b != null && b.gameObject.activeInHierarchy && b.interactable) list.Add(b);

        list.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
        return list;
    }

    // step +1 = next lower button, -1 = next higher one. The first press from "nothing" picks the top one.
    // The list wraps around: up from the first (Move) goes to the last (Wait), down from the last goes to the first.
    private static int NextIndex(System.Collections.Generic.List<Button> buttons, int current, int step)
    {
        if (current < 0) return 0;
        if (buttons.Count == 0) return -1;
        int n = buttons.Count;
        return ((current + step) % n + n) % n;
    }

    private static int ReadVertical()
    {
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
        bool up = false, down = false;

        if (kb != null) { up |= kb.wKey.isPressed; down |= kb.sKey.isPressed; }
        if (pad != null)
        {
            up |= pad.dpad.up.isPressed || pad.leftStick.y.ReadValue() > 0.6f;
            down |= pad.dpad.down.isPressed || pad.leftStick.y.ReadValue() < -0.6f;
        }

        if (up == down) return 0;
        return up ? 1 : -1;
    }

    private static bool ConfirmPressed()
    {
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
        return (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
               (pad != null && pad.buttonSouth.wasPressedThisFrame);
    }

    private void UpdateSelector(Button target)
    {
        if (selector == null) return;
        if (target == null) { HideSelector(); return; }

        if (!selector.gameObject.activeSelf) selector.gameObject.SetActive(true);
        selector.transform.SetAsLastSibling();

        RectTransform rt = (RectTransform)target.transform;
        Vector3 center = rt.TransformPoint(rt.rect.center);
        Vector3 selectorCenter = selector.rectTransform.TransformPoint(selector.rectTransform.rect.center);
        selector.rectTransform.position += center - selectorCenter;
    }

    private void HideSelector()
    {
        if (selector != null && selector.gameObject.activeSelf) selector.gameObject.SetActive(false);
    }

    // =========================================================
    // MODO CONFIRMAÇÃO: Mostra apenas o botão de Confirm + Frame Próprio de Confirmação
    // =========================================================
    public void ShowConfirm()
    {
        ClearSelection();

        if (!gameObject.activeSelf) gameObject.SetActive(true);

        // Desliga o Side Menu e seus botões
        if (sideMenuPanel != null) sideMenuPanel.SetActive(false);
        if (actionButtonsGroup != null) actionButtonsGroup.SetActive(false);

        // Liga o painel exclusivo de confirmação e seu botão
        if (confirmPanel != null) confirmPanel.SetActive(true);
        if (confirmButtonGroup != null) confirmButtonGroup.SetActive(true);

        shownFrame = Time.frameCount;                  // the press that ended the move is not the confirm
    }

    // =========================================================
    // ESCONDE TUDO
    // =========================================================
    public void Hide()
    {
        currentUnit = null;
        menuIndex = -1;
        HideSelector(); UnfocusAll();

        // Fecha as janelas de skill/item junto com o menu.
        SkillWindowUI.Find()?.Close();
        ItemWindowUI.Find()?.Close();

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
            skillButton.interactable = currentUnit.CanAct || currentUnit.CanStillUseSelfBuff;   // a self-buff needs no action

        if (itemButton != null)
            itemButton.interactable = currentUnit.CanAct;

        waitButton.interactable = true;
    }

    private void UnfocusAll()
    {
        Button[] all = { moveButton, attackButton, skillButton, itemButton, waitButton, confirmButton };
        foreach (Button b in all)
        {
            var v = b != null ? b.GetComponent<MenuButtonVisual>() : null;
            if (v != null) v.SetFocused(false);
        }
    }

    private Button FirstAvailable()
    {
        Button[] all = { moveButton, attackButton, skillButton, itemButton, waitButton };
        foreach (Button b in all)
            if (b != null && b.interactable && b.gameObject.activeInHierarchy) return b;
        return waitButton;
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

    private static void ClearSelection()
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void ClearFocusIfOwnedByThisMenu()
    {
        if (EventSystem.current == null) return;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }
}
