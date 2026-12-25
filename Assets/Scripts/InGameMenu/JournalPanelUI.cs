using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The in-game menu's JOURNAL tab (DIÁRIO): Gunnar's investigation journal, an open book. The tab exists only while
    /// the player IS Gunnar in Jernborough (Available). Left cover: the markers. WITNESSES (testimonies) and EVIDENCE
    /// (physical evidence) are the same page with different entries: a list, three per page, and on the right the chosen
    /// one with its picture, text and key details (E looks at it closely, with Gunnar's thought). CONTEXT uses the
    /// same page until it has its own. ANALYSIS is AnalysisPageUI.
    /// Keys: it opens with the selector on the MARKERS: W/S changes the section, D or E goes into the page. In the page
    /// W/S choose, A/D turn the page (a sheet crosses the book), A on the first page goes back to the markers.
    /// F / Y goes to the analysis and back; Q back.
    /// The look is the prefab Resources/UI/Menu/JournalPanel (SRPG/Journal/...). Parts are found by name (see Bind).
    /// What was found comes from CaseLog; the texts and the picture are in each ClueData.
    /// </summary>
    public class JournalPanelUI : MonoBehaviour
    {
        [Tooltip("The marker as it is, and lit up (the one that is open).")]
        public Sprite markerIdle, markerOn;
        [Tooltip("Icon of each place: Warehouse, Guard Station, Workshop, Street.")]
        public Sprite[] placeIcons = new Sprite[4];
        [Tooltip("Shown when an entry has no picture.")]
        public Sprite noPicture;
        public Color markerTextOn = new Color(0.98f, 0.88f, 0.62f, 1f), markerTextOff = new Color(0.72f, 0.60f, 0.42f, 1f);
        [Tooltip("Seconds a page takes to turn.")] public float turnSeconds = 0.6f;
        public AudioClip turnSound;
        [Range(0f, 1f)] public float turnVolume = 0.6f;

        static readonly LocalizedText TWitnesses = new LocalizedText("WITNESSES", "TESTEMUNHAS");
        static readonly LocalizedText TEvidence = new LocalizedText("EVIDENCE", "EVIDÊNCIAS");
        static readonly LocalizedText TContext = new LocalizedText("CONTEXT", "CONTEXTO");
        static readonly LocalizedText TAnalysis = new LocalizedText("ANALYSIS", "ANÁLISE");
        static readonly LocalizedText TSubW = new LocalizedText("What the witnesses of the raid told Gunnar.", "O que as testemunhas do ataque contaram ao Gunnar.");
        static readonly LocalizedText TSubE = new LocalizedText("What Gunnar saw with his own eyes.", "O que o Gunnar viu com os próprios olhos.");
        static readonly LocalizedText TSubC = new LocalizedText("What people said. It helps to understand, but proves nothing.", "O que o pessoal comentou. Ajuda a entender, mas não prova nada.");
        static readonly LocalizedText TEmptyC = new LocalizedText("Nothing written yet.\nThe workers may have seen something.", "Nada anotado ainda.\nOs trabalhadores podem ter visto alguma coisa.");
        static readonly LocalizedText TSource = new LocalizedText("Source: {0}", "Fonte: {0}");
        static readonly LocalizedText TPlace = new LocalizedText("Found at: {0}", "Local: {0}");
        static readonly LocalizedText TUsed = new LocalizedText("already analysed", "já analisado"), TUsedE = new LocalizedText("already analysed", "já analisada");
        static readonly LocalizedText TWhere = new LocalizedText("Where", "Onde");
        static readonly LocalizedText TToldBy = new LocalizedText("Told by", "Quem contou");
        static readonly LocalizedText TDetails = new LocalizedText("KEY DETAILS", "PONTOS IMPORTANTES");
        static readonly LocalizedText TView = new LocalizedText("VIEW PICTURE", "VER IMAGEM");
        static readonly LocalizedText TEmpty = new LocalizedText("Nothing written yet.\nTalk to the people of Jernborough.", "Nada anotado ainda.\nConverse com o pessoal de Jernborough.");
        static readonly LocalizedText TEmptyE = new LocalizedText("Nothing found yet.\nLook around the places of the raid.", "Nada encontrado ainda.\nExamine os lugares do ataque.");

        /// <summary>The journal is Gunnar's: only while the player is him, in one of Jernborough's scenes.</summary>
        public static bool Available
        {
            get
            {
                if (!PlayerAvatarSwap.IsInvestigator) return false;
                ExplorationDistrict d = ExplorationDistrict.Current;
                return d != null && d.gameObject.scene.name.StartsWith("Jernborough");
            }
        }

        class Slot { public GameObject root, selected; public Image photo, place; public TMP_Text title, text, source; }

        enum Section { Witnesses, Evidence, Context, Analysis }
        static readonly string[] MarkerNames = { "Witnesses", "Evidence", "Context", "Analysis" };
        static readonly LocalizedText[] MarkerTexts = { TWitnesses, TEvidence, TContext, TAnalysis };

        Section _section = Section.Witnesses;      // the open page
        int _marker;                               // the marker under the selector; -1 = the selector is on the page
        AnalysisPageUI _analysis;
        GameObject _listBack, _analysisBack, _left, _photoRoot;
        readonly int[] _remembered = new int[4];

        readonly List<Slot> _slots = new List<Slot>();
        readonly List<ClueData> _found = new List<ClueData>();
        TMP_Text _title, _sub, _page, _empty, _rTitle, _rText, _rDetails, _view, _vTitle, _vThought;
        readonly TMP_Text[] _rows = new TMP_Text[3];
        Image _photo, _vPhoto;
        GameObject _right, _viewer, _prev, _next;
        RectTransform _sheet;
        int _sel;
        bool _bound, _turning;

        T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }
        GameObject Go(string path) { Transform t = transform.Find(path); return t != null ? t.gameObject : null; }

        void Bind()
        {
            if (_bound) return;
            _bound = true;
            _title = Part<TMP_Text>("Book/LeftPage/Title"); _sub = Part<TMP_Text>("Book/LeftPage/Subtitle");
            _empty = Part<TMP_Text>("Book/LeftPage/Empty"); _page = Part<TMP_Text>("Book/LeftPage/Pages/Page");
            _prev = Go("Book/LeftPage/Pages/Prev"); _next = Go("Book/LeftPage/Pages/Next");
            _photo = Part<Image>("Book/RightPhoto/Picture");
            _right = Go("Book/RightPage");
            _rTitle = Part<TMP_Text>("Book/RightPage/Title"); _rText = Part<TMP_Text>("Book/RightPage/Text"); _rDetails = Part<TMP_Text>("Book/RightPage/DetailsTitle");
            for (int i = 0; i < 3; i++) _rows[i] = Part<TMP_Text>("Book/RightPage/Detail " + (i + 1));
            _view = Part<TMP_Text>("Book/RightPage/ViewButton/Label");
            _sheet = Part<RectTransform>("Book/PageTurn");
            _listBack = Go("Book/Background"); _analysisBack = Go("Book/AnalysisBackground"); _left = Go("Book/LeftPage"); _photoRoot = Go("Book/RightPhoto");
            _analysis = Part<AnalysisPageUI>("Book/Analysis");
            for (int i = 0; i < MarkerNames.Length; i++) { int k = i; Click(Go("Book/Markers/" + MarkerNames[i]), () => ClickMarker(k)); }
            _viewer = Go("Viewer"); _vPhoto = Part<Image>("Viewer/Frame/Mask/Picture"); _vTitle = Part<TMP_Text>("Viewer/Title"); _vThought = Part<TMP_Text>("Viewer/Thought");

            Transform list = transform.Find("Book/LeftPage/Slots");
            for (int i = 0; list != null && i < list.childCount; i++)
            {
                Transform t = list.GetChild(i);
                var s = new Slot
                {
                    root = t.gameObject, selected = t.Find("Selected")?.gameObject,
                    photo = t.Find("Mask/Picture")?.GetComponent<Image>(), place = t.Find("PlaceIcon")?.GetComponent<Image>(),
                    title = t.Find("Title")?.GetComponent<TMP_Text>(), text = t.Find("Text")?.GetComponent<TMP_Text>(), source = t.Find("Source")?.GetComponent<TMP_Text>(),
                };
                int k = i;
                Click(t.gameObject, () => { int at = PageStart + k; if (at == _sel) View(true); else Select(at); });
                _slots.Add(s);
            }
            Click(_prev, () => Turn(-1)); Click(_next, () => Turn(1));
            Click(Go("Book/RightPage/ViewButton"), () => View(true));
            Click(_viewer, () => View(false));
            CaseLog.ClueFound += OnFound;
            LocalizationManager.OnLanguageChanged += OnLanguage;
        }

        static void Click(GameObject go, UnityEngine.Events.UnityAction act)
        {
            var b = go != null ? go.GetComponent<Button>() : null;
            if (b != null) b.onClick.AddListener(act);
        }

        void OnDestroy() { CaseLog.ClueFound -= OnFound; LocalizationManager.OnLanguageChanged -= OnLanguage; }
        void OnFound(ClueData c) { if (isActiveAndEnabled) Rebuild(); }
        void OnLanguage(GameLanguage l) { if (isActiveAndEnabled) Rebuild(); }
        void OnEnable() { Bind(); if (_viewer != null) _viewer.SetActive(false); _marker = (int)_section; _turning = false; if (_sheet != null) _sheet.gameObject.SetActive(false); Rebuild(); }

        int PerPage => Mathf.Max(1, _slots.Count);
        int PageStart => _sel / PerPage * PerPage;
        int Pages => Mathf.Max(1, (_found.Count + PerPage - 1) / PerPage);
        bool Viewing => _viewer != null && _viewer.activeSelf;

        ClueData.Category Kind => _section == Section.Evidence ? ClueData.Category.Evidence : _section == Section.Context ? ClueData.Category.Context : ClueData.Category.Testimony;

        void Rebuild()
        {
            bool analysis = _section == Section.Analysis && _analysis != null;
            if (_listBack != null) _listBack.SetActive(!analysis);
            if (_analysisBack != null) _analysisBack.SetActive(analysis);
            if (_left != null) _left.SetActive(!analysis);
            if (_photoRoot != null) _photoRoot.SetActive(!analysis);
            if (_analysis != null && _analysis.gameObject.activeSelf != analysis) _analysis.gameObject.SetActive(analysis);
            Markers();
            if (analysis) { if (_right != null) _right.SetActive(false); return; }

            _found.Clear();
            _case = CaseLog.Active;
            if (_case != null) foreach (ClueData c in CaseLog.Found(_case)) if (c.category == Kind) _found.Add(c);
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _found.Count - 1));
            bool ev = _section == Section.Evidence, cx = _section == Section.Context;
            Set(_title, (ev ? TEvidence : cx ? TContext : TWitnesses).Current); Set(_sub, (ev ? TSubE : cx ? TSubC : TSubW).Current); Set(_empty, (ev ? TEmptyE : cx ? TEmptyC : TEmpty).Current);
            Set(_rDetails, TDetails.Current); Set(_view, TView.Current);
            Paint();
        }

        CaseData _case;

        void Open(Section s)
        {
            if (s == _section) { Markers(); return; }
            _remembered[(int)_section] = _sel;
            _section = s; _sel = _remembered[(int)s];
            Rebuild();
        }

        void ClickMarker(int i)
        {
            if (Viewing || _turning || (_analysis != null && _section == Section.Analysis && _analysis.Busy)) return;
            UiSounds.Confirm();
            _marker = i; Open((Section)i);
        }

        /// <summary>F / Y: to the analysis page, or from it back to the witnesses.</summary>
        public void ToggleAnalysis()
        {
            if (Viewing || _turning || _analysis == null || (_section == Section.Analysis && _analysis.Busy)) return;
            UiSounds.Confirm();
            bool back = _section == Section.Analysis;
            _marker = back ? (int)Section.Witnesses : -1;
            Open(back ? Section.Witnesses : Section.Analysis);
        }

        void Markers()
        {
            int lit = _marker >= 0 ? _marker : (int)_section;
            for (int i = 0; i < MarkerNames.Length; i++) Marker(MarkerNames[i], MarkerTexts[i], i == lit);
            // the gold frame is only where the selector is
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].selected != null) _slots[i].selected.SetActive(_marker < 0 && PageStart + i == _sel);
            if (_analysis != null) _analysis.Focused = _marker < 0;
        }

        static void Set(TMP_Text t, string s) { if (t != null) t.text = s; }

        void Marker(string n, LocalizedText name, bool on)
        {
            Transform t = transform.Find("Book/Markers/" + n);
            if (t == null) return;
            var plate = t.Find("Plate")?.GetComponent<Image>();
            if (plate != null) { plate.sprite = on ? markerOn : markerIdle; plate.SetNativeSize(); }
            var label = t.Find("Label")?.GetComponent<TMP_Text>();
            if (label != null) { label.text = name.Current; label.color = on ? markerTextOn : markerTextOff; }
            var icon = t.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.color = on ? markerTextOn : markerTextOff;
        }

        void Picture(Image img, ClueData c)
        {
            if (img == null) return;
            img.sprite = c != null && c.icon != null ? c.icon : noPicture;
            img.enabled = img.sprite != null;
            var fit = img.GetComponent<AspectRatioFitter>();        // the picture covers its window, whatever its shape
            if (fit != null && img.sprite != null) fit.aspectRatio = img.sprite.rect.width / img.sprite.rect.height;
        }

        void Paint() { PaintList(); PaintEntry(); }

        // the left page
        void PaintList()
        {
            int start = PageStart;
            for (int i = 0; i < _slots.Count; i++)
            {
                Slot s = _slots[i];
                ClueData c = start + i < _found.Count ? _found[start + i] : null;
                s.root.SetActive(c != null);
                if (c == null) continue;
                Picture(s.photo, c);
                Set(s.title, c.title.Current); Set(s.text, c.ShortText);
                bool ev = c.category == ClueData.Category.Evidence;
                Set(s.source, string.Format((ev ? TPlace : TSource).Current, c.PlaceName) + (CaseLog.IsUsed(_case, c) ? "  ·  " + (ev ? TUsedE : TUsed).Current : ""));
                int p = (int)c.place;
                if (s.place != null) { s.place.sprite = p < placeIcons.Length ? placeIcons[p] : null; s.place.enabled = s.place.sprite != null; }
                if (s.selected != null) s.selected.SetActive(_marker < 0 && start + i == _sel);
            }
            bool any = _found.Count > 0;
            if (_empty != null) _empty.gameObject.SetActive(!any);
            Set(_page, any ? (start / PerPage + 1) + " / " + Pages : "");
            if (_prev != null) _prev.SetActive(start > 0);
            if (_next != null) _next.SetActive(start / PerPage + 1 < Pages);
        }

        // the right page
        void PaintEntry()
        {
            bool any = _found.Count > 0;
            if (_right != null) _right.SetActive(any);
            ClueData sel = any ? _found[_sel] : null;
            Picture(_photo, sel);
            if (_photo != null) _photo.enabled = sel != null && _photo.sprite != null;
            if (sel == null) return;
            Set(_rTitle, sel.title.Current); Set(_rText, sel.text.Current);
            int row = 0;
            foreach (var d in sel.keyDetails) if (row < 2) Row(row++, d.label.Current, d.value.Current);
            if (sel.category == ClueData.Category.Evidence) Row(row++, TWhere.Current, sel.PlaceName);
            else if (!string.IsNullOrEmpty(sel.source.Current)) Row(row++, TToldBy.Current, sel.source.Current);
            for (; row < _rows.Length; row++) if (_rows[row] != null) _rows[row].gameObject.SetActive(false);
        }

        void Row(int i, string label, string value)
        {
            if (i >= _rows.Length || _rows[i] == null) return;
            _rows[i].gameObject.SetActive(true);
            _rows[i].text = "<b>" + label + ":</b> " + value;
        }

        void Select(int i)
        {
            if (_turning || i < 0 || i >= _found.Count || i == _sel) return;
            int from = _sel / PerPage; _sel = i;
            int dir = _sel / PerPage - from;
            if (dir != 0 && _sheet != null && isActiveAndEnabled) { StartCoroutine(TurnPage(dir)); return; }
            UiSounds.UpDown(); Paint();
        }

        /// <summary>Goes to this evidence (if it is in the journal).</summary>
        public void Show(ClueData c)
        {
            if (c == null) return;
            _marker = -1;
            Open(c.category == ClueData.Category.Evidence ? Section.Evidence : c.category == ClueData.Category.Context ? Section.Context : Section.Witnesses);
            int i = _found.IndexOf(c);
            if (i < 0) return;
            _sel = i; Paint();
        }

        // a sheet of paper crosses the book: the page it uncovers is already the new one, the page it lands on changes under it
        System.Collections.IEnumerator TurnPage(int dir)
        {
            _turning = true;
            if (turnSound != null) UiSounds.PlayClip(turnSound, turnVolume);
            if (dir > 0) PaintEntry(); else PaintList();
            var g = _sheet.GetComponent<CanvasGroup>(); Image shade = _sheet.Find("Shade")?.GetComponent<Image>();
            _sheet.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, turnSeconds))
            {
                float x = Mathf.Cos(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI) * dir, lift = 1f - Mathf.Abs(x);     // 1 = on the right page, -1 = on the left one
                _sheet.localScale = new Vector3(x, 1f + 0.05f * lift, 1f);
                if (g != null) g.alpha = Mathf.Clamp01(t * 12f);
                if (shade != null) shade.color = new Color(0.08f, 0.04f, 0.02f, 0.55f * lift);
                yield return null;
            }
            _sheet.localScale = new Vector3(-dir, 1f, 1f);
            Paint();
            for (float t = 0f; t < 1f && g != null; t += Time.unscaledDeltaTime / 0.14f) { g.alpha = 1f - t; yield return null; }
            _sheet.gameObject.SetActive(false);
            _turning = false;
        }

        void Turn(int dir)
        {
            int page = _sel / PerPage + dir;
            if (page < 0 || page >= Pages) return;
            Select(Mathf.Min(page * PerPage, _found.Count - 1));
        }

        void View(bool on)
        {
            if (_viewer == null || on == Viewing || (on && _found.Count == 0)) return;
            if (on)
            {
                ClueData c = _found[_sel];
                Picture(_vPhoto, c); Set(_vTitle, c.title.Current);
                Set(_vThought, string.IsNullOrEmpty(c.thought.Current) ? "" : "<i>\"" + c.thought.Current + "\"</i>");
                UiSounds.Confirm();
            }
            else UiSounds.Cancel();
            _viewer.SetActive(on);
           
        }

        /// <summary>One frame of input while the tab is shown (d = W/S/A/D step, confirm = E).</summary>
        public void Tick(Vector2Int d, bool confirm)
        {
            if (Viewing) { if (confirm) View(false); return; }
            if (_turning) return;
            if (_marker >= 0)
            {
                int m = Mathf.Clamp(_marker - d.y, 0, MarkerNames.Length - 1);
                if (m != _marker) { _marker = m; UiSounds.UpDown(); Open((Section)m); }
                else if ((confirm || d.x > 0) && (_section == Section.Analysis || _found.Count > 0)) { _marker = -1; UiSounds.UpDown(); Markers(); }
                return;
            }
            if (_section == Section.Analysis && _analysis != null)
            {
                if (!_analysis.Tick(d, confirm)) ToMarkers();
                return;
            }
            if (d.y != 0) Select(_sel - d.y);
            else if (d.x < 0 && _sel < PerPage) { ToMarkers(); return; }
            else if (d.x != 0) Turn(d.x);
            if (confirm) View(true);
        }

        void ToMarkers() { _marker = (int)_section; UiSounds.UpDown(); Markers(); }

        /// <summary>Q / Esc: from the picture back to the journal (true); from the journal it is the menu's (false).</summary>
        public bool Back()
        {
            if (!Viewing) return _marker < 0 && _section == Section.Analysis && _analysis != null && _analysis.Back();
            View(false);
            return true;
        }
    }
}
