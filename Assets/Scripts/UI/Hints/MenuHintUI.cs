using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// One-time tip "Press [Tab] to open the menu" (the button follows the device in use - InputGlyphs {MENU}).
/// Shows once A Day of Rest has started (Mads has given the party its first quest in Kirkestrand) and the player has
/// walked a few steps freely in a district. It fades out by itself after a few seconds, or at once when the menu opens.
/// Shown once per game (remembered in WorldMemory, so in the save file).
/// The look is the prefab Resources/UI/Hints/MenuHint (a copy of the quest toast; parts found by name:
/// Panel, Panel/Header, Panel/Text). Turn the whole thing off by unticking 'Enabled' on the prefab.
/// </summary>
public class MenuHintUI : MonoBehaviour
{
    public const string PrefabResource = "UI/Hints/MenuHint";
    const string MemoryKey = "hint:menu_opened_tip";

    [Tooltip("Id of the quest whose start makes the tip possible (Mads' first quest).")]
    public string afterQuestId = "day_of_rest";
    [Tooltip("Metres the player must walk (after the quest started) before the tip shows.")]
    public float stepsDistance = 6f;
    public float showSeconds = 6f, fadeIn = 0.45f, fadeOut = 0.8f;

    static readonly LocalizedText Header = new LocalizedText("TIP", "DICA");
    static readonly LocalizedText Text = new LocalizedText("Press [{MENU}] to open the menu", "Pressione [{MENU}] para abrir o menu");

    CanvasGroup _group;
    TMP_Text _header, _text;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null || !prefab.activeSelf) return;            // no prefab / switched off = no tip
        var go = Instantiate(prefab);
        go.name = "MenuHint";
        DontDestroyOnLoad(go);
    }

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false;
        _header = transform.Find("Panel/Header")?.GetComponent<TMP_Text>();
        _text = transform.Find("Panel/Text")?.GetComponent<TMP_Text>();
        TextFit.All(gameObject);
    }

    void Start() => StartCoroutine(Run());

    static bool MenuOpen()
    {
        var c = FindAnyObjectByType<InGameMenu.UI.InGameMenuController>();
        return c != null && c.IsOpen;
    }

    QuestData Quest()
    {
        foreach (QuestData q in QuestLog.All()) if (q != null && q.id == afterQuestId) return q;
        return null;
    }

    IEnumerator Run()
    {
        // 1) wait for the quest to have started (or anything later) and the player to be free in a district
        while (true)
        {
            if (WorldMemory.Has(MemoryKey)) yield break;
            QuestData q = Quest();
            if (q != null && QuestLog.StageOf(q) != -1 && InGameMenu.UI.InGameMenuController.MenuAllowed()) break;
            yield return new WaitForSecondsRealtime(0.5f);
        }

        // 2) a few steps
        float walked = 0f; Vector3? last = null;
        while (walked < stepsDistance)
        {
            if (WorldMemory.Has(MemoryKey) || MenuOpen()) { WorldMemory.Set(MemoryKey); yield break; }   // found it alone
            var p = FindAnyObjectByType<PlayerController>();
            bool free = InGameMenu.UI.InGameMenuController.MenuAllowed() && !UIFocus.AnyOpen &&
                        !(DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
            if (p != null && free)
            {
                Vector3 pos = p.transform.position; pos.y = 0f;
                if (last.HasValue) walked += Mathf.Min(1f, Vector3.Distance(pos, last.Value));   // teleports do not count
                last = pos;
            }
            else last = null;
            yield return null;
        }

        // 3) show it
        WorldMemory.Set(MemoryKey);
        if (_header != null) _header.text = Header.Current;
        if (_text != null) InputGlyphs.Bind(_text, () => InputGlyphs.Resolve(Text.Current));
        UiSounds.Confirm();
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            if (MenuOpen()) { _group.alpha = 0f; yield break; }
            _group.alpha = t / fadeIn; yield return null;
        }
        _group.alpha = 1f;
        for (float t = 0f; t < showSeconds; t += Time.unscaledDeltaTime)
        {
            if (MenuOpen() || !InGameMenu.UI.InGameMenuController.MenuAllowed()) { _group.alpha = 0f; yield break; }   // gone at once
            yield return null;
        }
        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            if (MenuOpen()) { _group.alpha = 0f; yield break; }
            _group.alpha = 1f - t / fadeOut; yield return null;
        }
        _group.alpha = 0f;
    }
}
