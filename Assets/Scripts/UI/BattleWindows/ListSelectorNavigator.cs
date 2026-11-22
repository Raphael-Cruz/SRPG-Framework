using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A vertical list with ONE selector (your "selector" image) that:
//  - starts on the first row when the window opens,
//  - moves up/down with W/S or the gamepad D-pad / left stick (hold to repeat), and only up/down.
//    The arrow keys belong to the camera and do nothing here,
//  - follows the mouse when it hovers a row,
//  - keeps the selected row visible by itself (no scrollbar, no mouse wheel),
//  - confirms with E / Enter / gamepad South (clicking a row with the mouse also works).
//
// If the container has no ScrollRect, one is built around it at runtime
// (ScrollView > Viewport > your container) so long lists can scroll.
public class ListSelectorNavigator : MonoBehaviour
{
    private const float FirstRepeatDelay = 0.35f;
    private const float RepeatInterval = 0.12f;
    private const float StickThreshold = 0.6f;

    private RectTransform selector;
    private ScrollRect scroll;
    private Action<int> onSelectionChanged;
    private Action<int> onConfirm;

    private readonly List<RectTransform> items = new List<RectTransform>();
    // What the selector centers on for each row: its frame (the visible box), else the row itself.
    private readonly List<RectTransform> anchors = new List<RectTransform>();
    private int index = -1;
    private bool active;
    private int beginFrame;

    private int heldDirection;
    private float nextRepeat;

    public int Index => index;

    // Content position when the list is at its top (first row selected).
    private float homeY;
    private float rowPitch;      // distance from one row to the next
    private int visibleRows = 1;   // how many rows fit in the visible area
    private int firstVisible;      // index of the first row in the visible window

    // Space above the first row, set by the window (applied to the list's layout group).
    public int TopPadding { get; set; } = -1;

    // ------------------------------------------------------------------
    // Public API
    // ------------------------------------------------------------------

    public void Begin(RectTransform selectorRect, Transform container, Scrollbar scrollbar,
                      Action<int> selectionChanged, Action<int> confirm, RectTransform listArea = null)
    {
        selector = selectorRect;
        onSelectionChanged = selectionChanged;
        onConfirm = confirm;

        scroll = EnsureScrollView(container as RectTransform, scrollbar, listArea);
        if (scroll != null && scroll.content != null && TopPadding >= 0)
        {
            LayoutGroup g = scroll.content.GetComponent<LayoutGroup>();
            if (g != null) g.padding.top = TopPadding;
        }
        active = true;
        beginFrame = Time.frameCount;
        heldDirection = 0;
    }

    // Call after the rows are created. Selects the first row (the cursor goes into the window).
    public void SetItems(List<RectTransform> rows)
    {
        items.Clear();
        items.AddRange(rows);
        index = -1;

        anchors.Clear();
        foreach (RectTransform r in items)
        {
            Image frame = SlotAutoBind.FindFrame(r);
            anchors.Add(frame != null ? frame.rectTransform : r);
        }

        if (selector != null)
        {
            selector.gameObject.SetActive(items.Count > 0);
            if (items.Count > 0) selector.SetAsLastSibling(); // drawn above the rows
        }

        if (items.Count > 0)
        {
            Canvas.ForceUpdateCanvases();
            TrimRowHeights();
            CenterRowsHorizontally();
            MeasureWindow();
            Select(0, true);
        }
    }

    // Puts the first row at the top edge of the visible area (the content may start anywhere).
    private void SnapToTop()
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null || items.Count == 0) return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        Canvas.ForceUpdateCanvases();

        Vector3[] corners = new Vector3[4];
        items[0].GetWorldCorners(corners);
        float rowTop = scroll.viewport.InverseTransformPoint(corners[1]).y;

        Vector2 pos = scroll.content.anchoredPosition;
        pos.y -= rowTop - scroll.viewport.rect.yMax;
        scroll.content.anchoredPosition = pos;
    }
    // A row's rectangle is often much taller than the frame drawn inside it, which shows up as a huge
    // vertical gap between skills. When the frame is not stretched with the row, the row is cut down
    // to the frame's height (plus the frame's own offset) so rows stack tightly.
    private void TrimRowHeights()
    {
        for (int i = 0; i < items.Count; i++)
        {
            RectTransform row = items[i];
            RectTransform frame = anchors[i];
            if (row == null || frame == null || frame == row) continue;

            bool stretchedVertically = !Mathf.Approximately(frame.anchorMin.y, frame.anchorMax.y);
            if (stretchedVertically) continue;

            float frameHeight = frame.rect.height * Mathf.Abs(frame.lossyScale.y / Mathf.Max(0.0001f, row.lossyScale.y));
            if (frameHeight <= 1f || row.rect.height <= frameHeight + 1f) continue;

            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, frameHeight);

            LayoutElement le = row.GetComponent<LayoutElement>();
            if (le == null) le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = frameHeight;
            le.preferredHeight = frameHeight;
            le.flexibleHeight = 0f;
        }
    }
    // The container's own left/right padding, so the centering correction can be redone each time.
    private LayoutGroup paddedGroup;
    private int basePadLeft, basePadRight;

    // Centers the VISIBLE frame of the rows in the list. A row's rectangle is often wider than the
    // frame drawn inside it, so centering the rectangle leaves the frame off to one side. This measures
    // where the frame really is and shifts the list with left/right padding until it is centered.
    private void CenterRowsHorizontally()
    {
        if (scroll == null || scroll.content == null || anchors.Count == 0) return;

        RectTransform content = scroll.content;
        LayoutGroup group = content.GetComponent<LayoutGroup>();
        if (group == null) return;

        if (paddedGroup != group)
        {
            paddedGroup = group;
            basePadLeft = group.padding.left;
            basePadRight = group.padding.right;
        }

        float shift = 0f; // padLeft - padRight

        for (int pass = 0; pass < 3; pass++)
        {
            group.padding.left = basePadLeft + Mathf.RoundToInt(Mathf.Max(0f, shift));
            group.padding.right = basePadRight + Mathf.RoundToInt(Mathf.Max(0f, -shift));
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            RectTransform frame = anchors[0];
            if (frame == null) return;

            Vector3 frameCenter = frame.TransformPoint(frame.rect.center);
            float frameX = content.InverseTransformPoint(frameCenter).x;
            float offCenter = content.rect.center.x - frameX; // > 0: the frame is left of center

            if (Mathf.Abs(offCenter) < 0.5f) break;
            shift += offCenter * 2f;
        }
    }

    public void End()
    {
        active = false;
        items.Clear();
        anchors.Clear();
        index = -1;
        if (selector != null) selector.gameObject.SetActive(false);
    }

    // Mouse hover: moves the selector without scrolling.
    public void SelectTransform(Transform row)
    {
        int i = items.FindIndex(r => r == row);
        if (i >= 0 && i != index) Select(i, false);
    }

    public void Select(int i, bool scrollToIt)
    {
        if (items.Count == 0) return;

        index = Mathf.Clamp(i, 0, items.Count - 1);
        if (scrollToIt) ShowIndex(index);

        onSelectionChanged?.Invoke(index);
    }

    // ------------------------------------------------------------------
    // Input
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!active || items.Count == 0) return;
        // The list owns the input while its window is open: GameplayBlocked is for the MAP (cutscenes, battle menu)
        // and can still be on here (e.g. the intro), so it must not freeze the list. Only a dialogue on screen pauses it.
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;

        int direction = ReadDirection();

        if (direction != 0)
        {
            bool fresh = direction != heldDirection;
            heldDirection = direction;

            if (fresh || Time.unscaledTime >= nextRepeat)
            {
                nextRepeat = Time.unscaledTime + (fresh ? FirstRepeatDelay : RepeatInterval);
                Select(index + direction, true);
            }
        }
        else
        {
            heldDirection = 0;
        }

        // Not on the frame the window opened: that Enter was the one that opened it.
        if (Time.frameCount > beginFrame && ConfirmPressed() && index >= 0)
            onConfirm?.Invoke(index);

        HandleMouse();
    }

    // The mouse moves the selector and clicks choose, with no component on the rows:
    // the pointer is tested against each row's rectangle.
    private void HandleMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        bool moved = mouse.delta.ReadValue().sqrMagnitude > 0.01f;
        bool click = mouse.leftButton.wasPressedThisFrame;
        if (!moved && !click) return;

        int hit = RowUnderPointer(mouse.position.ReadValue());
        if (hit < 0) return;

        if (hit != index) Select(hit, false);
        if (click) onConfirm?.Invoke(hit);
    }

    private int RowUnderPointer(Vector2 screenPoint)
    {
        // Only the part of the list that is visible can be hovered.
        if (scroll != null && scroll.viewport != null &&
            !RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, screenPoint, CameraFor(scroll.viewport)))
            return -1;

        for (int i = 0; i < items.Count; i++)
        {
            RectTransform row = items[i];
            if (row != null && row.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(row, screenPoint, CameraFor(row)))
                return i;
        }
        return -1;
    }

    private static Camera CameraFor(RectTransform rt)
    {
        Canvas canvas = rt.GetComponentInParent<Canvas>();
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
    }

    // -1 = up, +1 = down (the list grows downward), 0 = none. Held keys repeat.
    private static int ReadDirection()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool up = false, down = false;

        if (kb != null)
        {
            up |= kb.wKey.isPressed;
            down |= kb.sKey.isPressed;
        }

        if (pad != null)
        {
            up |= pad.dpad.up.isPressed || pad.leftStick.y.ReadValue() > StickThreshold;
            down |= pad.dpad.down.isPressed || pad.leftStick.y.ReadValue() < -StickThreshold;
        }

        if (up == down) return 0;
        return up ? -1 : 1;
    }

    private static bool ConfirmPressed()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        return (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
               (pad != null && pad.buttonSouth.wasPressedThisFrame);
    }

    // ------------------------------------------------------------------
    // Selector placement and scrolling
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (!active || selector == null || index < 0 || index >= items.Count) return;

        RectTransform row = items[index];
        if (row == null) return;

        // Center the selector on the row's frame.
        RectTransform anchor = index < anchors.Count && anchors[index] != null ? anchors[index] : row;
        Vector3 center = anchor.TransformPoint(anchor.rect.center);
        Vector3 selectorCenter = selector.TransformPoint(selector.rect.center);
        selector.position += center - selectorCenter;

        // Hide it when the row is scrolled out of the visible area.
        if (scroll != null && scroll.viewport != null)
        {
            Vector3[] r = new Vector3[4];
            Vector3[] v = new Vector3[4];
            row.GetWorldCorners(r);
            scroll.viewport.GetWorldCorners(v);

            bool visible = r[1].y >= v[0].y && r[0].y <= v[1].y;
            if (selector.gameObject.activeSelf != visible) selector.gameObject.SetActive(visible);
        }
    }

    // The list shows a fixed WINDOW of rows. Scrolling is deterministic (no drifting): the content
    // position is always  home + firstVisible * rowPitch,  so going down and back up returns exactly.
    private void MeasureWindow()
    {
        firstVisible = 0;
        if (scroll == null || scroll.content == null || scroll.viewport == null || items.Count == 0) return;

        // The list is built top-anchored, so its starting position is y = 0. Reset it: on a re-open the
        // content still holds the scroll offset of the previous time.
        homeY = 0f;
        Vector2 start = scroll.content.anchoredPosition;
        scroll.content.anchoredPosition = new Vector2(start.x, homeY);
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

        Vector3[] c0 = new Vector3[4];
        items[0].GetWorldCorners(c0);
        float top0 = scroll.content.InverseTransformPoint(c0[1]).y;
        float height = top0 - scroll.content.InverseTransformPoint(c0[0]).y;

        if (items.Count > 1)
        {
            Vector3[] c1 = new Vector3[4];
            items[1].GetWorldCorners(c1);
            rowPitch = top0 - scroll.content.InverseTransformPoint(c1[1]).y;
        }
        else rowPitch = height;

        if (rowPitch < 1f) rowPitch = Mathf.Max(1f, height);

        // Space for rows = viewport height minus the space above the first row.
        Vector3[] vp = new Vector3[4];
        scroll.viewport.GetWorldCorners(vp);
        float viewTopInContent = scroll.content.InverseTransformPoint(vp[1]).y;
        float viewHeight = viewTopInContent - scroll.content.InverseTransformPoint(vp[0]).y;
        float rowsTopOffset = viewTopInContent - top0; // gap between the viewport top and the first row

        visibleRows = Mathf.Max(1, Mathf.FloorToInt((viewHeight - rowsTopOffset + 0.5f) / rowPitch));
        ApplyWindow();
    }

    private void ShowIndex(int i)
    {
        if (scroll == null || scroll.content == null || rowPitch <= 0f) return;

        if (i < firstVisible) firstVisible = i;
        else if (i > firstVisible + visibleRows - 1) firstVisible = i - visibleRows + 1;

        firstVisible = Mathf.Clamp(firstVisible, 0, Mathf.Max(0, items.Count - visibleRows));
        ApplyWindow();
    }

    private void ApplyWindow()
    {
        if (scroll == null || scroll.content == null) return;

        Vector2 pos = scroll.content.anchoredPosition;
        pos.y = homeY + firstVisible * rowPitch;
        scroll.velocity = Vector2.zero;
        scroll.content.anchoredPosition = pos;
    }
    // ------------------------------------------------------------------
    // ScrollRect (built when the container doesn't have one)
    // ------------------------------------------------------------------

    private static ScrollRect EnsureScrollView(RectTransform content, Scrollbar scrollbar, RectTransform area)
    {
        if (content == null) return null;

        ScrollRect existing = content.GetComponentInParent<ScrollRect>(true);

        if (existing != null && existing.content != null)
        {
            ConfigureContent(existing.content);
            LockScrolling(existing, scrollbar);
            return existing;
        }

        // Build  ScrollView > Viewport > content  in place of the container.
        // With a List Area the visible window of the list is that rectangle; otherwise the container's own.
        RectTransform shape = area != null ? area : content;
        Transform parent = shape.parent;
        int sibling = shape.GetSiblingIndex() + (area != null ? 1 : 0);

        GameObject svGo = new GameObject(content.name + "_ScrollView", typeof(RectTransform), typeof(ScrollRect));
        RectTransform sv = svGo.GetComponent<RectTransform>();
        sv.SetParent(parent, false);
        sv.SetSiblingIndex(sibling);
        sv.anchorMin = shape.anchorMin;
        sv.anchorMax = shape.anchorMax;
        sv.pivot = shape.pivot;
        sv.anchoredPosition = shape.anchoredPosition;
        sv.sizeDelta = shape.sizeDelta;

        GameObject vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        RectTransform vp = vpGo.GetComponent<RectTransform>();
        vp.SetParent(sv, false);
        vp.anchorMin = Vector2.zero;
        vp.anchorMax = Vector2.one;
        vp.offsetMin = Vector2.zero;
        vp.offsetMax = Vector2.zero;
        Image vpImage = vpGo.GetComponent<Image>();
        vpImage.color = new Color(0f, 0f, 0f, 0f); // invisible, but lets the wheel scroll over empty space

        content.SetParent(vp, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, content.sizeDelta.y);

        ScrollRect sr = svGo.GetComponent<ScrollRect>();
        sr.viewport = vp;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        ConfigureContent(content);
        LockScrolling(sr, scrollbar);

        return sr;
    }

    // Rows stack top to bottom and the content grows with them.
    private static void ConfigureContent(RectTransform content)
    {
        if (content.GetComponent<LayoutGroup>() == null)
        {
            VerticalLayoutGroup v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = false;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
        }

        // Rows are centered horizontally in the list (no manual left padding needed).
        LayoutGroup group = content.GetComponent<LayoutGroup>();
        if (group != null)
            group.childAlignment = TextAnchor.UpperCenter;

        if (content.GetComponent<ContentSizeFitter>() == null)
        {
            ContentSizeFitter f = content.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        }
    }

    // The list moves only with the selector: no mouse wheel, no dragging, no scrollbar.
    private static void LockScrolling(ScrollRect sr, Scrollbar scrollbar)
    {
        sr.verticalScrollbar = null;
        sr.scrollSensitivity = 0f;
        sr.inertia = false;
        sr.enabled = false; // the content is moved by ApplyWindow (it only sets the position)

        if (scrollbar != null && scrollbar.gameObject.activeSelf) scrollbar.gameObject.SetActive(false);
        if (sr.verticalScrollbar != null) sr.verticalScrollbar.gameObject.SetActive(false);
    }
}