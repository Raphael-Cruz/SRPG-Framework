using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The QUEST COMPLETE window: shown when a quest WITH rewards (gold / items) is completed (QuestLog.Rewarded) - quests
/// without rewards (e.g. "meet Mads at the gate") only get the small toast. The gilded title catches the light like the
/// victory screen's (TextGoldShine) with a golden halo behind it; the rewards are listed with their icons; CONFIRM
/// (E / Enter / click / pad A) closes it. It waits until no talk, black screen or loading screen is in front.
/// The look is the prefab Resources/UI/Quests/QuestComplete (made by BuildHierarchy; edit it freely - parts are found
/// by name: Dim, Panel, Panel/Halo, Panel/TitleShadow, Panel/Title, Panel/Subtitle, Panel/RewardsLabel, Panel/Rewards,
/// Panel/Rewards/Reward (template: Icon + Amount), Panel/Confirm (+ Label)).
/// </summary>
public class QuestCompleteUI : MonoBehaviour
{
    static readonly LocalizedText TTitle = new LocalizedText("QUEST COMPLETE", "MISSÃO CONCLUÍDA");
    static readonly LocalizedText TSub = new LocalizedText("Your efforts have been rewarded.", "Seus esforços foram recompensados.");
    static readonly LocalizedText TRewards = new LocalizedText("REWARDS", "RECOMPENSAS");
    static readonly LocalizedText TConfirm = new LocalizedText("CONFIRM", "CONFIRMAR");
    static readonly LocalizedText TGold = new LocalizedText("{0} Gold", "{0} de Ouro");

    public Sprite goldIcon;
    public float fadeSeconds = 0.35f;

    static QuestCompleteUI _inst;
    readonly Queue<QuestData> _queue = new Queue<QuestData>();
    readonly List<GameObject> _spawned = new List<GameObject>();
    CanvasGroup _group;
    RectTransform _panel;
    Image _halo;
    TMP_Text _title, _shadow, _sub, _rewardsLabel, _confirmLabel;
    TextGoldShine _shine;
    Transform _rewards; GameObject _rewardTemplate;
    Button _confirm;
    bool _running, _clicked;

    public static bool IsOpen => _inst != null && _inst._running;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        QuestLog.Rewarded -= Show;
        QuestLog.Rewarded += Show;
    }

    public static void Show(QuestData q)
    {
        if (q == null) return;
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Quests/QuestComplete");
            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("QuestComplete", typeof(RectTransform), typeof(QuestCompleteUI));
            go.name = "QuestComplete";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<QuestCompleteUI>();
            if (prefab == null) _inst.BuildHierarchy(null, null);
            _inst.Bind();
        }
        _inst._queue.Enqueue(q);
        if (!_inst._running) _inst.StartCoroutine(_inst.Run());
    }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _panel = transform.Find("Panel") as RectTransform;
        _halo = transform.Find("Panel/Halo")?.GetComponent<Image>();
        _title = transform.Find("Panel/Title")?.GetComponent<TMP_Text>();
        _shadow = transform.Find("Panel/TitleShadow")?.GetComponent<TMP_Text>();
        _sub = transform.Find("Panel/Subtitle")?.GetComponent<TMP_Text>();
        _rewardsLabel = transform.Find("Panel/RewardsLabel")?.GetComponent<TMP_Text>();
        _rewards = transform.Find("Panel/Rewards");
        _rewardTemplate = transform.Find("Panel/Rewards/Reward")?.gameObject;
        _confirm = transform.Find("Panel/Confirm")?.GetComponent<Button>();
        _confirmLabel = transform.Find("Panel/Confirm/Label")?.GetComponent<TMP_Text>();
        if (_title != null) _shine = _title.GetComponent<TextGoldShine>();
        if (_rewardTemplate != null) _rewardTemplate.SetActive(false);
        if (_confirm != null) _confirm.onClick.AddListener(() => _clicked = true);
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    // nothing else is covering the screen or taking the keys
    static bool Busy()
    {
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        if (SceneFader.IsCovering || LoadingScreen.IsShowing || SceneVisit.Busy) return true;
        if (UIFocus.AnyOpen || ConfirmPopupUI.IsOpen) return true;
        return false;
    }

    IEnumerator Run()
    {
        _running = true;
        while (_queue.Count > 0)
        {
            QuestData q = _queue.Dequeue();
            for (float settle = 0f; settle < 0.6f; settle = Busy() ? 0f : settle + Time.unscaledDeltaTime) yield return null;

            Fill(q);
            UIFocus.Push(this);
            UiSounds.Confirm();
            if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
            if (_shine != null) _shine.SweepNow();
            StartCoroutine(HaloPulse());
            // in: fade + a little pop
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / fadeSeconds;
                if (_group != null) _group.alpha = k;
                if (_panel != null) _panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(k));
                yield return null;
            }
            if (_group != null) _group.alpha = 1f;
            if (_panel != null) _panel.localScale = Vector3.one;

            // presses made while it came in do not close it
            for (float g = 0f; g < 0.5f; g += Time.unscaledDeltaTime) { GameInput.TakeConfirm(); yield return null; }
            _clicked = false;
            float pulse = 0f;
            while (!_clicked && !GameInput.ConfirmDown)   // read directly: another system may have 'taken' the press this frame
            {
                pulse += Time.unscaledDeltaTime;
                if (_confirmLabel != null) _confirmLabel.color = Color.Lerp(new Color(0.93f, 0.84f, 0.62f), new Color(1f, 0.95f, 0.75f), 0.5f + 0.5f * Mathf.Sin(pulse * 3.5f));
                yield return null;
            }
            GameInput.TakeConfirm();
            UiSounds.Confirm();
            if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { if (_group != null) _group.alpha = 1f - t / fadeSeconds; yield return null; }
            if (_group != null) _group.alpha = 0f;
            UIFocus.Pop(this);
        }
        _running = false;
    }

    void Fill(QuestData q)
    {
        if (_title != null) _title.text = TTitle.Current;
        if (_shadow != null) _shadow.text = TTitle.Current;
        if (_sub != null) _sub.text = TSub.Current;
        if (_rewardsLabel != null) _rewardsLabel.text = TRewards.Current;
        if (_confirmLabel != null) _confirmLabel.text = TConfirm.Current;
        foreach (GameObject g in _spawned) if (g != null) Destroy(g);
        _spawned.Clear();
        if (_rewardTemplate == null || _rewards == null) return;
        if (q.rewardGold > 0) AddReward(goldIcon, string.Format(TGold.Current, q.rewardGold));
        if (q.rewardItems != null)
        {
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (string item in q.rewardItems)
            {
                if (string.IsNullOrEmpty(item)) continue;
                if (!counts.ContainsKey(item)) { counts[item] = 0; order.Add(item); }
                counts[item]++;
            }
            foreach (string item in order)
            {
                DbItem db = ItemDatabase.Fallback != null ? ItemDatabase.Find(ItemDatabase.Fallback, item) : null;
                string shown = db != null ? db.DisplayName : item;
                Sprite icon = db != null ? ItemIcons.Get(db) : null;
                AddReward(icon != null ? icon : ItemIcon(item), counts[item] > 1 ? shown + " x" + counts[item] : shown);
            }
        }
    }

    void AddReward(Sprite icon, string text)
    {
        GameObject r = Instantiate(_rewardTemplate, _rewards);
        r.SetActive(true); _spawned.Add(r);
        var img = r.transform.Find("Icon")?.GetComponent<Image>(); if (img != null) { img.sprite = icon; img.enabled = icon != null; }
        var t = r.transform.Find("Amount")?.GetComponent<TMP_Text>(); if (t != null) t.text = text;
    }

    static Sprite ItemIcon(string itemName)
    {
        Sprite s = Resources.Load<Sprite>("ItemIcons/" + itemName);
        if (s != null) return s;
        Texture2D t = Resources.Load<Texture2D>("ItemIcons/" + itemName);
        return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)) : null;
    }

    // the golden light behind the title breathes while the window is open
    IEnumerator HaloPulse()
    {
        if (_halo == null) yield break;
        Color c = _halo.color;
        float t = 0f;
        while (_running)
        {
            t += Time.unscaledDeltaTime;
            float k = 0.5f + 0.5f * Mathf.Sin(t * 2.2f);
            _halo.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.28f, 0.6f, k));
            _halo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1.06f, k);
            yield return null;
        }
        _halo.color = c;
    }

    static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

    // ------------------------------------------------------------------ the look (made once, saved as the prefab)

    /// <summary>Builds the window under this object: frame art (Resources/UI/Quests/Quest Complete UI), texts, rewards
    /// row, CONFIRM button. Positions are on the frame image (1536 x 1024 art shown at 1140 x 760).</summary>
    public void BuildHierarchy(Sprite frame, Sprite button)
    {
        if (frame == null) frame = Resources.Load<Sprite>("UI/Quests/Quest Complete UI");
        if (button == null) button = Resources.Load<Sprite>("UI/Codex/button_active");
        TMP_FontAsset font = null;
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { font = f; break; }

        var canvas = gameObject.GetComponent<Canvas>(); if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30600;
        var scaler = gameObject.GetComponent<CanvasScaler>(); if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        if (gameObject.GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
        if (gameObject.GetComponent<CanvasGroup>() == null) gameObject.AddComponent<CanvasGroup>();

        RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
        void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        TextMeshProUGUI Txt(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color c, FontStyles st, float min = 14f)
        {
            var r = R(name, parent); r.anchoredPosition = pos; r.sizeDelta = size;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = fontSize; t.enableAutoSizing = true; t.fontSizeMax = fontSize; t.fontSizeMin = min;
            t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            return t;
        }

        var dim = R("Dim", transform); Stretch(dim);
        var dimImg = dim.gameObject.AddComponent<Image>(); dimImg.color = new Color(0f, 0f, 0f, 0.6f);

        var panel = R("Panel", transform); panel.sizeDelta = new Vector2(1140f, 760f);
        var pimg = panel.gameObject.AddComponent<Image>(); pimg.sprite = frame; pimg.preserveAspect = true; pimg.raycastTarget = true;
        const float k = 1140f / 1536f;                       // art pixels -> panel units
        Vector2 P(float x, float y) => new Vector2((x - 768f) * k, (512f - y) * k);

        var halo = R("Halo", panel); halo.anchoredPosition = P(768f, 378f); halo.sizeDelta = new Vector2(680f, 180f);
        var himg = halo.gameObject.AddComponent<Image>(); himg.sprite = Resources.Load<Sprite>("UI/BatlleOptionsMenu/Glow");
        himg.color = new Color(1f, 0.78f, 0.36f, 0.45f); himg.raycastTarget = false;

        var shadow = Txt("TitleShadow", panel, P(768f, 378f) + new Vector2(3f, -4f), new Vector2(600f, 96f), 76f, new Color(0.18f, 0.1f, 0.04f, 0.75f), FontStyles.Bold | FontStyles.SmallCaps, 40f);
        shadow.text = "QUEST COMPLETE";
        var title = Txt("Title", panel, P(768f, 378f), new Vector2(600f, 96f), 76f, Color.white, FontStyles.Bold | FontStyles.SmallCaps, 40f);
        title.text = "QUEST COMPLETE";
        var shine = title.gameObject.AddComponent<TextGoldShine>();
        shine.goldTop = new Color(1f, 0.86f, 0.5f); shine.goldBottom = new Color(0.62f, 0.36f, 0.1f); shine.interval = 2.6f;

        var sub = Txt("Subtitle", panel, P(768f, 492f), new Vector2(720f, 50f), 34f, new Color(0.17f, 0.11f, 0.06f), FontStyles.Italic, 18f);
        sub.text = "Your efforts have been rewarded.";
        var rl = Txt("RewardsLabel", panel, P(768f, 568f), new Vector2(230f, 36f), 26f, new Color(0.93f, 0.8f, 0.52f), FontStyles.Bold, 14f);
        rl.text = "REWARDS";

        var rewards = R("Rewards", panel); rewards.anchoredPosition = P(768f, 648f); rewards.sizeDelta = new Vector2(540f, 70f);
        var hl = rewards.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 44f; hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
        var reward = R("Reward", rewards); reward.sizeDelta = new Vector2(230f, 60f);
        var icon = R("Icon", reward); icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f); icon.pivot = new Vector2(0f, 0.5f); icon.anchoredPosition = Vector2.zero; icon.sizeDelta = new Vector2(60f, 60f);
        var iimg = icon.gameObject.AddComponent<Image>(); iimg.preserveAspect = true; iimg.raycastTarget = false;
        var amount = Txt("Amount", reward, new Vector2(38f, 0f), new Vector2(170f, 50f), 30f, new Color(0.93f, 0.88f, 0.76f), FontStyles.Italic, 16f);
        amount.alignment = TextAlignmentOptions.Left; amount.text = "500 Gold";

        var confirm = R("Confirm", panel); confirm.anchoredPosition = P(768f, 836f); confirm.sizeDelta = new Vector2(330f, 82f);
        var cimg = confirm.gameObject.AddComponent<Image>(); cimg.sprite = button; cimg.type = Image.Type.Simple;
        confirm.gameObject.AddComponent<Button>().targetGraphic = cimg;
        var cl = Txt("Label", confirm, Vector2.zero, new Vector2(280f, 60f), 36f, new Color(0.95f, 0.86f, 0.62f), FontStyles.Bold | FontStyles.SmallCaps, 18f);
        cl.text = "CONFIRM";
    }
}
