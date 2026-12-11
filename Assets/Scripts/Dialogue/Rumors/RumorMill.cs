using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Rumor Mill: every NPC of a city (the children of a root named in the RumorBook, e.g. "NPC`S") that has no
/// dialogue of its own says a rumor in its speech bubble when the player walks by; what they talk about changes with
/// the story (RumorBook sets: after the murder, after the raiders...).
/// - An NPC with its own talk (NPCDialogueTrigger with a dialogue, or a quest line right now - e.g. the errand boy
///   after some quests) never gets a rumor: its bubble goes quiet while it has that talk.
/// - Two NPCs standing together (Pair Distance) share one rumor as a conversation: only one of them holds it, both
///   speak in their own bubbles.
/// - Who says what is random, but fixed for the day (reloading does not reshuffle); a new day or a new story step
///   deals the rumors again.
/// - NPCs without a speech bubble get one copied from an NPC that has one (in play only; the scene is not changed).
/// Off: clear the RumorBook's sets (no sets = the mill does not start and nobody is touched).
/// </summary>
public class RumorMill : MonoBehaviour
{
    const string BookResource = "Rumors/RumorBook";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var book = Resources.Load<RumorBook>(BookResource);
        if (book == null || book.sets.Count == 0) return;
        var go = new GameObject("RumorMill");
        DontDestroyOnLoad(go);
        go.AddComponent<RumorMill>()._book = book;
    }

    class Npc
    {
        public Transform root;
        public NPCDialogueTrigger[] talks;
        public AmbientConversationTrigger trigger;   // its own ambient trigger (made if missing)
        public SpeechBubbleUI bubble;
        public string speakerId;
        public DialogueSequence authored;            // what the scene gave it (restored when the story allows)
        public bool authoredLoop;
        public DialogueSequence runtime;             // the rumor made for it
    }

    RumorBook _book;
    readonly Dictionary<Transform, Npc> _npcs = new Dictionary<Transform, Npc>();
    string _signature;
    float _next;

    void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;

        List<Npc> all = Gather();
        if (all.Count == 0) { _signature = null; return; }

        // the sets that are on now
        var pool = new List<Rumor>();
        RumorSet step = null;
        var on = new List<int>();
        for (int i = 0; i < _book.sets.Count; i++)
        {
            RumorSet s = _book.sets[i];
            if (s == null || !s.when.Met()) continue;
            if (s.exclusive) { on.Clear(); step = s; }
            on.Add(i);
        }

        // who has a talk of their own right now
        var free = new List<Npc>();
        var sig = new System.Text.StringBuilder();
        sig.Append(GameCalendar.Day).Append('|').Append(string.Join(",", on)).Append('|');
        foreach (Npc n in all)
        {
            bool busy = false;
            foreach (var t in n.talks) if (t != null && t.HasTalk) { busy = true; break; }
            if (busy) sig.Append(n.root.name).Append(';');
            else free.Add(n);
        }
        string signature = sig.ToString();
        if (signature == _signature) return;
        _signature = signature;

        foreach (int i in on) pool.AddRange(_book.sets[i].rumors);
        Deal(all, free, pool, step != null && step.keepAuthored, signature);
    }

    // ------------------------------------------------------------------ the NPCs

    List<Npc> Gather()
    {
        var list = new List<Npc>();
        for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;
            foreach (GameObject g in scene.GetRootGameObjects())
            {
                if (!g.activeInHierarchy || !_book.npcRoots.Contains(g.name)) continue;
                foreach (Transform child in g.transform)
                {
                    if (!child.gameObject.activeInHierarchy || child.GetComponentInChildren<Animator>() == null) continue;
                    if (_book.silentNpcs.Contains(child.name)) continue;
                    if (!_npcs.TryGetValue(child, out Npc n)) { n = Make(child); _npcs[child] = n; }
                    if (n != null) list.Add(n);
                }
            }
        }
        // NPCs of unloaded scenes
        var gone = new List<Transform>();
        foreach (var kv in _npcs) if (kv.Key == null) gone.Add(kv.Key);
        foreach (var k in gone) _npcs.Remove(k);
        return list;
    }

    Npc Make(Transform root)
    {
        var n = new Npc { root = root, talks = root.GetComponentsInChildren<NPCDialogueTrigger>(true) };
        n.trigger = root.GetComponentInChildren<AmbientConversationTrigger>(true);
        foreach (SpeechBubbleUI b in root.GetComponentsInChildren<SpeechBubbleUI>(true))
            if (!string.IsNullOrEmpty(b.speakerID) && b.GetComponent<Canvas>() != null) { n.bubble = b; break; }
        if (n.trigger != null) { n.authored = n.trigger.conversationData; n.authoredLoop = n.trigger.loopMainConversation; }
        n.speakerId = n.bubble != null ? n.bubble.speakerID : root.name;
        return n;
    }

    // a speech bubble (and its trigger) for an NPC that has none: a copy of another NPC's "BubbleSpeech"
    bool EnsureBubble(Npc n)
    {
        if (n.bubble != null && n.trigger != null) return true;
        Transform template = null;
        foreach (Npc o in _npcs.Values)
            if (o != null && o.root != null && o.bubble != null && o.trigger != null && o.bubble.transform.parent == o.trigger.transform.parent && o.root.gameObject.activeInHierarchy)
            { template = o.bubble.transform.parent; break; }
        if (template == null) return false;

        // made under an inactive holder: the copy's bubble must not register under the template's speaker ID
        var holder = new GameObject("RumorBubbleHolder"); holder.SetActive(false);
        Transform copy = Instantiate(template.gameObject, holder.transform, false).transform;
        copy.name = "BubbleSpeech (Rumors)";
        var bubble = copy.GetComponentInChildren<SpeechBubbleUI>(true);
        var trigger = copy.GetComponentInChildren<AmbientConversationTrigger>(true);
        if (bubble == null || trigger == null) { Destroy(holder); return false; }
        bubble.speakerID = n.root.name;
        trigger.conversationData = null; trigger.loopMainConversation = true;

        // the same size in the world as the template's, whatever this NPC's scale
        Vector3 want = template.lossyScale, ps = n.root.lossyScale;
        copy.SetParent(n.root, false);
        copy.localPosition = Vector3.zero; copy.localRotation = Quaternion.identity;
        copy.localScale = new Vector3(want.x / Mathf.Max(1e-6f, ps.x), want.y / Mathf.Max(1e-6f, ps.y), want.z / Mathf.Max(1e-6f, ps.z));
        Destroy(holder);

        // over its head (from its model: some NPCs have no solid collider)
        float top = float.MinValue;
        foreach (Renderer r in n.root.GetComponentsInChildren<Renderer>())
            if (r.enabled && !(r is ParticleSystemRenderer) && r.GetComponentInParent<Canvas>() == null) top = Mathf.Max(top, r.bounds.max.y);
        float h = top > float.MinValue ? Mathf.Clamp(top - n.root.position.y, 1f, 3f) + 0.35f : 2.1f;
        bubble.Follow(n.root, h);

        n.bubble = bubble; n.trigger = trigger; n.speakerId = bubble.speakerID;
        return true;
    }

    // ------------------------------------------------------------------ dealing the rumors

    void Deal(List<Npc> all, List<Npc> free, List<Rumor> pool, bool keepAuthored, string signature)
    {
        // everyone with a talk of their own: quiet
        foreach (Npc n in all) if (!free.Contains(n) && n.trigger != null) n.trigger.SetConversation(null, true, true);

        // pairs: the closest two first, each NPC in one pair at most
        var pairs = new List<(Npc a, Npc b, float d)>();
        float max = _book.pairDistance * _book.pairDistance;
        for (int i = 0; i < free.Count; i++)
            for (int j = i + 1; j < free.Count; j++)
            {
                Vector3 d = free[i].root.position - free[j].root.position; d.y = 0f;
                if (d.sqrMagnitude <= max) pairs.Add((free[i], free[j], d.sqrMagnitude));
            }
        pairs.Sort((x, y) => x.d.CompareTo(y.d));
        var taken = new HashSet<Npc>();
        var duos = new List<(Npc a, Npc b)>();
        foreach (var p in pairs)
        {
            if (taken.Contains(p.a) || taken.Contains(p.b)) continue;
            taken.Add(p.a); taken.Add(p.b);
            duos.Add((p.a, p.b));
        }
        var solos = new List<Npc>();
        foreach (Npc n in free) if (!taken.Contains(n)) solos.Add(n);

        var rng = new System.Random(Hash(signature));
        var talks = new List<Rumor>(); var says = new List<Rumor>();
        foreach (Rumor r in pool) if (r != null && r.lines.Count > 0) (r.IsConversation ? talks : says).Add(r);
        var talkDeck = new Deck(talks, rng); var sayDeck = new Deck(says, rng);

        foreach (var (a0, b0) in duos)
        {
            // the scene's own conversation (start of the game): kept, held by whoever has it
            Npc a = a0, b = b0;
            if (keepAuthored && (a.authored != null || b.authored != null))
            {
                if (a.authored == null) { Npc t = a; a = b; b = t; }
                a.trigger.SetConversation(a.authored, a.authoredLoop, false);
                if (b.trigger != null) b.trigger.SetConversation(b.authored == a.authored ? null : b.authored, b.authoredLoop, b.authored == null || b.authored == a.authored);
                continue;
            }
            if (rng.Next(2) == 1) { Npc t = a; a = b; b = t; }          // who starts: random
            Rumor r = talkDeck.Draw();
            if (r == null || !EnsureBubble(a) || !EnsureBubble(b)) { Solo(a, sayDeck, keepAuthored); Solo(b, sayDeck, keepAuthored); continue; }
            a.trigger.SetConversation(Build(a, r, a.speakerId, b.speakerId), true, false);
            b.trigger.SetConversation(null, true, true);
        }
        foreach (Npc n in solos) Solo(n, sayDeck, keepAuthored);
    }

    void Solo(Npc n, Deck deck, bool keepAuthored)
    {
        if (keepAuthored && n.authored != null) { n.trigger.SetConversation(n.authored, n.authoredLoop, false); return; }
        Rumor r = deck.Draw();
        if (r == null || !EnsureBubble(n)) { if (n.trigger != null) n.trigger.SetConversation(null, true, true); return; }
        n.trigger.SetConversation(Build(n, r, n.speakerId, n.speakerId), true, false);
    }

    DialogueSequence Build(Npc owner, Rumor r, string first, string second)
    {
        if (owner.runtime == null) { owner.runtime = ScriptableObject.CreateInstance<DialogueSequence>(); owner.runtime.name = "Rumor (" + owner.root.name + ")"; }
        var seq = owner.runtime;
        // a new object each time: SetConversation sees the change and stops a talk in progress
        var fresh = ScriptableObject.CreateInstance<DialogueSequence>(); fresh.name = seq.name;
        Destroy(seq); owner.runtime = fresh;
        fresh.firstTimeLines = new List<DialogueLine>();
        fresh.randomRepeatedLines = new List<DialogueLine>();
        foreach (RumorLine l in r.lines)
        {
            string en = l.text.en ?? "";
            fresh.firstTimeLines.Add(new DialogueLine
            {
                speakerID = l.speaker == 1 ? second : first,
                speakerName = l.speaker == 1 ? second : first,
                localizedText = l.text,
                displayTime = _book.lineSeconds + en.Length * 0.03f,
            });
        }
        return fresh;
    }

    static int Hash(string s) { unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h; } }

    // draws without repeating until every rumor was used, then shuffles again
    class Deck
    {
        readonly List<Rumor> _all; readonly System.Random _rng; readonly List<Rumor> _left = new List<Rumor>();
        public Deck(List<Rumor> all, System.Random rng) { _all = all; _rng = rng; }
        public Rumor Draw()
        {
            if (_all.Count == 0) return null;
            if (_left.Count == 0) { _left.AddRange(_all); for (int i = _left.Count - 1; i > 0; i--) { int j = _rng.Next(i + 1); var t = _left[i]; _left[i] = _left[j]; _left[j] = t; } }
            Rumor r = _left[_left.Count - 1]; _left.RemoveAt(_left.Count - 1); return r;
        }
    }
}
