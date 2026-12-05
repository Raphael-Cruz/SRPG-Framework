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
    static readonly LocalizedText TCompleted = new LocalizedText("Battle Completed", "Batalha Concluída");
    static readonly LocalizedText TAtWhatCost = new LocalizedText("But at What Cost?", "Mas a Que Preço?");
    static readonly LocalizedText TUnits = new LocalizedText("Units", "Unidades");
    static readonly LocalizedText TRewards = new LocalizedText("Rewards", "Recompensas");
    static readonly LocalizedText TTurns = new LocalizedText("Turns", "Turnos");
    static readonly LocalizedText TGold = new LocalizedText("Gold", "Ouro");
    static readonly LocalizedText TContinue = new LocalizedText("Continue", "Continuar");
    static readonly LocalizedText TNext = new LocalizedText("Next", "Próximo");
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
    [Tooltip("Played instead of the victory music when a party member died in the battle (the dead-player scene). Temporary track.")]
    public AudioClip deadPartyMusic;
    [Range(0f, 1f)] public float deadPartyMusicVolume = 1f;
    [Tooltip("Played when a character levels up (empty = the menu confirm sound).")]
    public AudioClip levelUpSound;
    [Range(0f, 1f)] public float levelUpVolume = 1f;

    [Header("Timing (seconds)")]
    public float bannerDropSeconds = 0.45f;
    public float expFillSeconds = 1.4f;
    public float pageHoldSeconds = 1.6f;

    [Header("Victory scene")]
    [Tooltip("Seconds the victory shot lasts (after the flash), before the screen comes in.")]
    public float shotSeconds = 7.5f;
    [Tooltip("The flash that hides the party lining up: seconds to white, held, back.")]
    public float flashIn = 0.25f, flashHold = 0.2f, flashOut = 0.9f;
    [Tooltip("Line-up: the MVP in front; the others one row behind, side by side one tile apart (metres).")]
    public float lineupSpacing = 1.4f, lineupRowGap = 1.4f;
    [Tooltip("Camera: distance from the MVP and height at the start of the shot; it slowly moves in and around.")]
    public float shotDistance = 6.5f, shotHeight = 2.6f;
    [Tooltip("How much closer (0..1) and how many degrees around the camera goes during the shot.")]
    [Range(0f, 0.6f)] public float shotPushIn = 0.28f;
    public float shotArcDegrees = 14f;
    [Tooltip("Height of the point the camera looks at (metres above the ground).")]
    public float shotLookHeight = 1.15f;
    [Tooltip("Field of view of the camera during the shot (narrower = the party bigger, and less of the map drawn).")]
    public float shotFieldOfView = 36f;

    [Header("Victory scene - poses that travel (their clips run in place)")]
    [Tooltip("Animator state names: while in the run state the character runs, in the slide state it slides to a stop.")]
    public string runStateName = "Running 0", slideStateName = "Slide";
    [Tooltip("Animator states whose clip carries its own travel (root motion, e.g. Gunnar's run + slide in one clip): the character moves exactly as the clip does.")]
    public string[] rootMotionStateNames = { "Running+Baseball Slide_adjusted_fit" };
    [Tooltip("Which side of the picture a travelling pose runs to: -1 = left, 1 = right, 0 = the side its body points to at the end of the pose before.")]
    [Range(-1, 1)] public int travelSide = -1;
    [Tooltip("Objects inside the party's models whose name contains any of these are hidden during the victory scene (e.g. Ivar's shield).")]
    public string[] hideInWinPose = { "SHIELD_HANDLE" };
    [Tooltip("How much of a root-motion clip's own travel is used (1 = all of it; less = a shorter slide). Its in-place run part moves at Run Speed.")]
    [Range(0.1f, 1f)] public float rootMotionScale = 0.5f;

    [Header("Victory scene - a party member died (the battle's DeadPlayerScene)")]
    [Tooltip("The mini scene shown instead of the line-up when someone died. Empty = the object named DeadPlayerScene in the battle.")]
    public GameObject deadPlayerScene;
    [Tooltip("Camera distance / height from the scene's front (its -Z side); a child named CameraPoint overrides it.")]
    public float deadShotDistance = 7f, deadShotHeight = 2.4f;
    public float deadLookHeight = 0.9f, deadShotArcDegrees = 6f;
    [Tooltip("Extra tombs (more than one dead): side spacing and how far behind the first one (m).")]
    public float deadTombSpacing = 0.95f, deadTombRowGap = 1.4f;
    [Tooltip("How long the tomb scene lasts (s) before the screen comes in.")]
    public float deadShotSeconds = 12f;
    [Tooltip("Mourners' feet: height of the lowest foot bone over the ground (m) - raise it if the feet sink.")]
    public float footClearance = 0.04f;
    [Tooltip("Disbelief on the stone: hips height over the stone's surface (m), and how far from the stone's centre to " +
             "its edge on the tomb's side he sits (0 = centre, 1 = edge).")]
    public float seatHipsHeight = 0.1f;
    [Range(0f, 1f)] public float seatEdge = 0.55f;
    [Tooltip("The dead one's weapon planted by its tomb: where (x = right, y = toward the back of the scene, m, from the tomb), " +
             "how much of it goes into the ground (0..1 of its length) and its lean (degrees).")]
    public Vector2 plantedWeaponOffset = new Vector2(1.2f, -0.55f);
    [Range(0f, 0.6f)] public float plantedWeaponDepth = 0.22f;
    public float plantedWeaponTilt = 8f;
    [Tooltip("The camera follows the MVP at most this far (m) from the line-up, so it never ends inside rocks or trees.")]
    public float followMaxDistance = 5f;
    [Tooltip("Running speed (m/s); the slide starts at this speed and stops in Slide Seconds.")]
    public float runSpeed = 3f, slideSeconds = 0.9f;
    [Tooltip("How much the camera follows the MVP when it moves (0 = not at all, 1 = keeps it in the centre).")]
    [Range(0f, 1f)] public float followMvp = 0.85f;

    [Header("Victory scene - GPU (the shot looks across the map)")]
    [Tooltip("Far clip of the camera during the shot (metres): the far forest is not drawn.")]
    public float shotFarClip = 70f;
    [Tooltip("Shadow distance during the shot (metres).")]
    public float shotShadowDistance = 22f;
    [Tooltip("LOD bias during the shot (lower = simpler trees / props sooner).")]
    public float shotLodBias = 0.6f;
    [Tooltip("Terrain grass and tree detail during the shot (metres): grass drawn up to, trees become billboards after.")]
    public float shotGrassDistance = 22f, shotTreeBillboardDistance = 25f;
    [Tooltip("Render scale during the shot (URP; 1 = full resolution). Put back when the screen comes in.")]
    [Range(0.5f, 1f)] public float shotRenderScale = 0.8f;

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

        // 1. the victory scene: nothing but the victory on screen (no battle HUD, no tile highlights, no cursors),
        //    the music, the camera around the party, the MVP's win line (after the flash)
        HideBattleUI();
        bool someoneDied = false;
        foreach (BattleStats.Entry e in BattleStats.All) if (e.died) someoneDied = true;
        AudioClip track = someoneDied && deadPartyMusic != null ? deadPartyMusic : victoryMusic;
        float trackVolume = track == deadPartyMusic ? deadPartyMusicVolume : victoryMusicVolume;
        if (track != null && MusicManager.Get() != null) MusicManager.Get().Play(track, trackVolume, 0.4f, 0f, true, 0.6f);
        yield return VictoryCinematic();

        // 2. the banner
        Fill();
        FreezeBackground();
        RestoreShotQuality();
        _group.alpha = 1f;
        yield return FadeDim(0f, DimAlpha, 0.35f);
        yield return BannerDrop();

        // 3. the body, the rewards, the grade
        yield return BodyIn();
        yield return RewardsIn();
        yield return GradeIn();

        // 4. the units: first those who did NOT level up, two at a time (each page moves on by itself); then each
        //    one who leveled up ALONE, with the stats it gained and its new skills - the player moves on with E
        _results.Apply();                     // the new levels / EXP are the characters' now
        var pages = new List<List<BattleResults.UnitResult>>();
        var steady = _results.units.FindAll(u => !u.LeveledUp);
        for (int i = 0; i < steady.Count; i += 2) pages.Add(steady.GetRange(i, Mathf.Min(2, steady.Count - i)));
        foreach (BattleResults.UnitResult u in _results.units) if (u.LeveledUp) pages.Add(new List<BattleResults.UnitResult> { u });
        for (int p = 0; p < pages.Count; p++)
        {
            _fast = false;
            List<BattleResults.UnitResult> page = pages[p];
            bool leveled = page.Count == 1 && page[0].LeveledUp;
            bool last = p == pages.Count - 1;
            yield return PageIn(page, 0);
            yield return FillPage(page, 0);
            if (leveled) yield return ShowLevelUp(page[0]);
            if (last) break;
            if (leveled) yield return WaitForNext();          // a level-up stays until the player presses E
            else yield return Hold(pageHoldSeconds);
            HideLevelUp();
            yield return PageOut();
        }

        // 5. continue - presses made while the pages were moving on (E mashed to go to the next one) are thrown away
        //    first, so they never end the screen by accident
        _fast = false;
        _continue.text = TContinue.Current.ToUpper();
        TakeInput();
        for (float guard = 0f; guard < 0.6f; guard += Time.unscaledDeltaTime) { GameInput.TakeConfirm(); yield return null; }
        float t = 0f;
        while (!ContinuePressed())
        {
            t += Time.unscaledDeltaTime;
            _continue.color = Color.Lerp(TextColor, Gold, 0.5f + 0.5f * Mathf.Sin(t * 3.5f));
            ItemSelectionInput();
            yield return null;
        }
        UiSounds.Confirm();
        BattleRewards.GiveToParty();
        // the battlefield is never seen again: black + LOADING comes over the screen, and only then does the screen
        // go and the battle unload under it (the scene that comes next takes the loading screen away)
        if (MusicManager.Get() != null) MusicManager.Get().Stop(0.6f);
        yield return LoadingScreen.ShowRoutine();
        _group.alpha = 0f;
        IsShowing = false;
        var cb = _onContinue; _onContinue = null;
        UnfreezeBackground();
        cb?.Invoke();
    }

    // a level-up page waits for the player: the button reads NEXT, E / Enter / click / pad (A) moves on
    IEnumerator WaitForNext()
    {
        _continue.text = TNext.Current.ToUpper();
        _continueReady = true;                                   // (no speed-up while waiting)
        for (float guard = 0f; guard < 0.4f; guard += Time.unscaledDeltaTime) { GameInput.TakeConfirm(); yield return null; }
        float t = 0f;
        while (!ContinuePressed())
        {
            t += Time.unscaledDeltaTime;
            _continue.color = Color.Lerp(TextColor, Gold, 0.5f + 0.5f * Mathf.Sin(t * 3.5f));
            ItemSelectionInput();
            yield return null;
        }
        _continue.color = TextColor;
        UiSounds.UpDown();
        _continueReady = false;
        _continue.text = TContinue.Current.ToUpper();
    }

    // ------------------------------------------------------------------ level-up panel (under the card)
    RectTransform _levelPanel;
    readonly List<TMP_Text> _statTexts = new List<TMP_Text>();
    readonly List<RectTransform> _skillRows = new List<RectTransform>();

    IEnumerator ShowLevelUp(BattleResults.UnitResult u)
    {
        if (_levelPanel == null) yield break;
        if (_cards.Count > 0) _cards[0].newSkill.text = "";       // the panel shows the skills with their icons
        _levelPanel.gameObject.SetActive(true);
        foreach (TMP_Text t in _statTexts) t.gameObject.SetActive(false);
        foreach (RectTransform r in _skillRows) r.gameObject.SetActive(false);

        string arrow = " <color=#B98A4A>\u2192</color> ";
        for (int i = 0; i < _statTexts.Count && i < u.statChanges.Count; i++)
        {
            BattleResults.StatChange c = u.statChanges[i];
            TMP_Text t = _statTexts[i];
            t.text = "<color=#A99B80>" + c.label.Current + "</color>  " + c.before + arrow + "<color=#FFD27A>" + c.after + "</color>";
            t.gameObject.SetActive(true);
            StartCoroutine(PopIn(t.transform, 0.25f));
            UiSounds.UpDown();
            yield return Hold(0.12f, false);
        }
        for (int i = 0; i < _skillRows.Count && i < u.newSkills.Count; i++)
        {
            AbilityData a = u.newSkills[i];
            RectTransform r = _skillRows[i];
            var icon = r.Find("Icon").GetComponent<Image>();
            icon.sprite = a.Icon; icon.enabled = a.Icon != null;
            r.Find("Name").GetComponent<TMP_Text>().text = "<color=#A99B80>" + TNewSkill.Current + ":</color> " + a.GetDisplayName();
            r.gameObject.SetActive(true);
            StartCoroutine(PopIn(r, 0.3f));
            UiSounds.Confirm();
            yield return Hold(0.18f, false);
        }
    }

    void HideLevelUp() { if (_levelPanel != null) _levelPanel.gameObject.SetActive(false); }

    /// <summary>The level-up panel (stats raised + new skills) under the first card; made at runtime for a prefab
    /// built before it existed, and by BuildHierarchy.</summary>
    public RectTransform BuildLevelUpPanel(RectTransform body, TMP_FontAsset font)
    {
        var panel = NewRect("LevelUpPanel", body); PlaceBox(panel, 160, 644, 775, 772);
        float x0 = 160f, y0 = 644f, w = 615f, h = 128f;
        RectTransform R(string n, float ax0, float ay0, float ax1, float ay1, RectTransform parent)
        {
            var r = NewRect(n, parent);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(((ax0 + ax1) * 0.5f - x0 - w * 0.5f) * K, (h * 0.5f - ((ay0 + ay1) * 0.5f - y0)) * K);
            r.sizeDelta = new Vector2((ax1 - ax0) * K, (ay1 - ay0) * K);
            return r;
        }
        var line = R("Line", 165, 645, 770, 649, panel).gameObject.AddComponent<Image>();
        line.sprite = _glowSprite != null ? _glowSprite : Resources.Load<Sprite>("UI/BatlleOptionsMenu/Glow");
        line.color = new Color(1f, 0.74f, 0.36f, 0.45f); line.raycastTarget = false;
        // 8 stats: 4 columns x 2 rows
        for (int i = 0; i < 8; i++)
        {
            float cx = 165f + (i % 4) * 152f, cy = 654f + (i / 4) * 30f;
            var t = TextIn(R("Stat_" + i, cx, cy, cx + 148f, cy + 28f, panel), font, 24, HeaderColor, TextAlignmentOptions.Left);
            t.richText = true;
        }
        // 2 new skills: icon + name
        for (int i = 0; i < 2; i++)
        {
            float cx = 165f + i * 305f;
            var row = R("Skill_" + i, cx, 718f, cx + 300f, 768f, panel);
            var icon = NewImage("Icon", row, null, Color.white); icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f); icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = Vector2.zero; icon.rectTransform.sizeDelta = new Vector2(46f, 46f) * K;
            var name = TextIn(NewRect("Name", row), font, 24, Gold, TextAlignmentOptions.Left);
            name.rectTransform.anchorMin = Vector2.zero; name.rectTransform.anchorMax = Vector2.one;
            name.rectTransform.offsetMin = new Vector2(54f * K, 0f); name.rectTransform.offsetMax = Vector2.zero;
            name.richText = true;
        }
        panel.gameObject.SetActive(false);
        return panel;
    }

    void BindLevelUpPanel()
    {
        Transform p = transform.Find("Body/LevelUpPanel");
        _levelPanel = p != null ? (RectTransform)p : BuildLevelUpPanel(_body, _unitsTitle != null ? _unitsTitle.font : null);
        _statTexts.Clear(); _skillRows.Clear();
        for (int i = 0; ; i++) { Transform t = _levelPanel.Find("Stat_" + i); if (t == null) break; _statTexts.Add(t.GetComponent<TMP_Text>()); }
        for (int i = 0; ; i++) { Transform t = _levelPanel.Find("Skill_" + i); if (t == null) break; _skillRows.Add((RectTransform)t); }
        _levelPanel.gameObject.SetActive(false);
    }

    /// <summary>Waits until nothing is happening any more for a moment: no attack being shown, no death in progress or
    /// body still fading, no scenario event (dialogue) queued or running, no dialogue box, no voice line.</summary>
    IEnumerator WaitUntilQuiet()
    {
        float quiet = 0f, waited = 0f;
        while (quiet < 0.3f && waited < 40f)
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
        return false;                                         // (a body still fading out does not hold the scene)
    }

    /// <summary>Every other UI of the battle goes away for the victory: all the battle scene's canvases (HUD, turn
    /// order, HP bars, menus, damage numbers...), the movement / attack tile highlights, the cursors and the path line.
    /// The battle scene is left right after, so nothing is put back.</summary>
    void HideBattleUI()
    {
        Canvas own = GetComponent<Canvas>();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c == own || !c.isRootCanvas || c.transform.IsChildOf(transform)) continue;
            if (c.gameObject.scene != gameObject.scene) continue;   // e.g. the loading screen kept between scenes
            c.enabled = false;
        }
        GridTile.HighlightsSuppressed = true;
        HideWorldUI();
        if (ArrowController.Instance != null) ArrowController.Instance.gameObject.SetActive(false);
        var marker = FindFirstObjectByType<TileMarkerController>();
        if (marker != null) marker.gameObject.SetActive(false);
        var path = FindFirstObjectByType<PathRenderer>();
        if (path != null) path.gameObject.SetActive(false);
    }

    // Nothing of the battle's UI may show in the victory scenes, and it is not only canvases: the units' status
    // icons and labels (sprites / world texts over their heads), selection rings, path lines, trails and the
    // effects running on them (a buff's aura) are drawn in the 3D world.
    void HideWorldUI()
    {
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled || r.gameObject.scene != gameObject.scene) continue;
            if (r.transform.IsChildOf(transform)) continue;
            bool worldUi = r is SpriteRenderer || r is LineRenderer || r is TrailRenderer ||
                           (r.GetComponent<TMP_Text>() != null && r.GetComponentInParent<Canvas>() == null);
            bool unitEffect = r is ParticleSystemRenderer && r.GetComponentInParent<Unit>() != null;
            if (worldUi || unitEffect) r.enabled = false;
        }
        DamageNumbersUI.ClearAll();
    }

    // the camera circles the party, who cheer
    // ------------------------------------------------------------------ frozen background (GPU)
    // Behind the screen the 3D scene would keep rendering every frame (the victory camera looks across the whole
    // forest: trees, grass, shadows to the horizon) for a picture that is dimmed and covered by the panels. It is
    // rendered ONCE into a texture shown behind the UI, and the camera stops drawing the world meanwhile.
    RawImage _backdrop;
    RenderTexture _frozen;
    Camera _frozenCam;
    int _frozenMask;
    CameraClearFlags _frozenClear;

    void FreezeBackground()
    {
        Camera cam = Camera.main;
        if (cam == null || _backdrop == null) return;
        int w = Mathf.Max(320, Screen.width / 2), h = Mathf.Max(180, Screen.height / 2);   // half size: it is dimmed anyway
        _frozen = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = _frozen;
        cam.Render();
        cam.targetTexture = prev;
        _backdrop.texture = _frozen;
        _backdrop.gameObject.SetActive(true);
        _frozenCam = cam;
        _frozenMask = cam.cullingMask; _frozenClear = cam.clearFlags;
        cam.cullingMask = 0;                                    // draws nothing of the world any more
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
    }

    void UnfreezeBackground()
    {
        if (_frozenCam != null) { _frozenCam.cullingMask = _frozenMask; _frozenCam.clearFlags = _frozenClear; _frozenCam = null; }
        if (_backdrop != null) { _backdrop.texture = null; _backdrop.gameObject.SetActive(false); }
        if (_frozen != null) { _frozen.Release(); Destroy(_frozen); _frozen = null; }
        foreach (GameObject g in _hiddenProps) if (g != null) g.SetActive(true);
        _hiddenProps.Clear();
        foreach (GameObject g in _poseModels) if (g != null) Destroy(g);
        _poseModels.Clear();
        BattleVoices.Muted = false;
    }

    // props a win pose does not use (e.g. Ivar's shield) are put away during the victory scene
    readonly List<GameObject> _hiddenProps = new List<GameObject>();

    void HideWinProps(Unit u)
    {
        if (u == null || hideInWinPose == null) return;
        foreach (Transform t in u.GetComponentsInChildren<Transform>(true))
        {
            if (t == u.transform || !t.gameObject.activeSelf) continue;
            foreach (string n in hideInWinPose)
                if (!string.IsNullOrEmpty(n) && t.name.IndexOf(n, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    t.gameObject.SetActive(false);
                    _hiddenProps.Add(t.gameObject);
                    break;
                }
        }
    }

    void OnDestroy() { UnfreezeBackground(); RestoreShotQuality(); }

    // The victory scene: a flash hides the party lining up (the MVP in front, the others one row behind, side by side
    // one tile apart, everyone facing the camera); they play their win pose (Animator: int "MVP" 1 / 0, trigger "Win";
    // or a "Victory" trigger); the camera slowly moves in and around them. GPU: the shot looks across the map, so
    // the far plane, shadows, LODs and terrain detail are lowered for it and put back afterwards.
    IEnumerator VictoryCinematic()
    {
        Camera cam = Camera.main;
        var party = new List<Unit>();
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && u.IsAlive && u.Team == UnitTeam.Player) party.Add(u);
        if (cam == null || party.Count == 0 || shotSeconds <= 0f) yield break;

        Unit mvp = null;
        if (_results != null && _results.mvp != null) mvp = party.Find(u => u.Data == _results.mvp);
        if (mvp == null) mvp = party[0];

        // who fell: a member who DIED turns the scene into the dead-player mini scene; the KNOCKED OUT lie in the line-up
        int deadCount = 0;
        var knocked = new List<UnitData>();
        foreach (BattleStats.Entry e in BattleStats.All)
        {
            if (e.died) deadCount++;
            else if (e.knockedOut && e.data != null && !party.Exists(u => u.Data == e.data)) knocked.Add(e.data);
        }
        GameObject deadScene = deadCount > 0 ? (deadPlayerScene != null ? deadPlayerScene : VictoryPoses.FindDeadScene()) : null;
        if (deadScene != null) { yield return DeadPlayerCinematic(cam, deadScene, party, deadCount); yield break; }

        // 1) the flash (the canvas shows only the flash: dim, banner and panels are still hidden)
        SetDim(0f);
        _group.alpha = 1f;
        yield return FlashTo(1f, flashIn);

        // 2) behind the flash: the line-up, the camera, the poses, lighter rendering
        var controller = cam.GetComponentInParent<CameraController>();
        if (controller == null) controller = FindFirstObjectByType<CameraController>();
        if (controller != null) controller.enabled = false;           // the scene owns the camera now

        Vector3 front = Ground(mvp.transform.position);
        Vector3 toCam = cam.transform.position - front; toCam.y = 0f;
        if (toCam.sqrMagnitude < 0.01f) toCam = -mvp.transform.forward;
        toCam.Normalize();
        Vector3 away = -toCam;                                       // from the camera into the scene
        Vector3 right = Vector3.Cross(Vector3.up, away).normalized;

        Vector3 camStart = front + toCam * shotDistance + Vector3.up * shotHeight;
        PlaceFacing(mvp, front, camStart);
        int slot = 0;
        foreach (Unit u in party)
        {
            if (u == mvp) continue;
            // behind the MVP, alternating right / left, one tile apart: +1, -1, +2, -2 ...
            int n = slot / 2 + 1; float side = slot % 2 == 0 ? 1f : -1f; slot++;
            Vector3 p = front + away * lineupRowGap + right * (side * n * lineupSpacing);
            PlaceFacing(u, Ground(p), camStart);
        }
        foreach (Unit u in party) { HideWinProps(u); PlayWinPose(u, u == mvp); }
        // the knocked out: their units are gone, a copy of each lies in the back row ("Knocked") instead of a win pose
        foreach (UnitData d in knocked)
        {
            int n = slot / 2 + 1; float side = slot % 2 == 0 ? 1f : -1f; slot++;
            Vector3 p = Ground(front + away * lineupRowGap + right * (side * n * lineupSpacing));
            Vector3 f = camStart - p; f.y = 0f;
            GameObject model = VictoryPoses.SpawnModel(d, p, Quaternion.LookRotation(f.sqrMagnitude > 0.001f ? f.normalized : toCam));
            if (model == null) continue;
            _poseModels.Add(model);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))     // same props put away as for the others
                foreach (string h in hideInWinPose ?? new string[0])
                    if (!string.IsNullOrEmpty(h) && t != model.transform && t.name.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0) t.gameObject.SetActive(false);
            VictoryPoses.Play(model.GetComponentInChildren<Animator>(), VictoryPoses.KnockedState, 0f);
        }
        // a pose that travels (e.g. Gunnar: hit, run, slide) goes across the picture, a little toward the camera
        _travelDir = (right * 0.95f + toCam * 0.15f).normalized;
        _toCam = toCam;
        _travellers.Clear(); _slideStart.Clear(); _runDir.Clear(); _lastBody.Clear(); _lastRootPos.Clear(); _clipTravels.Clear();
        _travellers.AddRange(party);
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && !party.Contains(u))
                foreach (Renderer r in u.GetComponentsInChildren<Renderer>()) r.enabled = false;   // only the party in the shot

        Vector3 look = front + away * (party.Count + knocked.Count > 1 ? lineupRowGap * 0.45f : 0f) + Vector3.up * shotLookHeight;
        cam.transform.position = camStart;
        cam.transform.rotation = Quaternion.LookRotation(look - camStart);
        ApplyShotQuality(cam);

        yield return new WaitForSecondsRealtime(flashHold);
        StartCoroutine(FlashTo(0f, flashOut));
        BattleVoices.OnVictory(mvp);   // only the MVP speaks, once the flash opens on the scene

        // 3) the shot: slowly in and a little around
        Vector3 offset = camStart - look;
        Vector3 lookNow = look;
        for (float t = 0f; t < shotSeconds; t += Time.unscaledDeltaTime)
        {
            if (TakeConfirm()) break;
            MoveTravellers(Time.unscaledDeltaTime);
            // the camera keeps the MVP in the picture when it runs off
            Vector3 mvpLook = new Vector3(mvp.transform.position.x, look.y, mvp.transform.position.z) + (look - new Vector3(front.x, look.y, front.z));
            Vector3 lookTarget = look + Vector3.ClampMagnitude((mvpLook - look) * followMvp, followMaxDistance);
            lookNow = Vector3.Lerp(lookNow, lookTarget, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            float k = Mathf.SmoothStep(0f, 1f, t / shotSeconds);
            Vector3 o = Quaternion.AngleAxis(shotArcDegrees * k, Vector3.up) * offset * (1f - shotPushIn * k);
            cam.transform.position = lookNow + o;
            cam.transform.rotation = Quaternion.LookRotation(-o);
            yield return null;
        }
        StopRootMotion();
    }

    // ------------------------------------------------------------------ a party member died (Veteran)

    // The victory scene when someone died: the battle's "DeadPlayerScene" (a tomb per dead member; the living in
    // Disbelief on the stone, Sad and Defeated; Mads, an ally, takes Sad), a slow, quiet shot, no win line.
    IEnumerator DeadPlayerCinematic(Camera cam, GameObject scene, List<Unit> party, int deadCount)
    {
        BattleVoices.StopAll();                 // nobody celebrates at a tomb: no win / kill lines from here on
        BattleVoices.Muted = true;
        SetDim(0f);
        _group.alpha = 1f;
        yield return FlashTo(1f, flashIn);

        var controller = cam.GetComponentInParent<CameraController>();
        if (controller == null) controller = FindFirstObjectByType<CameraController>();
        if (controller != null) controller.enabled = false;

        scene.SetActive(true);
        Transform root = scene.transform;

        // a tomb for each one who died: the first is the scene's own, the others next to it (behind, right / left)
        Transform tomb = root.Find("Tomb");
        if (tomb != null)
            for (int i = 1; i < deadCount; i++)
            {
                int n = (i + 1) / 2; float side = i % 2 == 1 ? 1f : -1f;
                GameObject copy = Instantiate(tomb.gameObject, tomb.parent);
                copy.name = "Tomb (" + i + ")";
                copy.transform.position = tomb.position + root.right * (side * n * deadTombSpacing) + root.forward * deadTombRowGap;
                _poseModels.Add(copy);
            }
        Vector3 grave = TombCenter(tomb, root);

        // the weapon of each one who died, planted in the ground by its tomb (the first tomb, then the copies)
        var deadData = new List<UnitData>();
        foreach (BattleStats.Entry e in BattleStats.All) if (e.died && e.data != null) deadData.Add(e.data);
        for (int i = 0; i < deadData.Count; i++)
        {
            Vector3 tombAt = grave;
            if (i > 0 && tomb != null)
            {
                int n = (i + 1) / 2; float side = i % 2 == 1 ? 1f : -1f;
                tombAt = grave + root.right * (side * n * deadTombSpacing) + root.forward * deadTombRowGap;
            }
            GameObject planted = PlantWeapon(deadData[i], tombAt + root.right * plantedWeaponOffset.x + root.forward * plantedWeaponOffset.y, root);
            if (planted != null) _poseModels.Add(planted);
        }

        // who goes where: an ally (Mads) is Sad; the party fills Disbelief, Defeated, then Sad
        Transform disbelief = root.Find("Disbelief_Player"), sad = root.Find("Sad"), defeated = root.Find("Defeated");
        Unit ally = null;
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && u.IsAlive && u.Team == UnitTeam.Ally && (ally == null || (u.Data != null && u.Data.name.Contains("Mads")))) ally = u;
        var placed = new List<Unit>();
        ClearMourners();
        if (ally != null && sad != null) { PlaceAt(ally, sad, grave, VictoryPoses.SadState); placed.Add(ally); sad = null; }
        var spots = new List<KeyValuePair<Transform, string>>();
        if (disbelief != null) spots.Add(new KeyValuePair<Transform, string>(disbelief, VictoryPoses.DisbeliefState));
        if (defeated != null) spots.Add(new KeyValuePair<Transform, string>(defeated, VictoryPoses.DefeatedState));
        if (sad != null) spots.Add(new KeyValuePair<Transform, string>(sad, VictoryPoses.SadState));
        int k = 0;
        foreach (Unit u in party)
        {
            if (k >= spots.Count) break;
            PlaceAt(u, spots[k].Key, grave, spots[k].Value);
            placed.Add(u); k++;
        }
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && !placed.Contains(u))
                foreach (Renderer r in u.GetComponentsInChildren<Renderer>()) r.enabled = false;   // only the mourners in the shot

        // the shot: from the front of the scene (or its "CameraPoint", if it has one), slowly in
        Vector3 center = grave;
        int count = 1;
        foreach (Unit u in placed) { center += u.transform.position; count++; }
        center /= count;
        Vector3 look = center + Vector3.up * deadLookHeight;
        Transform point = root.Find("CameraPoint");
        Vector3 camStart = point != null ? point.position : center - root.forward * deadShotDistance + Vector3.up * deadShotHeight;
        if (point != null) look = point.position + point.forward * Vector3.Distance(point.position, look);
        cam.transform.position = camStart;
        cam.transform.rotation = Quaternion.LookRotation(look - camStart);
        ApplyShotQuality(cam);

        yield return new WaitForSecondsRealtime(flashHold);
        StartCoroutine(FlashTo(0f, flashOut));

        Vector3 offset = camStart - look;
        for (float t = 0f; t < deadShotSeconds; t += Time.unscaledDeltaTime)
        {
            if (TakeConfirm()) break;
            float e = Mathf.SmoothStep(0f, 1f, t / deadShotSeconds);
            Vector3 o = Quaternion.AngleAxis(deadShotArcDegrees * e, Vector3.up) * offset * (1f - shotPushIn * e);
            cam.transform.position = look + o;
            cam.transform.rotation = Quaternion.LookRotation(-o);
            yield return null;
            foreach (Mourner m in _mourners) KeepGrounded(m, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
        ClearMourners();
    }

    // where the tomb stands (the middle of its pieces, at their foot)
    static Vector3 TombCenter(Transform tomb, Transform root)
    {
        if (tomb == null) return root.position;
        Renderer[] rs = tomb.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return tomb.position;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.min.y, b.center.z);
    }

    // a mourner at its mark: turned to the tomb (or the way the mark is turned, if it was rotated), in its pose
    void PlaceAt(Unit u, Transform mark, Vector3 grave, string state)
    {
        Quaternion rot = mark.rotation;
        if (Quaternion.Angle(rot, Quaternion.identity) < 0.5f)
        {
            Vector3 f = grave - mark.position; f.y = 0f;
            if (f.sqrMagnitude > 0.001f) rot = Quaternion.LookRotation(f.normalized);
        }
        u.transform.SetPositionAndRotation(Ground(mark.position), rot);
        HideWinProps(u);
        HideWeapons(u);                     // nobody holds a weapon at a tomb
        Animator a = u.GetComponentInChildren<Animator>();
        if (VictoryPoses.Play(a, state, 0f)) a.Update(0f);       // posed now (the flash hides it), so it can be measured
        var m = new Mourner { unit = u, anim = a };
        if (state == VictoryPoses.DisbeliefState) SeatOnStone(m, mark, grave);
        _mourners.Add(m);
        KeepGrounded(m, 1f);
    }

    // ---- weapons: the meshes held in the hands (not the body, not a quiver on the back)
    static List<Transform> HeldWeapons(GameObject model)
    {
        var list = new List<Transform>();
        Animator a = model.GetComponentInChildren<Animator>(true);
        Transform left = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.LeftHand) : null;
        Transform right = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Transform t = r.transform;
            bool inHand = (left != null && t.IsChildOf(left)) || (right != null && t.IsChildOf(right));
            if (!inHand) continue;
            // the top object under the hand bone is the weapon (its children are parts of it)
            Transform top = t;
            while (top.parent != null && top.parent != left && top.parent != right) top = top.parent;
            if (!list.Contains(top)) list.Add(top);
        }
        return list;
    }

    void HideWeapons(Unit u)
    {
        foreach (Transform w in HeldWeapons(u.gameObject))
            if (w.gameObject.activeSelf) { w.gameObject.SetActive(false); _hiddenProps.Add(w.gameObject); }
    }

    // The fallen one's weapon (the biggest it held: a sword over a shield, a bow over an arrow), taken from its
    // model, planted point-down in the ground at 'at', a little tilted. Its grip is where the hand held it, so
    // the point is the end of its longest side that is farther from the hand.
    GameObject PlantWeapon(UnitData data, Vector3 at, Transform scene)
    {
        if (data == null || data.Prefab == null) return null;
        var holder = new GameObject("PlantedWeaponHolder");
        holder.SetActive(false);
        GameObject model = Instantiate(data.Prefab, holder.transform);
        Transform best = null; float bestSize = 0f; Vector3 bestScale = Vector3.one;
        foreach (Transform w in HeldWeapons(model))
        {
            float size = 0f;
            foreach (MeshRenderer r in w.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) size = Mathf.Max(size, Vector3.Scale(mf.sharedMesh.bounds.size, r.transform.lossyScale).magnitude);
            }
            if (size > bestSize) { bestSize = size; best = w; bestScale = w.lossyScale; }
        }
        if (best == null) { Destroy(holder); return null; }
        // where the hand holds it (the grip), in the weapon's own space: the point is the far end from it
        Transform hand = best.parent;
        Vector3 gripLocal = hand != null ? best.InverseTransformPoint(hand.position) : Vector3.zero;
        best.SetParent(null, false);
        best.localScale = bestScale;
        best.gameObject.name = data.name + " (planted weapon)";
        foreach (MonoBehaviour m in best.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(m);
        foreach (Collider c in best.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        Destroy(holder);
        if (best.gameObject.scene != gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(best.gameObject, gameObject.scene);

        // its longest side, in the weapon's own space, and which way the point is (away from the grip)
        Bounds lb = default; bool any = false;
        foreach (MeshFilter mf in best.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = best.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { lb = new Bounds(local, Vector3.zero); any = true; } else lb.Encapsulate(local);
            }
        }
        if (!any) { best.position = at; return best.gameObject; }
        Vector3 axis = lb.size.x >= lb.size.y && lb.size.x >= lb.size.z ? Vector3.right : lb.size.y >= lb.size.z ? Vector3.up : Vector3.forward;
        float endA = Vector3.Dot(lb.max, axis), endB = Vector3.Dot(lb.min, axis), grip = Vector3.Dot(gripLocal, axis);
        Vector3 pointLocal = axis * (Mathf.Abs(endA - grip) >= Mathf.Abs(endB - grip) ? 1f : -1f);   // toward the end far from the hand

        // point down, leaning a little back from the camera's side of the scene
        Vector3 down = Quaternion.AngleAxis(plantedWeaponTilt, scene.right) * Vector3.down;
        best.rotation = Quaternion.FromToRotation(best.rotation * pointLocal, down) * best.rotation;
        // a turn around its own length so its flat side faces the camera's side of the scene
        best.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(best.rotation * Vector3.forward, down), -scene.forward, down), down) * best.rotation;

        // the point goes into the ground: its tip a part of the length below it
        float length = Vector3.Dot(lb.size, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
        Vector3 tipLocal = lb.center + pointLocal * (length * 0.5f);
        Vector3 ground = Ground(at);
        best.position = at;
        Vector3 tipWorld = best.TransformPoint(tipLocal);
        best.position += new Vector3(at.x - tipWorld.x, ground.y - length * best.lossyScale.y * 0f - tipWorld.y, at.z - tipWorld.z);
        float worldLength = (best.TransformPoint(lb.center + pointLocal * (length * 0.5f)) - best.TransformPoint(lb.center - pointLocal * (length * 0.5f))).magnitude;
        best.position += Vector3.down * worldLength * plantedWeaponDepth;
        return best.gameObject;
    }

    // ---- the mourners' contact with the ground: the clips' feet / seat do not match this terrain or this stone
    class Mourner { public Unit unit; public Animator anim; public Collider seat; }
    readonly List<Mourner> _mourners = new List<Mourner>();
    readonly List<Collider> _seatColliders = new List<Collider>();

    // the one in Disbelief sits on the stone next to its mark: moved onto the stone's edge toward the tomb, its hips
    // resting on the stone's surface (a temporary collider on the stone's mesh finds that surface)
    void SeatOnStone(Mourner m, Transform mark, Vector3 grave)
    {
        if (m.anim == null || !m.anim.isHuman) return;
        Transform scene = mark.parent;
        Transform tomb = scene != null ? scene.Find("Tomb") : null;
        MeshRenderer stone = null; float best = 2.5f;
        if (scene != null)
            foreach (MeshRenderer r in scene.GetComponentsInChildren<MeshRenderer>())
            {
                if (tomb != null && r.transform.IsChildOf(tomb)) continue;
                Vector3 c = r.bounds.center; c.y = mark.position.y;
                float d = Vector3.Distance(c, mark.position);
                if (d < best) { best = d; stone = r; }
            }
        if (stone == null) return;
        var mf = stone.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var col = stone.gameObject.AddComponent<MeshCollider>();
        col.sharedMesh = mf.sharedMesh;
        _seatColliders.Add(col);
        Physics.SyncTransforms();
        m.seat = col;

        // where to sit: the stone's edge on the tomb's side
        Bounds b = stone.bounds;
        Vector3 toTomb = grave - b.center; toTomb.y = 0f;
        toTomb = toTomb.sqrMagnitude > 0.001f ? toTomb.normalized : -m.unit.transform.forward;
        float half = Mathf.Min(b.extents.x, b.extents.z);
        Vector3 seatPoint = b.center + toTomb * half * seatEdge;
        Transform hips = m.anim.GetBoneTransform(HumanBodyBones.Hips);
        Vector3 shift = seatPoint - hips.position; shift.y = 0f;
        m.unit.transform.position += shift;
    }

    // feet on the ground (standing / kneeling poses) or hips on the seat; k = how much of the error to correct now
    void KeepGrounded(Mourner m, float k)
    {
        if (m.unit == null || m.anim == null || !m.anim.isHuman) return;
        float error;
        if (m.seat != null)
        {
            Transform hips = m.anim.GetBoneTransform(HumanBodyBones.Hips);
            if (!m.seat.Raycast(new Ray(hips.position + Vector3.up * 2f, Vector3.down), out RaycastHit hit, 5f)) return;
            error = hit.point.y + seatHipsHeight - hips.position.y;
        }
        else
        {
            float low = float.MaxValue;
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                Transform t = m.anim.GetBoneTransform(bone);
                if (t != null) low = Mathf.Min(low, t.position.y);
            }
            if (low == float.MaxValue || !DeathAftermath.GroundY(m.unit.transform.position, out float gy)) return;
            error = gy + footClearance - low;
        }
        m.unit.transform.position += Vector3.up * (error * k);
    }

    void ClearMourners()
    {
        foreach (Collider c in _seatColliders) if (c != null) Destroy(c);
        _seatColliders.Clear();
        _mourners.Clear();
    }

    // copies made for the victory scene (knocked-out models, extra tombs): gone when the screen is left
    readonly List<GameObject> _poseModels = new List<GameObject>();

    // characters whose win pose runs and slides: their clips run in place, so they are moved here
    readonly List<Unit> _travellers = new List<Unit>();
    readonly Dictionary<Unit, float> _slideStart = new Dictionary<Unit, float>();
    readonly Dictionary<Unit, Vector3> _runDir = new Dictionary<Unit, Vector3>();
    Vector3 _travelDir, _toCam;
    // animators moved by their own clip: the model's resting local pose under the unit
    readonly Dictionary<Animator, Pose> _rootMotion = new Dictionary<Animator, Pose>();
    readonly Dictionary<Unit, Vector3> _lastBody = new Dictionary<Unit, Vector3>();
    readonly Dictionary<Unit, Vector3> _lastRootPos = new Dictionary<Unit, Vector3>();
    readonly HashSet<Unit> _clipTravels = new HashSet<Unit>();

    bool RootMotionState(AnimatorStateInfo st)
    {
        if (rootMotionStateNames == null) return false;
        foreach (string n in rootMotionStateNames) if (!string.IsNullOrEmpty(n) && st.IsName(n)) return true;
        return false;
    }

    // the clip moves the model; that travel is handed to the unit (so the camera, ground and grid follow it)
    void FollowRootMotion(Unit u, Animator a)
    {
        if (!_rootMotion.TryGetValue(a, out Pose rest))
        {
            _rootMotion[a] = new Pose(a.transform.localPosition, a.transform.localRotation);
            a.applyRootMotion = true;
            return;
        }
        if (a.transform == u.transform)
        {
            // the animator is on the unit: root motion moves it directly; keep it on the ground,
            // turned the way its swing ended (mostly across the picture), like the in-place run
            float dt = Time.unscaledDeltaTime;
            Vector3 dir = RunDirection(u, a);
            u.transform.rotation = Quaternion.Slerp(Quaternion.Euler(0f, u.transform.eulerAngles.y, 0f), Quaternion.LookRotation(dir), 1f - Mathf.Exp(-10f * dt));
            // the clip's run part may run in place (only the slide travels): until the clip itself
            // starts travelling, push it forward at Run Speed; once the clip moves, the clip leads
            Vector3 pos = u.transform.position;
            float clipSpeed = 0f;
            if (_lastRootPos.TryGetValue(u, out Vector3 last) && dt > 0f)
            {
                Vector3 d = pos - last; d.y = 0f;
                clipSpeed = d.magnitude / dt;
            }
            if (clipSpeed > runSpeed * 0.6f) _clipTravels.Add(u);
            // the clip's own travel, shortened (a long slide carries it out of the picture)
            if (_clipTravels.Contains(u) && _lastRootPos.TryGetValue(u, out Vector3 prev))
            {
                Vector3 d = pos - prev; d.y = 0f;
                pos = new Vector3(prev.x, pos.y, prev.z) + d * rootMotionScale;
            }
            // the whole in-place run moves at Run Speed (how long it runs is set by the transition's offset into the clip)
            if (!_clipTravels.Contains(u))
                pos += u.transform.forward * runSpeed * Mathf.Clamp01(1f - clipSpeed / Mathf.Max(0.1f, runSpeed)) * dt;
            u.transform.position = Ground(pos);
            _lastRootPos[u] = u.transform.position;
            return;
        }
        Vector3 moved = a.transform.position - u.transform.TransformPoint(rest.position);
        Quaternion turned = a.transform.rotation * Quaternion.Inverse(u.transform.rotation * rest.rotation);
        moved.y = 0f;
        float yaw = turned.eulerAngles.y;
        u.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * u.transform.rotation;
        u.transform.position = Ground(u.transform.position + moved);
        a.transform.localPosition = rest.position;
        a.transform.localRotation = rest.rotation;
    }

    // it runs where its body points when the run starts (the end of its swing), not a fixed side
    Vector3 RunDirection(Unit u, Animator a)
    {
        if (_runDir.TryGetValue(u, out Vector3 dir)) return dir;
        dir = _lastBody.TryGetValue(u, out Vector3 body) ? body : a.isHuman ? a.bodyRotation * Vector3.forward : u.transform.forward;
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : _travelDir;
        // keep the side of the picture its body points to, but always ACROSS the picture and a little
        // away from the camera - never at it (a clip may start with the body facing the camera)
        Vector3 away = new Vector3(-_toCam.x, 0f, -_toCam.z).normalized;
        Vector3 camRight = Vector3.Cross(Vector3.up, away);
        float side = travelSide != 0 ? travelSide : Vector3.Dot(dir, camRight) >= 0f ? 1f : -1f;
        dir = (camRight * side + away * 0.3f).normalized;
        _runDir[u] = dir;
        return dir;
    }

    void StopRootMotion()
    {
        foreach (var kv in _rootMotion)
        {
            if (kv.Key == null) continue;
            kv.Key.applyRootMotion = false;
            if (kv.Key.GetComponent<Unit>() != null) continue;
            kv.Key.transform.localPosition = kv.Value.position;
            kv.Key.transform.localRotation = kv.Value.rotation;
        }
        _rootMotion.Clear();
    }

    void MoveTravellers(float dt)
    {
        foreach (Unit u in _travellers)
        {
            if (u == null) continue;
            Animator a = u.GetComponentInChildren<Animator>();
            if (a == null) continue;
            AnimatorStateInfo st = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
            // where the body points in the pose BEFORE the travel (the end of the swing) picks the side it runs to
            if (!_runDir.ContainsKey(u) && !a.IsInTransition(0) && a.isHuman && !RootMotionState(st) && !st.IsName(runStateName) && !st.IsName(slideStateName))
                _lastBody[u] = a.bodyRotation * Vector3.forward;
            if (RootMotionState(st) || _rootMotion.ContainsKey(a))
            {
                FollowRootMotion(u, a);
                continue;
            }
            float speed;
            if (st.IsName(runStateName)) speed = runSpeed;
            else if (st.IsName(slideStateName))
            {
                if (!_slideStart.ContainsKey(u)) _slideStart[u] = Time.unscaledTime;
                speed = runSpeed * Mathf.Clamp01(1f - (Time.unscaledTime - _slideStart[u]) / Mathf.Max(0.1f, slideSeconds));
            }
            else continue;
            if (speed <= 0f) continue;
            Vector3 dir = RunDirection(u, a);
            u.transform.rotation = Quaternion.Slerp(u.transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-10f * dt));
            u.transform.position = Ground(u.transform.position + dir * speed * dt);
        }
    }

    static Vector3 Ground(Vector3 p)
    {
        if (DeathAftermath.GroundY(p, out float y)) p.y = y;
        return p;
    }

    static void PlaceFacing(Unit u, Vector3 pos, Vector3 camPos)
    {
        u.transform.position = pos;
        Vector3 f = camPos - pos; f.y = 0f;
        if (f.sqrMagnitude > 0.001f) u.transform.rotation = Quaternion.LookRotation(f.normalized);
    }

    // the character's win pose: int "MVP" (1 = the MVP, 0 = not) then trigger "Win"; else a "Victory" trigger
    static void PlayWinPose(Unit u, bool isMvp)
    {
        Animator a = u.GetComponentInChildren<Animator>();
        if (a == null) return;
        bool win = false, victory = false;
        foreach (AnimatorControllerParameter p in a.parameters)
        {
            if (p.name == "MVP" && p.type == AnimatorControllerParameterType.Int) a.SetInteger("MVP", isMvp ? 1 : 0);
            if (p.name == "Win" && p.type == AnimatorControllerParameterType.Trigger) win = true;
            if (p.name == "Victory" && p.type == AnimatorControllerParameterType.Trigger) victory = true;
        }
        if (win) a.SetTrigger("Win"); else if (victory) a.SetTrigger("Victory");
    }

    IEnumerator FlashTo(float target, float seconds)
    {
        Color c = _flash.color; float from = c.a;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            c.a = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds)); _flash.color = c;
            yield return null;
        }
        c.a = target; _flash.color = c;
    }

    // ---- dim
    const float DimAlpha = 0.68f;
    Image _dim;
    void SetDim(float a) { if (_dim != null) { var c = _dim.color; c.a = a; _dim.color = c; } }
    IEnumerator FadeDim(float a, float b, float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { SetDim(Mathf.Lerp(a, b, t / s)); yield return null; }
        SetDim(b);
    }

    // ---- lighter rendering during the shot (global settings: always put back)
    bool _shotQuality;
    float _keepFar, _keepShadow, _keepLod;
    readonly List<(Terrain t, float detail, float billboard)> _keepTerrains = new List<(Terrain, float, float)>();
    Camera _shotCam;

    void ApplyShotQuality(Camera cam)
    {
        if (_shotQuality) return;
        _shotQuality = true; _shotCam = cam;
        _keepFar = cam.farClipPlane; _keepShadow = QualitySettings.shadowDistance; _keepLod = QualitySettings.lodBias;
        _keepFov = cam.fieldOfView; cam.fieldOfView = shotFieldOfView;
        cam.farClipPlane = Mathf.Min(cam.farClipPlane, shotFarClip);
        QualitySettings.shadowDistance = Mathf.Min(_keepShadow, shotShadowDistance);
        QualitySettings.lodBias = Mathf.Min(_keepLod, shotLodBias);
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (urp != null)
        {
            _keepUrpShadow = urp.shadowDistance; urp.shadowDistance = Mathf.Min(urp.shadowDistance, shotShadowDistance);
            _keepScale = urp.renderScale; urp.renderScale = Mathf.Min(urp.renderScale, shotRenderScale);
        }
        _keepTerrains.Clear();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            if (t == null) continue;
            _keepTerrains.Add((t, t.detailObjectDistance, t.treeBillboardDistance));
            t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, shotGrassDistance);
            t.treeBillboardDistance = Mathf.Min(t.treeBillboardDistance, shotTreeBillboardDistance);
        }
    }
    float _keepUrpShadow = -1f, _keepScale = 1f, _keepFov = 60f;

    void RestoreShotQuality()
    {
        if (!_shotQuality) return;
        _shotQuality = false;
        if (_shotCam != null) { _shotCam.farClipPlane = _keepFar; _shotCam.fieldOfView = _keepFov; }
        QualitySettings.shadowDistance = _keepShadow; QualitySettings.lodBias = _keepLod;
        var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (urp != null && _keepUrpShadow >= 0f) { urp.shadowDistance = _keepUrpShadow; urp.renderScale = _keepScale; }
        foreach (var k in _keepTerrains) if (k.t != null) { k.t.detailObjectDistance = k.detail; k.t.treeBillboardDistance = k.billboard; }
        _keepTerrains.Clear();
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
        if (_subtitle.gameObject.activeSelf) yield return Fade(_subtitle, 0f, 1f, Speed(0.3f));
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

    // the screen's own 2D sound source (SFX volume), for the level-up sound
    AudioSource _sfx;
    AudioSource Sfx()
    {
        if (_sfx == null)
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false; _sfx.spatialBlend = 0f; _sfx.ignoreListenerPause = true;
            AudioManager.Route(_sfx, AudioCategory.SFX);
        }
        return _sfx;
    }

    IEnumerator FillPage(List<BattleResults.UnitResult> units, int first)
    {
        var levels = new int[_cards.Count];
        for (int i = 0; i < _cards.Count; i++) if (first + i < units.Count) levels[i] = units[first + i].levelBefore;
        // nobody on this page gains EXP (e.g. a character who fell): no counting, no ticking sound
        bool anyGain = false;
        for (int i = 0; i < _cards.Count; i++) if (first + i < units.Count && units[first + i].gained > 0) anyGain = true;
        float s = anyGain ? Speed(expFillSeconds) : 0f;
        float tick = 0f;
        for (float t = 0f; t <= s; t += Time.unscaledDeltaTime)
        {
            float k = s > 0f ? Mathf.Clamp01(t / s) : 1f;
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
            if (anyGain && tick > 0.09f && k < 1f) { tick = 0f; UiSounds.UpDown(); }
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
        if (levelUpSound != null) Sfx().PlayOneShot(levelUpSound, levelUpVolume);
        else UiSounds.Confirm();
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
        // the banner art has two empty plates: the title (gilded text with its light sweep) in the big one, the
        // subtitle in the small one - "Battle Completed", or "But at What Cost?" when a party member died
        bool someoneDied = false;
        foreach (BattleStats.Entry e in BattleStats.All) if (e.died) someoneDied = true;
        _artEN.SetActive(true);
        _title.gameObject.SetActive(true); _subtitle.gameObject.SetActive(true);
        _title.text = TVictory.Current;
        _title.enableAutoSizing = true; _title.fontSizeMax = Mathf.Max(_title.fontSizeMax, 140f); _title.fontSizeMin = 60f;
        _subtitle.text = (someoneDied ? TAtWhatCost : TCompleted).Current;
        _subtitle.enableAutoSizing = true; _subtitle.fontSizeMax = Mathf.Max(_subtitle.fontSizeMax, 28f); _subtitle.fontSizeMin = 16f;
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
                                 || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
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
        _dim = T<Image>("Dim");
        Transform bd = transform.Find("Backdrop");
        if (bd == null)
        {
            var r = NewRect("Backdrop", transform); r.SetAsFirstSibling(); Stretch(r);
            r.gameObject.AddComponent<RawImage>().raycastTarget = false;
            bd = r;
        }
        _backdrop = bd.GetComponent<RawImage>();
        _backdrop.gameObject.SetActive(false);
        _bannerGroup = T<CanvasGroup>("Banner"); _banner = (RectTransform)_bannerGroup.transform;
        _bodyGroup = T<CanvasGroup>("Body"); _body = (RectTransform)_bodyGroup.transform;
        _halo = T<RectTransform>("Banner/Halo"); _haloImg = _halo.GetComponent<Image>();
        _sparks = T<RectTransform>("Banner/Sparks");
        _artEN = T<RectTransform>("Banner/Art").gameObject;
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
        _continue = T<TMP_Text>("Body/ContinueButton/Text");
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
        BindLevelUpPanel();
    }

    TC T<TC>(string path) where TC : Component
    {
        Transform t = transform.Find(path);
        if (t == null) { Debug.LogError("[VictoryScreen] missing '" + path + "' in the prefab", this); return null; }
        return t.GetComponent<TC>();
    }

    GameObject _artEN;        // the banner art (two empty plates: the title and subtitle are text)

    // Composition (art pixels, top-left origin): the banner (VictoryBanner, 1661 x 546) at 0,0 and the panels
    // (VictoryBody, 1533 x 591) at 65,345 -> 1661 x 936, scaled by K into the 1920 x 1080 canvas, centred.
    const float K = 1.1f, MX = 830.5f, MY = 468f, BodyX = 65f, BodyY = 345f;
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
        Sprite S(string n)
        {
            Sprite one = Resources.Load<Sprite>(Art + n);
            if (one != null) return one;
            Sprite[] all = Resources.LoadAll<Sprite>(Art + n);     // imported as Multiple (e.g. TopVictoryPortraitFrame_0)
            return all.Length > 0 ? all[0] : null;
        }
        Sprite glow = Resources.Load<Sprite>("UI/BatlleOptionsMenu/Glow");

        var root = (RectTransform)transform;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 31000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var cg = gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f;

        var backdrop = NewRect("Backdrop", root); Stretch(backdrop);
        backdrop.gameObject.AddComponent<RawImage>().raycastTarget = false;
        backdrop.gameObject.SetActive(false);
        Stretch(NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.68f)).rectTransform);

        // ---- body (the two panels and the Continue plate); the banner goes over it
        var bodyRt = NewGroup("Body", root);
        var bodyArt = NewImage("Art", bodyRt, S("VictoryBody"), Color.white); PlaceBox(bodyArt.rectTransform, BodyX, BodyY, BodyX + 1533, BodyY + 591);
        var units = NewText("UnitsTitle", bodyRt, font, 40, HeaderColor, TextAlignmentOptions.Center); PlaceBox(units.rectTransform, 300, 436, 625, 486);
        var rewards = NewText("RewardsTitle", bodyRt, font, 40, HeaderColor, TextAlignmentOptions.Center); PlaceBox(rewards.rectTransform, 1040, 436, 1365, 486);
        units.characterSpacing = rewards.characterSpacing = 4f;
        var lineL = NewImage("TitleLine_0", bodyRt, glow, new Color(1f, 0.74f, 0.36f, 0.55f)); PlaceBox(lineL.rectTransform, 175, 488, 750, 496);
        var lineR = NewImage("TitleLine_1", bodyRt, glow, new Color(1f, 0.74f, 0.36f, 0.55f)); PlaceBox(lineR.rectTransform, 915, 488, 1490, 496);

        for (int i = 0; i < 2; i++)
        {
            float y0 = 502f + i * 136f;
            var card = NewGroup("Card_" + i, bodyRt); PlaceBox(card, 150, y0, 775, y0 + 130);
            float cx0 = 150f, w = 625f, h = 130f;
            RectTransform C(string n, float x0, float yy0, float x1, float yy1, RectTransform parent)
            {
                var r = NewRect(n, parent);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(((x0 + x1) * 0.5f - cx0 - w * 0.5f) * K, (h * 0.5f - ((yy0 + yy1) * 0.5f - y0)) * K);
                r.sizeDelta = new Vector2((x1 - x0) * K, (yy1 - yy0) * K);
                return r;
            }
            // the portrait slot (the user's layout, 2026-11-20): SlotBackground, the TOP half of the frame, the portrait
            // (scaled up so the head comes out over that top half), the BOTTOM half of the frame in front
            RectTransform P(string n, Vector2 pos, Vector2 size, float scale)
            {
                var r = NewRect(n, card);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = pos; r.sizeDelta = size; r.localScale = Vector3.one * scale;
                return r;
            }
            var bg = P("Background", new Vector2(-263.5f, 9f), new Vector2(127.6f, 96.5f), 1f).gameObject.AddComponent<Image>();
            bg.sprite = S("SlotBackground"); bg.raycastTarget = false;
            var top = P("TopFrame", new Vector2(-253.4f, -3.5f), new Vector2(233.9f, 204.8f), 1f).gameObject.AddComponent<Image>();
            top.sprite = S("TopVictoryPortraitFrame"); top.raycastTarget = false;
            var portrait = P("Portrait", new Vector2(-263.5f, 43f), new Vector2(125.4f, 98.7f), 1.29f).gameObject.AddComponent<Image>();
            portrait.preserveAspect = true; portrait.raycastTarget = false;
            var bottom = P("BottomFrame", new Vector2(-253.4f, -3.5f), new Vector2(233.9f, 204.8f), 1f).gameObject.AddComponent<Image>();
            bottom.sprite = S("BottomPortraitFrame"); bottom.raycastTarget = false;
            TextIn(C("Name", 305, y0 + 6, 560, y0 + 44, card), font, 34, HeaderColor, TextAlignmentOptions.Left);
            TextIn(C("Level", 600, y0 + 6, 770, y0 + 44, card), font, 30, HeaderColor, TextAlignmentOptions.Right);
            var bar = C("Bar", 305, y0 + 54, 770, y0 + 68, card);
            var track = bar.gameObject.AddComponent<Image>(); track.color = new Color(0.07f, 0.05f, 0.04f, 0.95f); track.raycastTarget = false;
            var edge = bar.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0.8f, 0.6f, 0.33f, 0.8f); edge.effectDistance = new Vector2(1.5f, -1.5f);
            var fillRt = NewRect("Fill", bar);
            fillRt.anchorMin = fillRt.anchorMax = new Vector2(0f, 0.5f); fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero; fillRt.sizeDelta = new Vector2(0f, bar.sizeDelta.y - 4f);
            var fill = fillRt.gameObject.AddComponent<Image>(); fill.color = new Color(1f, 0.74f, 0.3f, 1f); fill.raycastTarget = false;
            var spark = NewImage("Spark", fillRt, glow, new Color(1f, 0.85f, 0.5f, 0.9f)).rectTransform;
            spark.anchorMin = spark.anchorMax = new Vector2(0f, 0.5f); spark.sizeDelta = new Vector2(60f, 34f);
            TextIn(C("Exp", 305, y0 + 74, 520, y0 + 106, card), font, 28, TextColor, TextAlignmentOptions.Left);
            var lu = TextIn(C("LevelUp", 520, y0 + 72, 770, y0 + 106, card), font, 28, Gold, TextAlignmentOptions.Right);
            lu.fontStyle = FontStyles.Bold;
            var ns = TextIn(C("NewSkill", 305, y0 + 106, 770, y0 + 128, card), font, 20, Gold, TextAlignmentOptions.Left);
            ns.fontStyle = FontStyles.Italic;
            var mvp = C("MVP", 142, y0 - 6, 218, y0 + 22, card);
            mvp.localRotation = Quaternion.Euler(0f, 0f, 12f);
            var mvpBg = mvp.gameObject.AddComponent<Image>(); mvpBg.color = new Color(0.55f, 0.08f, 0.1f, 0.95f); mvpBg.raycastTarget = false;
            var mvpEdge = mvp.gameObject.AddComponent<Outline>(); mvpEdge.effectColor = new Color(1f, 0.78f, 0.38f, 1f); mvpEdge.effectDistance = new Vector2(1.5f, -1.5f);
            var mvpText = TextIn(NewRect("Text", mvp), font, 22, Gold, TextAlignmentOptions.Center); Stretch(mvpText.rectTransform);
            mvpText.text = "MVP"; mvpText.fontStyle = FontStyles.Bold;
        }

        _glowSprite = glow;
        BuildLevelUpPanel(bodyRt, font);

        var turns = NewText("Turns", bodyRt, font, 38, HeaderColor, TextAlignmentOptions.Left); PlaceBox(turns.rectTransform, 905, 504, 1140, 552);
        var gold = NewText("Gold", bodyRt, font, 38, HeaderColor, TextAlignmentOptions.Left); PlaceBox(gold.rectTransform, 1150, 504, 1390, 552);

        var slots = NewRect("Slots", bodyRt); PlaceBox(slots, 905, 574, 1500, 672);
        var hl = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 10f * K; hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        // an item slot = SlotBackground behind, the item's icon, VictoryPortraitFrame in front (like the portraits)
        const float slotW = 108f, slotH = slotW * 168f / 213f, ssx = slotW / 213f;
        var tpl = NewRect("SlotTemplate", slots); tpl.sizeDelta = new Vector2(slotW * K, slotH * K);
        var sglow = NewImage("Glow", tpl, glow, new Color(1f, 0.7f, 0.3f, 0.75f)); sglow.rectTransform.sizeDelta = tpl.sizeDelta * 1.5f;
        var sbg = NewImage("Background", tpl, S("ItemSlotBackground"), Color.white); sbg.rectTransform.sizeDelta = tpl.sizeDelta - Vector2.one * (18f * ssx * K * 2f);
        var sicon = NewImage("Icon", tpl, null, Color.white); sicon.preserveAspect = true; sicon.rectTransform.sizeDelta = tpl.sizeDelta * 0.62f;
        var sframe = NewImage("Frame", tpl, S("VictoryPortraitFrame"), Color.white);
        sframe.rectTransform.sizeDelta = new Vector2(338f, 296f) * ssx * K;                      // the whole image; its visible part on the slot
        sframe.rectTransform.anchoredPosition = new Vector2(14.5f, -18f) * ssx * K;
        var scount = TextIn(NewRect("Count", tpl), font, 20, TextColor, TextAlignmentOptions.Center); Stretch(scount.rectTransform);
        scount.textWrappingMode = TextWrappingModes.Normal; scount.margin = new Vector4(8, 8, 8, 8);
        var itemName = NewText("ItemName", bodyRt, font, 26, DimColor, TextAlignmentOptions.Left); PlaceBox(itemName.rectTransform, 905, 678, 1500, 712);
        itemName.fontStyle = FontStyles.Italic;

        var seal = NewGroup("GradeSeal", bodyRt); PlaceBox(seal, 1415, 490, 1515, 590);
        var ring = NewImage("Ring", seal, glow, new Color(1f, 0.72f, 0.3f, 0.65f)); ring.rectTransform.sizeDelta = seal.sizeDelta * 1.6f;
        var disc = NewImage("Disc", seal, null, new Color(0.1f, 0.06f, 0.04f, 0.92f)); disc.rectTransform.sizeDelta = seal.sizeDelta * 0.82f;   // square, tilted
        var discEdge = disc.gameObject.AddComponent<Outline>(); discEdge.effectColor = new Color(1f, 0.78f, 0.38f, 1f); discEdge.effectDistance = new Vector2(2f, -2f);
        var letter = TextIn(NewRect("Letter", seal), font, 70, Gold, TextAlignmentOptions.Center); Stretch(letter.rectTransform);
        letter.rectTransform.offsetMin = new Vector2(0f, 14f); letter.fontStyle = FontStyles.Bold;
        var glabel = TextIn(NewRect("Label", seal), font, 16, DimColor, TextAlignmentOptions.Center);
        glabel.rectTransform.anchorMin = new Vector2(0f, 0f); glabel.rectTransform.anchorMax = new Vector2(1f, 0.32f);
        glabel.rectTransform.offsetMin = glabel.rectTransform.offsetMax = Vector2.zero;

        // the Continue button sits on the panels' bottom plate (its diamonds on the plate's diamonds)
        var btn = NewImage("ContinueButton", bodyRt, S("Continue_Button"), Color.white); PlaceBox(btn.rectTransform, BodyX + 448, BodyY + 350, BodyX + 448 + 708, BodyY + 350 + 236);
        var cont = TextIn(NewRect("Text", btn.rectTransform), font, 40, TextColor, TextAlignmentOptions.Center);
        cont.rectTransform.anchorMin = new Vector2(120f / 708f, 1f - 172f / 236f); cont.rectTransform.anchorMax = new Vector2(520f / 708f, 1f - 84f / 236f);
        cont.rectTransform.offsetMin = cont.rectTransform.offsetMax = Vector2.zero;
        cont.characterSpacing = 4f;

        // ---- banner: the art (two empty plates) + the localized title and subtitle as text
        var bannerRt = NewGroup("Banner", root);
        var halo = NewImage("Halo", bannerRt, glow, new Color(1f, 0.7f, 0.3f, 0.4f)); PlaceBox(halo.rectTransform, 450, 150, 1210, 360);
        var art = NewImage("Art", bannerRt, S("VictoryBanner"), Color.white); PlaceBox(art.rectTransform, 0, 0, 1661, 546);
        var sparks = NewRect("Sparks", bannerRt); PlaceBox(sparks, 548, 205, 1108, 305);
        var title = NewText("Title", bannerRt, font, 140, Color.white, TextAlignmentOptions.Center); PlaceBox(title.rectTransform, 540, 200, 1116, 312);
        title.characterSpacing = 2f; title.fontStyle = FontStyles.Bold;
        title.outlineWidth = 0.18f; title.outlineColor = new Color32(40, 22, 6, 255);
        title.gameObject.AddComponent<TextGoldShine>();
        var sub = NewText("Subtitle", bannerRt, font, 28, HeaderColor, TextAlignmentOptions.Center); PlaceBox(sub.rectTransform, 640, 333, 1012, 368);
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
