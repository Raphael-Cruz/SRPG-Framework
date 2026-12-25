using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The journal's ANALYSIS page. Two slots, a testimony and a piece of evidence (empty = only their shadow on the page).
    /// E on a slot lists what can go there; with both filled, EXAMINE CONNECTION makes Gunnar write his notes:
    ///   - they do not belong together: he writes why not, and the slots can be changed;
    ///   - they do: the two cards shrink to the top and two interpretations appear. The one the player picks is kept
    ///     (CaseLog.Interpret), the two entries are used up, and the page is empty again.
    /// Part of the JournalPanel prefab (Book/Analysis); parts are found by name (see Bind). The rules are in CaseLog.
    /// </summary>
    public class AnalysisPageUI : MonoBehaviour
    {
        [Header("Going from the slots to the interpretations")]
        [Tooltip("Seconds the cards take to shrink to the top.")] public float shrinkSeconds = 0.75f;
        [Tooltip("Size of the cards once at the top.")] public float shrunkScale = 0.5f;
        [Tooltip("Where they go, from the top left corner of the book.")] public Vector2 shrunkA = new Vector2(566f, 336f), shrunkB = new Vector2(748f, 336f);
        [Tooltip("Seconds the finished note is left to be read before that.")] public float readSeconds = 1.3f;
        [Range(0f, 1f), Tooltip("EXAMINE CONNECTION while a slot is empty.")] public float disabledAlpha = 0.4f;

        static readonly LocalizedText TTitle = new LocalizedText("ANALYSIS", "ANÁLISE");
        static readonly LocalizedText TSub = new LocalizedText("Put a testimony and a piece of evidence together.", "Junte um depoimento e uma evidência.");
        static readonly LocalizedText TWitness = new LocalizedText("WITNESS STATEMENT", "DEPOIMENTO"), TPhysical = new LocalizedText("PHYSICAL EVIDENCE", "EVIDÊNCIA FÍSICA");
        static readonly LocalizedText TEmptyA = new LocalizedText("Choose a\ntestimony", "Escolha um\ndepoimento"), TEmptyB = new LocalizedText("Choose a piece\nof evidence", "Escolha uma\nevidência");
        static readonly LocalizedText TAsk = new LocalizedText("What does this suggest?", "O que isso sugere?");
        static readonly LocalizedText TExamine = new LocalizedText("EXAMINE CONNECTION", "EXAMINAR CONEXÃO");
        static readonly LocalizedText TConfirm = new LocalizedText("CONFIRM", "CONFIRMAR");
        static readonly LocalizedText TNotes = new LocalizedText("GUNNAR'S NOTES", "NOTAS DO GUNNAR");
        static readonly LocalizedText TListA = new LocalizedText("TESTIMONIES", "DEPOIMENTOS"), TListB = new LocalizedText("PHYSICAL EVIDENCE", "EVIDÊNCIAS FÍSICAS");
        static readonly LocalizedText TNone = new LocalizedText("Nothing to use here for now.", "Nada para usar aqui por enquanto.");
        static readonly LocalizedText TSource = new LocalizedText("Source: {0}", "Fonte: {0}"), TPlace = new LocalizedText("Found at: {0}", "Local: {0}");
        static readonly LocalizedText TClosed = new LocalizedText("The decision is made. There is nothing left to examine.", "A decisão já foi tomada. Não há mais o que examinar.");
        static readonly LocalizedText TOnce = new LocalizedText("Once confirmed, it can't be changed.", "Depois de confirmar, não dá para mudar.");


        enum State { Slots, List, Busy, Choice }

        class Card
        {
            public RectTransform root; public CanvasGroup shadow, card; public GameObject glow;
            public Image photo; public TMP_Text empty, kind, title, text, source;
            public Vector2 home; public float scale;
        }
        class Row { public GameObject root, selected; public Image photo; public TMP_Text title, source; }
        class Option { public RectTransform root; public CanvasGroup group; public GameObject glow; public TMP_Text title, text; public Vector2 home; }

        readonly Card[] _cards = new Card[2];
        readonly Option[] _options = new Option[2];
        readonly List<Row> _rows = new List<Row>();
        readonly ClueData[] _picked = new ClueData[2];
        List<ClueData> _list = new List<ClueData>();
        TMP_Text _title, _sub, _ask, _examineLabel, _status, _names, _question, _confirmLabel, _notesTitle, _listTitle, _listEmpty, _listPage;
        CanvasGroup _askGroup, _examine, _choice, _link, _notes, _listGroup;
        GameObject _examineGlow, _prev, _next;
        HandwrittenNote _note;
        State _state;
        int _focus, _listSel, _opt;
        bool _skip, _bound;
        CaseData _case;
        RectTransform _linkRect; Vector2 _linkHome;

        public bool Busy => _state == State.Busy;
        bool _focused = true;
        /// <summary>False while the selector is on the journal's markers: no gold frame here.</summary>
        public bool Focused { set { if (_focused == value) return; _focused = value; if (_bound) Paint(); } }

        // ------------------------------------------------------------------ parts

        T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }
        GameObject Go(string path) { Transform t = transform.Find(path); return t != null ? t.gameObject : null; }
        static T In<T>(Transform t, string path) where T : Component { Transform c = t.Find(path); return c != null ? c.GetComponent<T>() : null; }
        static void Set(TMP_Text t, string s) { if (t != null) t.text = s; }
        static void Alpha(CanvasGroup g, float a) { if (g != null) g.alpha = a; }
        static void Click(GameObject go, UnityEngine.Events.UnityAction act) { var b = go != null ? go.GetComponent<Button>() : null; if (b != null) b.onClick.AddListener(act); }

        void Bind()
        {
            if (_bound) return;
            _bound = true;
            _title = Part<TMP_Text>("Title"); _sub = Part<TMP_Text>("Subtitle"); _status = Part<TMP_Text>("Status");
            _askGroup = Part<CanvasGroup>("Ask"); _ask = Part<TMP_Text>("Ask/Text");
            _examine = Part<CanvasGroup>("Examine"); _examineLabel = Part<TMP_Text>("Examine/Label"); _examineGlow = Go("Examine/Glow");
            _link = Part<CanvasGroup>("Pair/Link"); if (_link != null) { _linkRect = (RectTransform)_link.transform; _linkHome = _linkRect.anchoredPosition; }
            _choice = Part<CanvasGroup>("Choice"); _names = Part<TMP_Text>("Choice/Names"); _question = Part<TMP_Text>("Choice/Question"); _confirmLabel = Part<TMP_Text>("Choice/Confirm/Label");
            _notes = Part<CanvasGroup>("Notes"); _notesTitle = Part<TMP_Text>("Notes/Title"); _note = Part<HandwrittenNote>("Notes/Text");
            _listGroup = Part<CanvasGroup>("List"); _listTitle = Part<TMP_Text>("List/Title"); _listEmpty = Part<TMP_Text>("List/Empty"); _listPage = Part<TMP_Text>("List/Page");
            _prev = Go("List/Prev"); _next = Go("List/Next");
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                Transform t = transform.Find("Pair/Slot " + (i + 1));
                _cards[i] = new Card
                {
                    root = (RectTransform)t, shadow = In<CanvasGroup>(t, "Shadow"), empty = In<TMP_Text>(t, "Shadow/Text"), card = In<CanvasGroup>(t, "Card"), glow = t.Find("Glow").gameObject,
                    photo = In<Image>(t, "Card/Mask/Picture"), kind = In<TMP_Text>(t, "Card/Kind"), title = In<TMP_Text>(t, "Card/Title"), text = In<TMP_Text>(t, "Card/Text"), source = In<TMP_Text>(t, "Card/Source"),
                    home = ((RectTransform)t).anchoredPosition, scale = t.localScale.x
                };
                Click(t.gameObject, () => { if (_state == State.Slots) { _focus = k; Paint(); OpenList(); } });
                Transform o = transform.Find("Choice/Option " + (i + 1));
                _options[i] = new Option { root = (RectTransform)o, group = o.GetComponent<CanvasGroup>(), glow = o.Find("Glow").gameObject, title = In<TMP_Text>(o, "Title"), text = In<TMP_Text>(o, "Text"), home = ((RectTransform)o).anchoredPosition };
                Click(o.gameObject, () => { if (_state == State.Choice && _opt != k) { _opt = k; UiSounds.UpDown(); Paint(); } });
            }
            Transform rows = transform.Find("List/Rows");
            for (int i = 0; rows != null && i < rows.childCount; i++)
            {
                Transform t = rows.GetChild(i); int k = i;
                _rows.Add(new Row { root = t.gameObject, selected = t.Find("Selected").gameObject, photo = In<Image>(t, "Mask/Picture"), title = In<TMP_Text>(t, "Title"), source = In<TMP_Text>(t, "Source") });
                Click(t.gameObject, () => { if (_state != State.List) return; int at = ListStart + k; if (at == _listSel) Use(); else { _listSel = at; UiSounds.UpDown(); PaintList(); } });
            }
            Click(_prev, () => TurnList(-1)); Click(_next, () => TurnList(1));
            Click(Go("Examine"), () => { if (_state == State.Slots) { _focus = 2; Paint(); Examine(); } });
            Click(Go("Choice/Confirm"), () => { if (_state == State.Choice) Choose(); });
        }

        void OnEnable()
        {
            Bind();
            _case = CaseLog.Active;
            for (int i = 0; i < 2; i++) if (_picked[i] != null && (!CaseLog.Has(_picked[i]) || CaseLog.IsUsed(_case, _picked[i]))) _picked[i] = null;
            LocalizationManager.OnLanguageChanged += OnLanguage;
            Home();
        }

        void OnDisable() { StopAllCoroutines(); LocalizationManager.OnLanguageChanged -= OnLanguage; if (_note != null) _note.Clear(); }
        void OnLanguage(GameLanguage l) { if (_state != State.Busy) Home(); }

        // the page as it opens: the slots in place, the notes empty
        void Home()
        {
            if (_note != null) _note.Clear();
            foreach (Card c in _cards) { c.root.anchoredPosition = c.home; c.root.localScale = Vector3.one * c.scale; Alpha(c.card, 1f); }
            if (_linkRect != null) _linkRect.anchoredPosition = _linkHome;
            foreach (Option o in _options) { o.root.anchoredPosition = o.home; o.root.localScale = Vector3.one; Alpha(o.group, 1f); }
            Alpha(_askGroup, 1f); Alpha(_notes, 1f); ShowChoice(0f); ShowList(false);
            Set(_title, TTitle.Current); Set(_sub, TSub.Current); Set(_ask, TAsk.Current); Set(_examineLabel, TExamine.Current); Set(_confirmLabel, TConfirm.Current); Set(_notesTitle, TNotes.Current);
            Set(_status, CaseLog.IsSolved(_case) ? TClosed.Current : "");
            Go2(State.Slots);
        }

        void Go2(State s) { _state = s; Paint(); }
        void ShowChoice(float a) { if (_choice == null) return; _choice.alpha = a; _choice.blocksRaycasts = a > 0.5f; _choice.gameObject.SetActive(a > 0f); }
        void ShowList(bool on) { if (_listGroup != null) _listGroup.gameObject.SetActive(on); Alpha(_notes, on ? 0f : 1f); }

        bool Both => _picked[0] != null && _picked[1] != null;

        void Paint()
        {
            for (int i = 0; i < 2; i++)
            {
                Card c = _cards[i]; ClueData d = _picked[i];
                if (c.shadow != null) c.shadow.gameObject.SetActive(d == null);
                if (c.card != null) c.card.gameObject.SetActive(d != null);
                c.glow.SetActive((_focused && _state == State.Slots && _focus == i) || (_state == State.List && _focus == i));
                Set(c.empty, (i == 0 ? TEmptyA : TEmptyB).Current); Set(c.kind, (i == 0 ? TWitness : TPhysical).Current);
                if (d == null) continue;
                Picture(c.photo, d);
                Set(c.title, d.title.Current); Set(c.text, d.ShortText); Set(c.source, From(d));
            }
            if (_state == State.Slots || _state == State.List)
            {
                Alpha(_examine, Both ? 1f : disabledAlpha);
                Alpha(_link, Both ? 1f : 0.25f);
                if (_examine != null) _examine.blocksRaycasts = true;
            }
            if (_examineGlow != null) _examineGlow.SetActive(_focused && _state == State.Slots && _focus == 2);
            for (int i = 0; i < 2; i++)
            {
                _options[i].glow.SetActive(_state == State.Choice && _opt == i);
                if (_state != State.Choice) continue;
                Alpha(_options[i].group, _opt == i ? 1f : 0.72f);
                _options[i].root.localScale = Vector3.one * (_opt == i ? 1.03f : 0.98f);
            }
        }

        static string From(ClueData d) => d.category == ClueData.Category.Evidence ? string.Format(TPlace.Current, d.PlaceName) : string.Format(TSource.Current, d.source.Current);

        static void Picture(Image img, ClueData c)
        {
            if (img == null) return;
            img.sprite = c.icon; img.enabled = c.icon != null;
            var fit = img.GetComponent<AspectRatioFitter>();
            if (fit != null && c.icon != null) fit.aspectRatio = c.icon.rect.width / c.icon.rect.height;
        }

        // ------------------------------------------------------------------ keys (from JournalPanelUI)

        /// <summary>One frame of input. False = the player went left, out of the page (to the markers).</summary>
        public bool Tick(Vector2Int d, bool confirm)
        {
            switch (_state)
            {
                case State.Slots:
                    if (d.x < 0 && _focus != 1) return false;
                    int f = _focus;
                    if (d.x != 0) { if (_focus < 2) f = d.x > 0 ? 1 : 0; }
                    else if (d.y < 0) f = 2;
                    else if (d.y > 0 && _focus == 2) f = 0;
                    if (f != _focus) { _focus = f; UiSounds.UpDown(); Paint(); }
                    else if (confirm) { if (_focus == 2) Examine(); else OpenList(); }
                    break;
                case State.List:
                    if (d.y != 0) { int n = Mathf.Clamp(_listSel - d.y, 0, Mathf.Max(0, _list.Count - 1)); if (n != _listSel) { _listSel = n; UiSounds.UpDown(); PaintList(); } }
                    else if (d.x != 0) TurnList(d.x);
                    else if (confirm) Use();
                    break;
                case State.Busy:
                    if (confirm) _skip = true;
                    break;
                case State.Choice:
                    if (d.x != 0) { int o = d.x > 0 ? 1 : 0; if (o != _opt) { _opt = o; UiSounds.UpDown(); Paint(); } }
                    else if (confirm) Choose();
                    break;
            }
            return true;
        }

        /// <summary>Q / Esc: one step back inside the page (true), or nothing left to go back from (false).</summary>
        public bool Back()
        {
            switch (_state)
            {
                case State.List: UiSounds.Cancel(); CloseList(); return true;
                case State.Busy: _skip = true; return true;
                case State.Choice: UiSounds.Cancel(); Home(); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ the list of what can go in a slot

        int PerPage => Mathf.Max(1, _rows.Count);
        int ListStart => _listSel / PerPage * PerPage;

        void OpenList()
        {
            if (CaseLog.IsSolved(_case)) { UiSounds.Cancel(); return; }
            var kind = _focus == 0 ? ClueData.Category.Testimony : ClueData.Category.Evidence;
            _list = CaseLog.Found(_case).FindAll(c => c.category == kind && !CaseLog.IsUsed(_case, c));
            _listSel = Mathf.Max(0, _list.IndexOf(_picked[_focus]));
            UiSounds.Confirm();
            Set(_listTitle, (_focus == 0 ? TListA : TListB).Current); Set(_listEmpty, _list.Count == 0 ? TNone.Current : "");
            if (_note != null) _note.Clear();
            ShowList(true); PaintList(); Go2(State.List);
        }

        void CloseList() { ShowList(false); Go2(State.Slots); }

        void PaintList()
        {
            int start = ListStart, pages = Mathf.Max(1, (_list.Count + PerPage - 1) / PerPage);
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i]; ClueData c = start + i < _list.Count ? _list[start + i] : null;
                r.root.SetActive(c != null);
                if (c == null) continue;
                Picture(r.photo, c); Set(r.title, c.title.Current); Set(r.source, From(c));
                r.selected.SetActive(start + i == _listSel);
            }
            Set(_listPage, pages > 1 ? (start / PerPage + 1) + " / " + pages : "");
            if (_prev != null) _prev.SetActive(start > 0);
            if (_next != null) _next.SetActive(start / PerPage + 1 < pages);
        }

        void TurnList(int dir)
        {
            int page = _listSel / PerPage + dir;
            if (_state != State.List || page < 0 || page * PerPage >= _list.Count) return;
            _listSel = page * PerPage; UiSounds.UpDown(); PaintList();
        }

        void Use()
        {
            if (_listSel >= _list.Count) return;
            int slot = _focus;
            _picked[slot] = _list[_listSel];
            _focus = Both ? 2 : 1 - slot;                                      // on to what is still missing
            UiSounds.Confirm();
            CloseList();
            StartCoroutine(Drop(_cards[slot]));
        }

        // the card lands on its shadow
        IEnumerator Drop(Card c)
        {
            for (float t = 0f; t < 1f && _state != State.Busy; t += Time.unscaledDeltaTime / 0.22f)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);
                c.root.localScale = Vector3.one * c.scale * Mathf.Lerp(1.1f, 1f, e); Alpha(c.card, Mathf.Lerp(0.3f, 1f, e));
                yield return null;
            }
            c.root.localScale = Vector3.one * c.scale; Alpha(c.card, 1f);
        }

        // ------------------------------------------------------------------ examining

        void Examine()
        {
            if (!Both || CaseLog.IsSolved(_case)) { UiSounds.Cancel(); return; }
            UiSounds.Confirm();
            StartCoroutine(Examining(CaseLog.Match(_case, _picked[0], _picked[1])));
        }

        IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds && !_skip; t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Examining(CaseData.Connection c)
        {
            _skip = false; Go2(State.Busy);
            _note.Write(CaseLog.NoteOf(_case, _picked[0], _picked[1]));
            float k = 0f;
            while (_note.Writing)
            {
                if (_skip) _note.Finish();
                k += Time.unscaledDeltaTime; Alpha(_link, 0.65f + 0.35f * Mathf.Sin(k * 7f));      // the line between the two pulses while he thinks
                yield return null;
            }
            if (c == null)
            {
                Alpha(_link, 0.12f);
                UiSounds.Cancel();
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)                     // the cards shake their heads
                {
                    float x = Mathf.Sin(t * Mathf.PI * 5f) * 7f * (1f - t);
                    foreach (Card q in _cards) q.root.anchoredPosition = q.home + new Vector2(x, 0f);
                    yield return null;
                }
                foreach (Card q in _cards) q.root.anchoredPosition = q.home;
                _focus = 0; Go2(State.Slots); Alpha(_link, 0.12f);
                yield break;
            }
            Alpha(_link, 1f); _skip = false;
            yield return Wait(readSeconds);
            yield return Shrink();
            Set(_names, c.a.title.Current + "  +  " + c.b.title.Current); Set(_question, c.question.Current); Set(_status, "");
            for (int i = 0; i < 2; i++) { Set(_options[i].title, c.Option(i).title.Current); Set(_options[i].text, c.Option(i).text.Current); Alpha(_options[i].group, 0f); }
            ShowChoice(0.01f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                _choice.alpha = Mathf.Clamp01(t * 2f);
                for (int i = 0; i < 2; i++)
                {
                    float e = Mathf.Clamp01(t * 1.5f - i * 0.4f); e = 1f - Mathf.Pow(1f - e, 3f);
                    _options[i].root.anchoredPosition = _options[i].home + new Vector2(0f, -46f * (1f - e)); Alpha(_options[i].group, e);
                }
                yield return null;
            }
            foreach (Option o in _options) o.root.anchoredPosition = o.home;
            ShowChoice(1f); Set(_status, TOnce.Current);
            _opt = 0; Go2(State.Choice);
        }

        // the two cards rise a little, then go small to the top of the page
        IEnumerator Shrink()
        {
            Vector2[] to = { new Vector2(shrunkA.x, -shrunkA.y), new Vector2(shrunkB.x, -shrunkB.y) };
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, shrinkSeconds))
            {
                float up = Mathf.Sin(Mathf.Clamp01(t / 0.28f) * Mathf.PI) * 0.05f, m = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 0.8f));
                for (int i = 0; i < 2; i++)
                {
                    _cards[i].root.anchoredPosition = Vector2.Lerp(_cards[i].home, to[i], m);
                    _cards[i].root.localScale = Vector3.one * _cards[i].scale * (Mathf.Lerp(1f, shrunkScale, m) + up);
                }
                float fade = 1f - Mathf.Clamp01(t * 2.5f);
                Alpha(_askGroup, fade); Alpha(_examine, fade);
                if (_linkRect != null) _linkRect.anchoredPosition = Vector2.Lerp(_linkHome, (to[0] + to[1]) * 0.5f, m);      // still joined
                yield return null;
            }
            for (int i = 0; i < 2; i++) { _cards[i].root.anchoredPosition = to[i]; _cards[i].root.localScale = Vector3.one * _cards[i].scale * shrunkScale; }
            Alpha(_askGroup, 0f); Alpha(_examine, 0f);
            if (_linkRect != null) _linkRect.anchoredPosition = (to[0] + to[1]) * 0.5f;
            if (_examine != null) _examine.blocksRaycasts = false;
        }

        void Choose()
        {
            var c = CaseLog.Match(_case, _picked[0], _picked[1]);
            if (c == null || !CaseLog.Interpret(_case, c, _opt)) { UiSounds.Cancel(); Home(); return; }
            UiSounds.Confirm();
            StartCoroutine(Chosen(_opt));
        }

        IEnumerator Chosen(int k)
        {
            _skip = false; Go2(State.Busy); Set(_status, "");
            _options[k].glow.SetActive(true);
            _note.Burn();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.1f)
            {
                Alpha(_options[1 - k].group, 0.72f * (1f - Mathf.Clamp01(t * 3f)));
                _options[k].root.localScale = Vector3.one * (1.03f + 0.05f * Mathf.Sin(Mathf.Clamp01(t * 2f) * Mathf.PI));
                float gone = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
                _choice.alpha = gone; foreach (Card q in _cards) Alpha(q.card, gone); Alpha(_link, gone);
                yield return null;
            }
            _picked[0] = _picked[1] = null; _focus = 0;
            Home();
        }
    }
}
