using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The VICTORY screen, shown when the battle is won (BattleManager.Victory -> Play):
///  1. a short victory scene: the camera circles the party (who play their "Victory" animation if they have one);
///  2. the banner drops in with a flash, the gilded VICTORY title catches the light (TextGoldShine), sparks rise;
///  3. REWARDS: turns and gold count up, the items (rewards, drops, pick-ups) pop in one by one, the grade seal
///     (S/A/B/C) stamps down;
///  4. UNITS: two characters at a time - their EXP bars fill, LEVEL UP! and the skills a new level unlocks, the MVP
///     ribbon; then the next two;
///  5. CONTINUE (E / Enter / click): the gold and items go to the party, back to exploration.
/// E / Enter / click during the animations speeds them up. The whole screen is a prefab inside BattleScene
/// ("VictoryScreen"); BuildHierarchy makes it (and is the fallback when the prefab is missing).
/// Placeholder art in Resources/UI/Victory (cut from the mock-up) - swap the sprites in the prefab for the final art.
/// </summary>
public class VictoryScreenUI : MonoBehaviour
{
    // ------------------------------------------------------------------ texts (EN / PT)
    static readonly LocalizedText TVictory = new LocalizedText("VICTORY", "VITÓRIA");
    static readonly LocalizedText TCompleted = new LocalizedText("Battle completed", "Batalha concluída");
    static readonly LocalizedText TUnits = new LocalizedText("Units", "Unidades");
    static readonly LocalizedText TRewards = new LocalizedText("Rewards", "Recompensas");
    static readonly LocalizedText TTurns = new LocalizedText("Turns", "Turnos");
    static readonly LocalizedText TGold = new LocalizedText("Gold", "Ouro");
    static readonly LocalizedText TContinue = new LocalizedText("Continue", "Continuar");
    static readonly LocalizedText TLevelUp = new LocalizedText("LEVEL UP!", "SUBIU DE NÍVEL!");
    static readonly LocalizedText TNewSkill = new LocalizedText("New skill", "Nova skill");
    static readonly LocalizedText TLvl = new LocalizedText("LVL", "NV");
    static readonly LocalizedText TGrade = new LocalizedText("Grade", "Avaliação");
    static readonly LocalizedText TNoItems = new LocalizedText("No items", "Nenhum item");
    static readonly LocalizedText TFell = new LocalizedText("Fell in battle", "Caiu em batalha");

    static readonly Color TextColor = new Color(0.86f, 0.80f, 0.68f, 1f);
    static readonly Color HeaderColor = new Color(0.95f, 0.84f, 0.62f, 1f);
    static readonly Color Gold = new Color(1f, 0.78f, 0.38f, 1f);
    static readonly Color DimColor = new Color(0.62f, 0.56f, 0.46f, 1f);

    [Header("Music")]
    [Tooltip("Played when the victory scene starts (Assets/OST/Victory's Call).")]
    public AudioClip victoryMusic;
    [Range(0f, 1f)] public float victoryMusicVolume = 1f;

    [Header("Timing (seconds)")]
    public float cinematicSeconds = 3.2f;
    public float bannerDropSeconds = 0.45f;
    public float expFillSeconds = 1.4f;
    public float pageHoldSeconds = 1.6f;

    [Header("Victory scene camera")]
    [Tooltip("Degrees the camera circles the party during the victory scene.")]
    public float orbitDegrees = 70f;
    [Tooltip("Distance and height of the camera from the party's centre.")]
    public float orbitDistance = 7f, orbitHeight = 3.2f;

    // ------------------------------------------------------------------ parts (bound by name)
    CanvasGroup _group, _bannerGroup, _bodyGroup;
    RectTransform _banner, _body, _halo, _sparks, _slotRow, _gradeSeal;
    Image _flash, _haloImg;
    TMP_Text _title, _subtitle, _unitsTitle, _rewardsTitle, _turns, _gold, _itemName, _continue, _grade, _gradeLabel;
    TextGoldShine _shine;
    GameObject _slotTemplate;
    Sprite _glowSprite;
    class Card
    {
        public RectTransform rt; public CanvasGroup g; public Image portrait;
        public TMP_Text name, level, exp, levelUp, newSkill; public RectTransform fill, spark, mvp; public float trackW;
    }
    readonly List<Card> _cards = new List<Card>();
    bool _bound;

    // ------------------------------------------------------------------ run state
    static VictoryScreenUI _instance;
    Action _onContinue;
    bool _fast;                 // the player asked to speed up
    BattleResults _results;
    readonly List<GameObject> _slots = new List<GameObject>();
    readonly List<string> _slotItems = new List<string>();
    int _selectedItem;

    public static bool IsShowing { get; private set; }

    /// <summary>The battle is won: the victory scene, then the screen; onContinue when the player leaves it.</summary>
    public static void Play(Action onContinue)
    {
        var ui = Find();
        if (ui == null) { onContinue?.Invoke(); return; }
        ui.gameObject.SetActive(true);          // (a coroutine needs an active object)
        ui.StartCoroutine(ui.Run(onContinue));
    }

    public static VictoryScreenUI Find()
    {
        if (_instance != null) return _instance;
        _instance = FindFirstObjectByType<VictoryScreenUI>(FindObjectsInactive.Include);
        if (_instance == null)
        {
            // no prefab in the scene: build one (same look)
            var go = new GameObject("VictoryScreen", typeof(RectTransform));
            _instance = go.AddComponent<VictoryScreenUI>();
            _instance.BuildHierarchy(null);
        }
        return _instance;
    }

    void Awake() { _instance = this; }

    // ------------------------------------------------------------------ the sequence

    IEnumerator Run(Action onContinue)
    {
        _onContinue = onContinue;
        _fast = false; _continueReady = false;
        IsShowing = true;
        if (InputManager.Instance != null) InputManager.Instance.GameplayBlocked = true;
        _results = BattleResults.Compute();

        // 0. the battle's last moments first: the killing blow, death animations and fades, blood, a death
        //    dialogue, voice lines (the coroutine runs on this object, so it must be active; the screen stays hidden)
        gameObject.SetActive(true);
        Bind();
        _group.alpha = 0f; _bannerGroup.alpha = 0f; _bodyGroup.alpha = 0f;
        yield return WaitUntilQuiet();

        // 1. the victory scene: the music, one party member's win line, the camera around the party
        if (victoryMusic != null && MusicManager.Get() != null) MusicManager.Get().Play(victoryMusic, victoryMusicVolume, 0.4f, 0f, true, 0.6f);
        BattleVoices.OnVictory();
        yield return VictoryCinematic();

        // 2. the banner
        Fill();
        yield return Fade(_group, 0f, 1f, 0.35f);
        yield return BannerDrop();

        // 3. the body, the rewards, the grade
        yield return BodyIn();
        yield return RewardsIn();
        yield return GradeIn();

        // 4. the units, two at a time
        _results.Apply();                     // the new levels / EXP are the characters' now
        var units = _results.units;
        for (int page = 0; page * 2 < Mathf.Max(1, units.Count); page++)
        {
            yield return PageIn(units, page * 2);
            yield return FillPage(units, page * 2);
            bool last = (page + 1) * 2 >= units.Count;
            if (!last) { yield return Hold(pageHoldSeconds); yield return PageOut(); }
        }

        // 5. continue
        _fast = false;
        float t = 0f;
        TakeInput();
        while (!ContinuePressed())
        {
            t += Time.unscaledDeltaTime;
            _continue.color = Color.Lerp(TextColor, Gold, 0.5f + 0.5f * Mathf.Sin(t * 3.5f));
            ItemSelectionInput();
            yield return null;
        }
        UiSounds.Confirm();
        BattleRewards.GiveToParty();
        yield return Fade(_group, 1f, 0f, 0.4f);
        IsShowing = false;
        var cb = _onContinue; _onContinue = null;
        cb?.Invoke();
    }

    /// <summary>Waits until nothing is happening any more for a moment: no attack being shown, no death in progress or
    /// body still fading, no scenario event (dialogue) queued or running, no dialogue box, no voice line.</summary>
    IEnumerator WaitUntilQuiet()
    {
        float quiet = 0f, waited = 0f;
        while (quiet < 0.8f && waited < 40f)
        {
            waited += Time.unscaledDeltaTime;
            quiet = Busy() ? 0f : quiet + Time.unscaledDeltaTime;
            yield return null;
        }
    }

    static bool Busy()
    {
        var cpc = CombatPresentationController.Instance;
        if (cpc != null && (cpc.IsShowingAttack || cpc.IsInCombatView)) return true;
        if (TurnManager.Instance != null && TurnManager.Instance.DeathInProgress) return true;
        var director = FindFirstObjectByType<BattleScenarioDirector>();
        if (director != null && director.IsPlaying) return true;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        if (BattleVoices.IsSpeaking || DialogueVoice.IsPlaying) return true;
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && !u.IsAlive) return true;           // a fallen unit still on the field (dying / fading)
        return false;
    }

    // the camera circles the party, who cheer
    IEnumerator VictoryCinematic()
    {
        Camera cam = Camera.main;
        var party = new List<Unit>();
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && u.IsAlive && u.Team != UnitTeam.Enemy) party.Add(u);
        if (cam == null || party.Count == 0 || cinematicSeconds <= 0f) yield break;

        Vector3 centre = Vector3.zero;
        foreach (Unit u in party) centre += u.transform.position;
        centre /= party.Count;
        foreach (Unit u in party)
        {
            Animator a = u.GetComponentInChildren<Animator>();
            if (a == null) continue;
            foreach (AnimatorControllerParameter p in a.parameters)
                if (p.name == "Victory" && p.type == AnimatorControllerParameterType.Trigger) { a.SetTrigger("Victory"); break; }
        }

        var controller = cam.GetComponentInParent<CameraController>();
        if (controller == null) controller = FindFirstObjectByType<CameraController>();
        if (controller != null) controller.enabled = false;           // the scene owns the camera now

        Vector3 from = cam.transform.position - centre; from.y = 0f;
        float startYaw = from.sqrMagnitude > 0.01f ? Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg : 0f;
        Vector3 startPos = cam.transform.position; Quaternion startRot = cam.transform.rotation;
        for (float t = 0f; t < cinematicSeconds; t += Time.unscaledDeltaTime)
        {
            if (TakeConfirm()) break;
            float k = t / cinematicSeconds;
            float yaw = (startYaw + orbitDegrees * Mathf.SmoothStep(0f, 1f, k)) * Mathf.Deg2Rad;
            Vector3 target = centre + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * orbitDistance + Vector3.up * orbitHeight;
            Quaternion look = Quaternion.LookRotation(centre + Vector3.up * 1.1f - target);
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.8f));          // glide from where it was
            cam.transform.position = Vector3.Lerp(startPos, target, blend);
            cam.transform.rotation = Quaternion.Slerp(startRot, look, blend);
            yield return null;
        }
    }

    IEnumerator BannerDrop()
    {
        _bannerGroup.alpha = 1f;
        Vector2 home = Vector2.zero;
        float s = Speed(bannerDropSeconds);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = t / s;
            float e = EaseOutBack(k);
            _banner.anchoredPosition = Vector2.LerpUnclamped(home + new Vector2(0f, 420f), home, e);
            _banner.localScale = Vector3.one * Mathf.LerpUnclamped(1.18f, 1f, e);
            yield return null;
        }
        _banner.anchoredPosition = home; _banner.localScale = Vector3.one;
        UiSounds.Confirm();
        _shine.SweepNow();
        StartCoroutine(FlashRoutine(0.55f, 0.35f));
        StartCoroutine(Shake(_banner, 9f, 0.25f));
        StartCoroutine(SparksLoop());
        StartCoroutine(HaloPulse());
        yield return Fade(_subtitle, 0f, 1f, Speed(0.3f));
    }

    IEnumerator BodyIn()
    {
        Vector2 home = Vector2.zero;
        float s = Speed(0.4f);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / s);
            _body.anchoredPosition = Vector2.Lerp(home + new Vector2(0f, -70f), home, k);
            _bodyGroup.alpha = k;
            yield return null;
        }
        _body.anchoredPosition = home; _bodyGroup.alpha = 1f;
    }

    IEnumerator RewardsIn()
    {
        // turns and gold count up
        float s = Speed(0.7f);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = t / s;
            _turns.text = TTurns.Current.ToUpper() + ": " + Mathf.RoundToInt(_results.turns * Mathf.Min(1f, k * 1.6f));
            _gold.text = TGold.Current.ToUpper() + ": +" + Mathf.RoundToInt(_results.gold * k);
            yield return null;
        }
        _turns.text = TTurns.Current.ToUpper() + ": " + _results.turns;
        _gold.text = TGold.Current.ToUpper() + ": +" + _results.gold;

        // the items, one by one
        BuildSlots();
        for (int i = 0; i < _slots.Count; i++)
        {
            StartCoroutine(PopIn(_slots[i].transform, Speed(0.28f)));
            UiSounds.UpDown();
            yield return Hold(0.16f, false);
        }
        _selectedItem = 0;
        ShowItemName();
    }

    IEnumerator GradeIn()
    {
        _gradeSeal.gameObject.SetActive(true);
        _grade.text = _results.grade;
        _grade.color = GradeColor(_results.grade);
        _gradeLabel.text = TGrade.Current.ToUpper();
        var g = _gradeSeal.GetComponent<CanvasGroup>();
        float s = Speed(0.32f);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = t / s;
            _gradeSeal.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k * k);
            _gradeSeal.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-30f, -10f, k));
            g.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }
        _gradeSeal.localScale = Vector3.one; g.alpha = 1f;
        UiSounds.Confirm();
        StartCoroutine(Shake(_body, 6f, 0.18f));
        StartCoroutine(FlashRoutine(0.25f, 0.2f));
    }

    IEnumerator PageIn(List<BattleResults.UnitResult> units, int first)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            int idx = first + i;
            bool has = idx < units.Count;
            c.rt.gameObject.SetActive(has);
            if (!has) continue;
            BattleResults.UnitResult u = units[idx];
            c.portrait.sprite = u.data.Portrait != null ? u.data.Portrait : u.data.MenuPortrait;   // the face; else the menu picture
            c.portrait.enabled = c.portrait.sprite != null;
            c.portrait.color = u.fell ? new Color(0.55f, 0.5f, 0.5f, 1f) : Color.white;
            c.name.text = !string.IsNullOrEmpty(u.data.UnitName) ? u.data.UnitName : u.data.name;
            c.level.text = TLvl.Current + " " + u.levelBefore;
            c.exp.text = "+0 EXP";
            c.levelUp.text = ""; c.newSkill.text = u.fell ? TFell.Current : "";
            c.newSkill.color = DimColor;
            SetBar(c, u.expBefore / (float)BattleResults.ExpPerLevel);
            c.mvp.gameObject.SetActive(u.mvp);
            c.g.alpha = 0f;
        }
        float s = Speed(0.35f);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / s);
            for (int i = 0; i < _cards.Count; i++)
            {
                float d = Mathf.Clamp01(k * 1.3f - i * 0.3f);
                _cards[i].g.alpha = d;
                _cards[i].rt.localPosition = CardHome(i) + new Vector3(-80f * (1f - d), 0f, 0f);
            }
            yield return null;
        }
        for (int i = 0; i < _cards.Count; i++) { _cards[i].g.alpha = 1f; _cards[i].rt.localPosition = CardHome(i); }
    }

    IEnumerator FillPage(List<BattleResults.UnitResult> units, int first)
    {
        var levels = new int[_cards.Count];
        for (int i = 0; i < _cards.Count; i++) if (first + i < units.Count) levels[i] = units[first + i].levelBefore;
        float s = Speed(expFillSeconds);
        float tick = 0f;
        for (float t = 0f; t <= s; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / s);
            for (int i = 0; i < _cards.Count; i++)
            {
                if (first + i >= units.Count) continue;
                BattleResults.UnitResult u = units[first + i];
                Card c = _cards[i];
                int shown = Mathf.RoundToInt(u.gained * k);
                c.exp.text = "+" + shown + " EXP";
                int total = u.expBefore + shown;
                int lvl = u.levelBefore + total / BattleResults.ExpPerLevel;
                SetBar(c, (total % BattleResults.ExpPerLevel) / (float)BattleResults.ExpPerLevel);
                if (lvl > levels[i]) { levels[i] = lvl; StartCoroutine(LevelUp(c, u, lvl)); }
            }
            tick += Time.unscaledDeltaTime;
            if (tick > 0.09f && k < 1f) { tick = 0f; UiSounds.UpDown(); }
            if (k >= 1f) break;
            yield return null;
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            if (first + i >= units.Count) continue;
            BattleResults.UnitResult u = units[first + i];
            _cards[i].exp.text = "+" + u.gained + " EXP";
            SetBar(_cards[i], u.expAfter / (float)BattleResults.ExpPerLevel);
        }
    }

    IEnumerator LevelUp(Card c, BattleResults.UnitResult u, int lvl)
    {
        c.level.text = TLvl.Current + " " + lvl;
        c.levelUp.text = TLevelUp.Current;
        c.levelUp.color = Gold;
        UiSounds.Confirm();
        StartCoroutine(PopIn(c.levelUp.transform, 0.3f));
        StartCoroutine(PopIn(c.level.transform, 0.3f));
        if (u.newSkills.Count > 0)
        {
            var names = new List<string>();
            foreach (AbilityData a in u.newSkills) names.Add(a.GetDisplayName());
            c.newSkill.text = TNewSkill.Current + ": " + string.Join(", ", names);
            c.newSkill.color = Gold;
        }
        // the bar flashes white for a moment
        Image fill = c.fill.GetComponent<Image>();
        Color baseCol = fill.color;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime) { fill.color = Color.Lerp(Color.white, baseCol, t / 0.3f); yield return null; }
        fill.color = baseCol;
    }

    IEnumerator PageOut()
    {
        float s = Speed(0.3f);
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime)
        {
            float k = t / s;
            for (int i = 0; i < _cards.Count; i++) { _cards[i].g.alpha = 1f - k; _cards[i].rt.localPosition = CardHome(i) + new Vector3(80f * k, 0f, 0f); }
            yield return null;
        }
    }

    // ------------------------------------------------------------------ pieces

    void Fill()
    {
        _title.text = TVictory.Current;
        _subtitle.text = "- " + TCompleted.Current.ToUpper() + " -";
        _subtitle.alpha = 0f;
        _unitsTitle.text = TUnits.Current.ToUpper();
        _rewardsTitle.text = TRewards.Current.ToUpper();
        _continue.text = TContinue.Current.ToUpper();
        _turns.text = TTurns.Current.ToUpper() + ": 0";
        _gold.text = TGold.Current.ToUpper() + ": +0";
        _itemName.text = "";
        _gradeSeal.gameObject.SetActive(false);
        foreach (Card c in _cards) c.rt.gameObject.SetActive(false);
        foreach (GameObject s in _slots) if (s != null) Destroy(s);
        _slots.Clear(); _slotItems.Clear();
    }

    void BuildSlots()
    {
        TextAsset db = null;
        foreach (UnitData d in BattleStats.Party) if (d != null && d.ItemDatabaseFile != null) { db = d.ItemDatabaseFile; break; }
        if (db == null) db = ItemDatabase.Fallback;
        const int max = 5;
        for (int i = 0; i < _results.items.Count && i < max; i++)
        {
            string name = _results.items[i];
            GameObject s = Instantiate(_slotTemplate, _slotRow);
            s.name = "Slot_" + i;
            s.SetActive(true);
            s.transform.localScale = Vector3.zero;
            var icon = s.transform.Find("Icon").GetComponent<Image>();
            DbItem item = ItemDatabase.Find(db, name);
            icon.sprite = ItemIcons.Get(item);
            icon.enabled = icon.sprite != null;
            var label = s.transform.Find("Count").GetComponent<TMP_Text>();
            label.text = icon.enabled ? "" : name;     // no icon: its name in the slot
            if (i == max - 1 && _results.items.Count > max) label.text = "+" + (_results.items.Count - max + 1);
            _slots.Add(s); _slotItems.Add(name);
        }
        if (_slots.Count == 0) _itemName.text = TNoItems.Current;
    }

    void ShowItemName()
    {
        if (_slots.Count == 0) return;
        _selectedItem = Mathf.Clamp(_selectedItem, 0, _slots.Count - 1);
        _itemName.text = _slotItems[_selectedItem];
        for (int i = 0; i < _slots.Count; i++)
        {
            var glow = _slots[i].transform.Find("Glow");
            if (glow != null) glow.gameObject.SetActive(i == _selectedItem);
        }
    }

    void ItemSelectionInput()
    {
        if (_slots.Count < 2 || Keyboard.current == null) return;
        int dir = 0;
        if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame) dir = -1;
        if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame) dir = 1;
        if (dir == 0) return;
        _selectedItem = (_selectedItem + dir + _slots.Count) % _slots.Count;
        UiSounds.UpDown();
        ShowItemName();
    }

    void SetBar(Card c, float frac)
    {
        frac = Mathf.Clamp01(frac);
        c.fill.sizeDelta = new Vector2(c.trackW * frac, c.fill.sizeDelta.y);
        c.spark.anchoredPosition = new Vector2(c.trackW * frac, 0f);
        c.spark.gameObject.SetActive(frac > 0.01f);
    }

    static Color GradeColor(string g) =>
        g == "S" ? new Color(1f, 0.86f, 0.42f) : g == "A" ? new Color(0.98f, 0.72f, 0.32f) :
        g == "B" ? new Color(0.80f, 0.82f, 0.86f) : new Color(0.78f, 0.52f, 0.32f);

    Vector3 _cardHome0, _cardHome1;
    Vector3 CardHome(int i) => i == 0 ? _cardHome0 : _cardHome1;

    // ------------------------------------------------------------------ effects

    IEnumerator FlashRoutine(float peak, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            var c = _flash.color; c.a = peak * (1f - t / seconds); _flash.color = c;
            yield return null;
        }
        var e = _flash.color; e.a = 0f; _flash.color = e;
    }

    IEnumerator Shake(RectTransform r, float amp, float seconds)
    {
        Vector2 home = r.anchoredPosition;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float a = amp * (1f - t / seconds);
            r.anchoredPosition = home + new Vector2(UnityEngine.Random.Range(-a, a), UnityEngine.Random.Range(-a, a));
            yield return null;
        }
        r.anchoredPosition = home;
    }

    IEnumerator PopIn(Transform t, float seconds)
    {
        for (float x = 0f; x < seconds; x += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * EaseOutBack(x / seconds);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    IEnumerator HaloPulse()
    {
        while (IsShowing && _haloImg != null)
        {
            var c = _haloImg.color; c.a = 0.35f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.2f); _haloImg.color = c;
            yield return null;
        }
    }

    // small golden sparks rising from the banner
    IEnumerator SparksLoop()
    {
        while (IsShowing)
        {
            var go = new GameObject("Spark", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(_sparks, false);
            var img = go.GetComponent<Image>();
            img.sprite = _glowSprite; img.raycastTarget = false;
            img.color = new Color(1f, 0.8f, 0.4f, 0f);
            float size = UnityEngine.Random.Range(10f, 26f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2(UnityEngine.Random.Range(-330f, 330f), UnityEngine.Random.Range(-50f, 40f));
            StartCoroutine(SparkLife(r, img));
            yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.06f, 0.16f));
        }
    }

    IEnumerator SparkLife(RectTransform r, Image img)
    {
        float life = UnityEngine.Random.Range(0.9f, 1.6f), drift = UnityEngine.Random.Range(-20f, 20f);
        Vector2 p0 = r.anchoredPosition;
        for (float t = 0f; t < life && r != null; t += Time.unscaledDeltaTime)
        {
            float k = t / life;
            r.anchoredPosition = p0 + new Vector2(drift * k, 70f * k);
            var c = img.color; c.a = Mathf.Sin(k * Mathf.PI) * 0.9f; img.color = c;
            yield return null;
        }
        if (r != null) Destroy(r.gameObject);
    }

    // ------------------------------------------------------------------ input / time helpers

    float Speed(float seconds) => _fast ? seconds * 0.25f : seconds;

    IEnumerator Hold(float seconds, bool skippable = true)
    {
        for (float t = 0f; t < Speed(seconds); t += Time.unscaledDeltaTime)
        {
            if (skippable && TakeConfirm()) yield break;
            yield return null;
        }
    }

    void Update()
    {
        // during the animations: E / Enter / click make them quicker
        if (IsShowing && !_fast && _onContinue != null && _bodyGroup != null && _bodyGroup.alpha > 0f && _continueReady == false && PeekConfirm()) _fast = true;
    }

    bool _continueReady;
    void TakeInput() { _continueReady = true; GameInput.TakeConfirm(); }
    bool ContinuePressed() => GameInput.TakeConfirm() || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
    static bool TakeConfirm() => GameInput.TakeConfirm() || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
    static bool PeekConfirm() => (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
                                 || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

    static IEnumerator Fade(CanvasGroup g, float a, float b, float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(a, b, t / s); yield return null; }
        g.alpha = b;
    }

    static IEnumerator Fade(TMP_Text g, float a, float b, float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(a, b, t / s); yield return null; }
        g.alpha = b;
    }

    static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ------------------------------------------------------------------ bind (prefab) / build

    const string Art = "UI/Victory/";

    public void Bind()
    {
        if (_bound) return;
        _bound = true;
        _group = GetComponent<CanvasGroup>();
        _flash = T<Image>("Flash");
        _bannerGroup = T<CanvasGroup>("Banner"); _banner = (RectTransform)_bannerGroup.transform;
        _bodyGroup = T<CanvasGroup>("Body"); _body = (RectTransform)_bodyGroup.transform;
        _halo = T<RectTransform>("Banner/Halo"); _haloImg = _halo.GetComponent<Image>();
        _sparks = T<RectTransform>("Banner/Sparks");
        _title = T<TMP_Text>("Banner/Title"); _shine = _title.GetComponent<TextGoldShine>();
        _subtitle = T<TMP_Text>("Banner/Subtitle");
        _unitsTitle = T<TMP_Text>("Body/UnitsTitle");
        _rewardsTitle = T<TMP_Text>("Body/RewardsTitle");
        _turns = T<TMP_Text>("Body/Turns");
        _gold = T<TMP_Text>("Body/Gold");
        _itemName = T<TMP_Text>("Body/ItemName");
        _slotRow = T<RectTransform>("Body/Slots");
        _slotTemplate = T<RectTransform>("Body/Slots/SlotTemplate").gameObject;
        _slotTemplate.SetActive(false);
        _continue = T<TMP_Text>("Body/Continue");
        _gradeSeal = T<RectTransform>("Body/GradeSeal");
        _grade = T<TMP_Text>("Body/GradeSeal/Letter");
        _gradeLabel = T<TMP_Text>("Body/GradeSeal/Label");
        _glowSprite = _haloImg.sprite;
        _cards.Clear();
        for (int i = 0; ; i++)
        {
            Transform ct = transform.Find("Body/Card_" + i);
            if (ct == null) break;
            var c = new Card
            {
                rt = (RectTransform)ct, g = ct.GetComponent<CanvasGroup>(),
                portrait = ct.Find("Portrait").GetComponent<Image>(),
                name = ct.Find("Name").GetComponent<TMP_Text>(), level = ct.Find("Level").GetComponent<TMP_Text>(),
                exp = ct.Find("Exp").GetComponent<TMP_Text>(), levelUp = ct.Find("LevelUp").GetComponent<TMP_Text>(),
                newSkill = ct.Find("NewSkill").GetComponent<TMP_Text>(),
                fill = (RectTransform)ct.Find("Bar/Fill"), spark = (RectTransform)ct.Find("Bar/Fill/Spark"),
                mvp = (RectTransform)ct.Find("MVP")
            };
            c.trackW = ((RectTransform)ct.Find("Bar")).sizeDelta.x;
            _cards.Add(c);
        }
        _cardHome0 = _cards.Count > 0 ? _cards[0].rt.localPosition : Vector3.zero;
        _cardHome1 = _cards.Count > 1 ? _cards[1].rt.localPosition : Vector3.zero;
    }

    TC T<TC>(string path) where TC : Component
    {
        Transform t = transform.Find(path);
        if (t == null) { Debug.LogError("[VictoryScreen] missing '" + path + "' in the prefab", this); return null; }
        return t.GetComponent<TC>();
    }

    // mock-up pixels (1671 x 941, top-left origin) -> canvas units (1920 x 1080 reference, centre origin)
    const float K = 1.08f, MX = 835.5f, MY = 470.5f;
    static Vector2 M(float x, float y) => new Vector2((x - MX) * K, (MY - y) * K);
    static void PlaceBox(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = M((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        r.sizeDelta = new Vector2((x1 - x0) * K, (y1 - y0) * K);
    }

    /// <summary>Builds the whole screen under this object (used once to make the prefab; also the runtime fallback).</summary>
    public void BuildHierarchy(TMP_FontAsset font)
    {
        if (font == null)
        {
            var s = Resources.Load<GameObject>("UI/SettingsMenu");
            var sm = s != null ? s.GetComponent<Title.SettingsMenu>() : null;
            if (sm != null) font = sm.font;
        }
        Sprite banner = Resources.Load<Sprite>(Art + "VictoryBanner"), body = Resources.Load<Sprite>(Art + "VictoryBody");
        Sprite portraitFrame = Resources.Load<Sprite>(Art + "VictoryPortraitFrame"), slotFrame = Resources.Load<Sprite>(Art + "VictorySlotFrame");
        Sprite glow = Resources.Load<Sprite>("UI/BatlleOptionsMenu/Glow");

        var root = (RectTransform)transform;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 31000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var cg = gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f;

        Stretch(NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.55f)).rectTransform);

        // ---- body (panels) first, the banner over it
        var bodyRt = NewGroup("Body", root);
        var bodyArt = NewImage("Art", bodyRt, body, Color.white); PlaceBox(bodyArt.rectTransform, 0, 360, 1603, 941);
        var units = NewText("UnitsTitle", bodyRt, font, 40, HeaderColor, TextAlignmentOptions.Center); PlaceBox(units.rectTransform, 355, 442, 580, 492);
        var rewards = NewText("RewardsTitle", bodyRt, font, 40, HeaderColor, TextAlignmentOptions.Center); PlaceBox(rewards.rectTransform, 1110, 442, 1370, 492);
        units.characterSpacing = rewards.characterSpacing = 4f;

        for (int i = 0; i < 2; i++)
        {
            float y0 = 514f + i * 128f;
            var card = NewGroup("Card_" + i, bodyRt); PlaceBox(card, 160, y0, 780, y0 + 124);
            float cx0 = 160, cy0 = y0;   // the card's own pixel frame: positions below are mock pixels relative to it
            RectTransform C(string n, float x0, float yy0, float x1, float yy1, RectTransform parent)
            {
                var r = NewRect(n, parent);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                float w = 620f, h = 124f;
                r.anchoredPosition = new Vector2(((x0 + x1) * 0.5f - cx0 - w * 0.5f) * K, (h * 0.5f - ((yy0 + yy1) * 0.5f - cy0)) * K);
                r.sizeDelta = new Vector2((x1 - x0) * K, (yy1 - yy0) * K);
                return r;
            }
            var portrait = C("Portrait", 172, y0 + 12, 276, y0 + 98, card).gameObject.AddComponent<Image>();
            portrait.preserveAspect = true; portrait.raycastTarget = false;
            var frame = C("Frame", 162, y0 + 2, 286, y0 + 108, card).gameObject.AddComponent<Image>();
            frame.sprite = portraitFrame; frame.raycastTarget = false;
            var name = TextIn(C("Name", 300, y0 + 4, 560, y0 + 44, card), font, 34, HeaderColor, TextAlignmentOptions.Left);
            var level = TextIn(C("Level", 600, y0 + 4, 770, y0 + 44, card), font, 30, HeaderColor, TextAlignmentOptions.Right);
            var bar = C("Bar", 300, y0 + 52, 770, y0 + 66, card);
            var track = bar.gameObject.AddComponent<Image>(); track.color = new Color(0.07f, 0.05f, 0.04f, 0.95f); track.raycastTarget = false;
            var edge = bar.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0.8f, 0.6f, 0.33f, 0.8f); edge.effectDistance = new Vector2(1.5f, -1.5f);
            var fillRt = NewRect("Fill", bar);
            fillRt.anchorMin = fillRt.anchorMax = new Vector2(0f, 0.5f); fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero; fillRt.sizeDelta = new Vector2(0f, bar.sizeDelta.y - 4f);
            var fill = fillRt.gameObject.AddComponent<Image>(); fill.color = new Color(1f, 0.74f, 0.3f, 1f); fill.raycastTarget = false;
            var spark = NewImage("Spark", fillRt, glow, new Color(1f, 0.85f, 0.5f, 0.9f)).rectTransform;
            spark.anchorMin = spark.anchorMax = new Vector2(0f, 0.5f); spark.sizeDelta = new Vector2(60f, 34f);
            var exp = TextIn(C("Exp", 300, y0 + 72, 520, y0 + 104, card), font, 28, TextColor, TextAlignmentOptions.Left);
            var lu = TextIn(C("LevelUp", 520, y0 + 70, 770, y0 + 104, card), font, 28, Gold, TextAlignmentOptions.Right);
            lu.fontStyle = FontStyles.Bold;
            var ns = TextIn(C("NewSkill", 300, y0 + 102, 770, y0 + 124, card), font, 20, Gold, TextAlignmentOptions.Left);
            ns.fontStyle = FontStyles.Italic;
            var mvp = C("MVP", 150, y0 - 4, 226, y0 + 24, card);
            mvp.localRotation = Quaternion.Euler(0f, 0f, 12f);
            var mvpBg = mvp.gameObject.AddComponent<Image>(); mvpBg.color = new Color(0.55f, 0.08f, 0.1f, 0.95f); mvpBg.raycastTarget = false;
            var mvpEdge = mvp.gameObject.AddComponent<Outline>(); mvpEdge.effectColor = new Color(1f, 0.78f, 0.38f, 1f); mvpEdge.effectDistance = new Vector2(1.5f, -1.5f);
            var mvpText = TextIn(NewRect("Text", mvp), font, 22, Gold, TextAlignmentOptions.Center); Stretch(mvpText.rectTransform);
            mvpText.text = "MVP"; mvpText.fontStyle = FontStyles.Bold;
        }

        var turns = NewText("Turns", bodyRt, font, 38, HeaderColor, TextAlignmentOptions.Left); PlaceBox(turns.rectTransform, 925, 528, 1150, 580);
        var gold = NewText("Gold", bodyRt, font, 38, HeaderColor, TextAlignmentOptions.Left); PlaceBox(gold.rectTransform, 1160, 528, 1390, 580);

        var slots = NewRect("Slots", bodyRt); PlaceBox(slots, 925, 622, 1500, 718);
        var hl = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 14f * K; hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        var tpl = NewRect("SlotTemplate", slots); tpl.sizeDelta = new Vector2(96f * K, 93f * K);
        var sglow = NewImage("Glow", tpl, glow, new Color(1f, 0.7f, 0.3f, 0.75f)); sglow.rectTransform.sizeDelta = tpl.sizeDelta * 1.5f;
        var sframe = NewImage("Frame", tpl, slotFrame, Color.white); Stretch(sframe.rectTransform);
        var sicon = NewImage("Icon", tpl, null, Color.white); sicon.preserveAspect = true; sicon.rectTransform.sizeDelta = tpl.sizeDelta * 0.66f;
        var scount = TextIn(NewRect("Count", tpl), font, 20, TextColor, TextAlignmentOptions.Center); Stretch(scount.rectTransform);
        scount.textWrappingMode = TextWrappingModes.Normal; scount.margin = new Vector4(8, 8, 8, 8);
        var itemName = NewText("ItemName", bodyRt, font, 26, DimColor, TextAlignmentOptions.Left); PlaceBox(itemName.rectTransform, 925, 726, 1500, 762);
        itemName.fontStyle = FontStyles.Italic;

        var seal = NewGroup("GradeSeal", bodyRt); PlaceBox(seal, 1400, 506, 1505, 611);
        var ring = NewImage("Ring", seal, glow, new Color(1f, 0.72f, 0.3f, 0.65f)); ring.rectTransform.sizeDelta = seal.sizeDelta * 1.6f;
        var disc = NewImage("Disc", seal, null, new Color(0.1f, 0.06f, 0.04f, 0.92f));     // square, tilted (user's pick) disc.rectTransform.sizeDelta = seal.sizeDelta * 0.82f;
        var discEdge = disc.gameObject.AddComponent<Outline>(); discEdge.effectColor = new Color(1f, 0.78f, 0.38f, 1f); discEdge.effectDistance = new Vector2(2f, -2f);
        var letter = TextIn(NewRect("Letter", seal), font, 70, Gold, TextAlignmentOptions.Center); Stretch(letter.rectTransform);
        letter.rectTransform.offsetMin = new Vector2(0f, 14f); letter.fontStyle = FontStyles.Bold;
        var glabel = TextIn(NewRect("Label", seal), font, 16, DimColor, TextAlignmentOptions.Center);
        glabel.rectTransform.anchorMin = new Vector2(0f, 0f); glabel.rectTransform.anchorMax = new Vector2(1f, 0.32f);
        glabel.rectTransform.offsetMin = glabel.rectTransform.offsetMax = Vector2.zero;

        var cont = NewText("Continue", bodyRt, font, 40, TextColor, TextAlignmentOptions.Center); PlaceBox(cont.rectTransform, 690, 806, 982, 862);
        cont.characterSpacing = 4f;

        // ---- banner
        var bannerRt = NewGroup("Banner", root);
        var halo = NewImage("Halo", bannerRt, glow, new Color(1f, 0.7f, 0.3f, 0.4f)); PlaceBox(halo.rectTransform, 470, 170, 1200, 340);
        var bannerArt = NewImage("Art", bannerRt, banner, Color.white); PlaceBox(bannerArt.rectTransform, 9, 0, 1670, 392);
        var sparks = NewRect("Sparks", bannerRt); PlaceBox(sparks, 560, 200, 1112, 310);
        var title = NewText("Title", bannerRt, font, 140, Color.white, TextAlignmentOptions.Center); PlaceBox(title.rectTransform, 520, 196, 1152, 318);
        title.characterSpacing = 2f; title.fontStyle = FontStyles.Bold;
        title.outlineWidth = 0.18f; title.outlineColor = new Color32(40, 22, 6, 255);
        title.gameObject.AddComponent<TextGoldShine>();
        var sub = NewText("Subtitle", bannerRt, font, 28, HeaderColor, TextAlignmentOptions.Center); PlaceBox(sub.rectTransform, 650, 336, 1022, 369);
        sub.characterSpacing = 3f;

        Stretch(NewImage("Flash", root, null, new Color(1f, 0.9f, 0.7f, 0f)).rectTransform);
        _bound = false;
    }

    // ------------------------------------------------------------------ ui helpers

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static RectTransform NewGroup(string name, Transform parent)
    {
        var r = NewRect(name, parent);
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        r.gameObject.AddComponent<CanvasGroup>();
        return r;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color c)
    {
        var img = NewRect(name, parent).gameObject.AddComponent<Image>();
        img.sprite = sprite; img.color = c; img.raycastTarget = false;
        return img;
    }

    static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align)
    {
        return TextIn(NewRect(name, parent), font, size, c, align);
    }

    static TMP_Text TextIn(RectTransform r, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align)
    {
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true; t.fontSizeMin = Mathf.Max(10f, size * 0.45f); t.fontSizeMax = size;   // always fits its box
        t.outlineWidth = 0.12f; t.outlineColor = new Color32(0, 0, 0, 170);
        return t;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
