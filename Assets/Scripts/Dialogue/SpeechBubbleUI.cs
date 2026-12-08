using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// A speech bubble over a character (world-space canvas), used by AmbientConversationTrigger. Found by its Speaker ID.
/// The text always fits its bubble: the font shrinks first, and a line too long even then is shown in pages.
/// The bubble is drawn over everything (a wall or a roof between it and the camera never hides it).
/// </summary>
public class SpeechBubbleUI : MonoBehaviour
{
    [Header("Identificação")]
    [Tooltip("ID único deste NPC. Tem que ser EXATAMENTE igual ao Speaker ID no arquivo de conversa.")]
    public string speakerID;

    [Header("UI do Balão")]
    [SerializeField] private GameObject bubbleContainer;
    [SerializeField] private TMP_Text speechText;

    [Header("Configurações")]
    [SerializeField] private float heightOffset = 0.5f;
    [SerializeField] private float horizontalOffset = 0f;
    [Tooltip("Segundos por letra no efeito de digitação.")]
    public float typingSpeed = 0.03f;
    [Tooltip("Pausa em segundos quando o texto enche a caixa, antes de limpar e continuar.")]
    public float pageFlipPause = 1.5f;

    private Transform mainCamera;
    private Vector3 baseWorldPosition;
    private Canvas myCanvas;
    private bool _real;                   // a bubble (canvas / container); a stray component on an NPC root is not one
    private bool _onTop;

    /// <summary>True while the text is being typed (pages included).</summary>
    public bool Busy { get; private set; }

    // Lista Telefônica global
    public static Dictionary<string, SpeechBubbleUI> Registry = new Dictionary<string, SpeechBubbleUI>();

    private void OnEnable()
    {
        if (!string.IsNullOrEmpty(speakerID) && IsBubble()) Registry[speakerID] = this;
    }

    private void OnDisable()
    {
        // only its own entry: another NPC with the same ID keeps working
        if (!string.IsNullOrEmpty(speakerID) && Registry.TryGetValue(speakerID, out var b) && b == this) Registry.Remove(speakerID);
        Busy = false;
    }

    bool IsBubble() => bubbleContainer != null || GetComponent<Canvas>() != null;

    private void Awake()
    {
        _real = IsBubble();
        if (!_real) return;                                  // a stray copy of this script on a character: does nothing
        myCanvas = GetComponent<Canvas>();
        if (myCanvas != null) myCanvas.enabled = false;
        if (bubbleContainer != null) bubbleContainer.SetActive(false);
        if (Camera.main != null) mainCamera = Camera.main.transform;
    }

    private void Start()
    {
        if (!_real) return;
        PlaceOverHead();
    }

    void PlaceOverHead()
    {
        Collider npcCollider = FindMainCollider();
        if (npcCollider != null)
        {
            baseWorldPosition = npcCollider.bounds.center;
            baseWorldPosition.y = npcCollider.bounds.max.y + heightOffset;
        }
        else
        {
            baseWorldPosition = transform.position + new Vector3(0, heightOffset, 0);
        }
        transform.position = baseWorldPosition;
    }

    private Collider FindMainCollider()
    {
        Transform npcRoot = transform;
        while (npcRoot.parent != null)
        {
            if (npcRoot.GetComponent<CharacterController>() != null || npcRoot.GetComponent<Animator>() != null)
                break;
            npcRoot = npcRoot.parent;
        }

        Collider[] colliders = npcRoot.GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders)
        {
            if (!col.isTrigger) return col;
        }
        return GetComponentInParent<Collider>();
    }

    private void LateUpdate()
    {
        if (!_real) return;
        if ((myCanvas != null && myCanvas.enabled) || (bubbleContainer != null && bubbleContainer.activeSelf))
        {
            if (mainCamera == null && Camera.main != null) mainCamera = Camera.main.transform;
            if (mainCamera != null)
            {
                transform.position = baseWorldPosition + (mainCamera.right * horizontalOffset);
                transform.forward = mainCamera.forward;
            }
        }
    }

    /// <summary>A bubble that moves with its speaker (e.g. one made at runtime over the player).</summary>
    public void Follow(Transform speakerRoot, float height)
    {
        _follow = speakerRoot; _followHeight = height;
    }
    Transform _follow; float _followHeight;

    void Update()
    {
        if (_real && _follow != null) baseWorldPosition = _follow.position + Vector3.up * _followHeight;
    }

    public void ShowSpeech(string text)
    {
        if (!_real) return;
        StopAllCoroutines();
        StartCoroutine(Routine_ShowSpeech(text));
    }

    // drawn over the world: the bubble's pictures and text ignore the depth of walls / roofs in front of them
    void DrawOnTop()
    {
        if (_onTop) return;
        _onTop = true;
        const int Always = (int)UnityEngine.Rendering.CompareFunction.Always;
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
        {
            if (g is TMP_Text t)
            {
                // the font's shader doesn't declare the depth-test switch: use the "Overlay" twin (ZTest Always),
                // from a template material in Resources so the shader is in the build, with this font's own values
                Material onTop = TextOnTopTemplate();
                if (onTop != null)
                {
                    var tm = new Material(onTop) { name = t.fontSharedMaterial.name + " (on top)" };
                    tm.CopyPropertiesFromMaterial(t.fontSharedMaterial);
                    t.fontMaterial = tm;
                }
                continue;
            }
            var m = new Material(g.materialForRendering) { name = g.materialForRendering.name + " (on top)" };
            m.SetFloat("unity_GUIZTestMode", Always);
            g.material = m;
        }
        if (myCanvas != null) { myCanvas.overrideSorting = true; myCanvas.sortingOrder = 500; }
    }

    static Material _textOnTop;
    static Material TextOnTopTemplate()
    {
        if (_textOnTop == null) _textOnTop = Resources.Load<Material>("UI/Bubble/BubbleTextOnTop");
        return _textOnTop;
    }

    // letters from a fallback font are drawn by extra sub-meshes with their own material: on top too
    void SubMeshesOnTop()
    {
        if (speechText == null || TextOnTopTemplate() == null) return;
        Shader overlay = TextOnTopTemplate().shader;
        foreach (TMP_SubMeshUI sub in speechText.GetComponentsInChildren<TMP_SubMeshUI>(true))
        {
            Material m = sub.material;
            if (m != null && m.shader != overlay) { m = new Material(m) { shader = overlay }; sub.material = m; }
        }
    }

    [Tooltip("Lines of text the bubble holds; a longer speech is shown in pages (split at the end of a sentence when it can).")]
    [Min(1)] public int maxLines = 2;
    [Tooltip("The font may shrink down to this part of its size before the speech is split in pages (keeps it readable).")]
    [Range(0.5f, 1f)] public float readableScale = 0.8f;
    [Tooltip("Reading time per letter of a page before the next page shows (plus Page Flip Pause).")]
    public float readSecondsPerLetter = 0.035f;

    float _baseSize = -1f;

    private IEnumerator Routine_ShowSpeech(string text)
    {
        Busy = true;
        if (myCanvas != null) myCanvas.enabled = true;
        if (bubbleContainer != null) bubbleContainer.SetActive(true);
        if (speechText == null) { Busy = false; yield break; }
        DrawOnTop();

        // the text wraps in its box and never leaves the bubble: at most 'Max Lines' lines per page, the font a bit
        // smaller when that keeps a page whole, never below a readable size
        if (_baseSize < 0f) _baseSize = speechText.enableAutoSizing ? speechText.fontSizeMax : speechText.fontSize;
        speechText.enableAutoSizing = false;
        speechText.textWrappingMode = TextWrappingModes.Normal;
        speechText.overflowMode = TextOverflowModes.Overflow;

        List<string> pages = Pages(text);
        for (int p = 0; p < pages.Count; p++)
        {
            string page = pages[p];
            speechText.fontSize = SizeFor(page);
            speechText.text = page;
            speechText.maxVisibleCharacters = 0;
            speechText.ForceMeshUpdate();
            SubMeshesOnTop();
            int total = speechText.textInfo.characterCount;
            for (int shown = 1; shown <= total; shown++)
            {
                speechText.maxVisibleCharacters = shown;
                yield return new WaitForSeconds(typingSpeed);
            }
            speechText.maxVisibleCharacters = 99999;
            // time to read it before the next page (the last one stays as long as the speaker's line says)
            if (p < pages.Count - 1) yield return new WaitForSeconds(pageFlipPause + page.Length * readSecondsPerLetter);
        }
        Busy = false;
    }

    bool Fits(string s, float size)
    {
        speechText.fontSize = size;
        speechText.text = s;
        speechText.ForceMeshUpdate();
        return speechText.textInfo.lineCount <= maxLines;
    }

    // the biggest size (from the box's own down to the readable one) that keeps the page in Max Lines
    float SizeFor(string page)
    {
        float min = _baseSize * readableScale;
        for (float size = _baseSize; size > min; size -= 0.5f)
            if (Fits(page, size)) return size;
        return min;
    }

    // the speech cut in pages that fit Max Lines at the readable size: whole sentences when they fit, else whole words
    List<string> Pages(string text)
    {
        var pages = new List<string>();
        float min = _baseSize * readableScale;
        if (string.IsNullOrEmpty(text) || Fits(text, min)) { pages.Add(text ?? ""); return pages; }

        var sentences = new List<string>();
        var m = System.Text.RegularExpressions.Regex.Matches(text, @"[^.!?…]+(?:[.!?…]+[""']?|$)\s*");
        foreach (System.Text.RegularExpressions.Match x in m) if (x.Value.Trim().Length > 0) sentences.Add(x.Value.Trim());
        if (sentences.Count == 0) sentences.Add(text);

        string cur = "";
        foreach (string sentence in sentences)
        {
            string next = cur.Length == 0 ? sentence : cur + " " + sentence;
            if (Fits(next, min)) { cur = next; continue; }
            if (cur.Length > 0) { pages.Add(cur); cur = ""; }
            if (Fits(sentence, min)) { cur = sentence; continue; }
            // a sentence too long for one page: split by words
            foreach (string w in sentence.Split(' '))
            {
                string n2 = cur.Length == 0 ? w : cur + " " + w;
                if (!Fits(n2, min) && cur.Length > 0) { pages.Add(cur); cur = w; }
                else cur = n2;
            }
        }
        if (cur.Length > 0) pages.Add(cur);
        return pages;
    }

    public void HideSpeech()
    {
        if (!_real) return;
        StopAllCoroutines();
        Busy = false;
        if (myCanvas != null) myCanvas.enabled = false;
        if (bubbleContainer != null) bubbleContainer.SetActive(false);
    }
}
