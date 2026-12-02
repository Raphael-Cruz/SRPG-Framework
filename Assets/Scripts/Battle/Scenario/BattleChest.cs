using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A treasure chest on a battle map. When a player character ends a move on a tile IN FRONT of it (the lock side),
/// the game asks "Open the chest?". Opening it (free: the action is kept):
///   the lid swings open (body + lid meshes cut from the chest model, Art/3D assets/Props/BattleChest), the glow
///   inside goes out, the gold goes to the shared purse (PlayerWallet) and the items to the bag of the character
///   who opened it (PartyInventory). A full bag asks: send it to the War Room chest? No = discard it (confirmed).
/// Put it on the chest's root object; 'Glow' = the light effect inside (switched off when opened).
/// </summary>
public class BattleChest : MonoBehaviour
{
    [Header("Contents")]
    [Tooltip("Item names, exactly as in the item database.")]
    public List<string> items = new List<string> { "Riveted Wood Staff" };
    [Min(0)] public int gold = 350;
    [Tooltip("Icon of the gold in the treasure window (Art/ShopUI/CoinIcon).")]
    public Sprite goldIcon;

    [Header("Look")]
    [Tooltip("The effect inside the chest (e.g. CFXR3 LightGlow A (Loop)): switched off when it opens.")]
    public GameObject glow;
    [Tooltip("The chest's closed model (empty = the first MeshRenderer below this object that is not the glow).")]
    public MeshRenderer closedRenderer;
    public Mesh bodyMesh, lidMesh;
    [Tooltip("Material of the OPEN chest (the chest's own, drawn on both sides so the inside of the walls shows). Empty = the closed chest's.")]
    public Material openMaterial;
    [Tooltip("The lid's hinge, in the closed model's own space (its back edge at the lid line).")]
    public Vector3 hingeLocal = new Vector3(-0.298f, 0.392f, 0f);
    [Tooltip("The lock side (the front), in the closed model's own space.")]
    public Vector3 frontLocal = Vector3.right;
    public float openAngle = 105f;
    public float openSeconds = 0.75f;
    public AudioClip openSound;
    [Range(0f, 1f)] public float openVolume = 1f;

    [Header("Reach")]
    [Tooltip("How far in front of the chest (metres from its front face) a tile's centre may be.")]
    public float frontDepth = 1.6f;
    [Tooltip("How far past the chest's ends (metres) a tile's centre may be, sideways.")]
    public float sideSlack = 0.5f;
    [Tooltip("Max height difference (metres) between the tile and the chest's foot.")]
    public float maxHeightGap = 0.9f;

    public bool Opened { get; private set; }

    static readonly List<BattleChest> All = new List<BattleChest>();
    static readonly LocalizedText AskOpen = new LocalizedText("Open the chest?", "Abrir o baú?");
    static readonly LocalizedText GoldWord = new LocalizedText("Gold", "Ouro");
    static readonly LocalizedText ToShared = new LocalizedText("to the party", "para o grupo");
    static readonly LocalizedText ToBag = new LocalizedText("to {0}", "para {0}");
    static readonly LocalizedText BagFullNote = new LocalizedText("bag full", "bolsa cheia");
    static readonly LocalizedText AskSend = new LocalizedText("{0}'s bag is full (6 items).\nSend the {1} to the War Room chest?",
                                                              "A bolsa de {0} está cheia (6 itens).\nEnviar o {1} para o baú do War Room?");
    static readonly LocalizedText AskDiscard = new LocalizedText("Discard the {0}? It will be lost.", "Descartar o {0}? Ele será perdido.");
    static readonly LocalizedText SendYes = new LocalizedText("Send", "Enviar");
    static readonly LocalizedText SendNo = new LocalizedText("Discard", "Descartar");

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }

    MeshRenderer Closed()
    {
        if (closedRenderer != null) return closedRenderer;
        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
            if (glow == null || !r.transform.IsChildOf(glow.transform)) return closedRenderer = r;
        return null;
    }

    /// <summary>A closed chest this tile is in front of (null = none).</summary>
    public static BattleChest InFrontOf(GridTile tile)
    {
        if (tile == null) return null;
        foreach (BattleChest c in All) if (c != null && !c.Opened && c.IsFront(tile)) return c;
        return null;
    }

    public bool IsFront(GridTile tile)
    {
        MeshRenderer r = Closed();
        if (r == null || tile == null) return false;
        Transform m = r.transform;
        Bounds b = LocalBounds();
        // the tile's centre, in metres, in the chest's frame (x = front, z = along the chest)
        Vector3 d = tile.WorldPosition - m.position;
        Vector3 front = m.TransformDirection(frontLocal).normalized; front.y = 0f; front.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, front);
        float scale = Mathf.Abs(m.lossyScale.x);
        float depthHalf = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(frontLocal.x), Mathf.Abs(frontLocal.y), Mathf.Abs(frontLocal.z)))) * scale;
        float lengthHalf = (Mathf.Abs(frontLocal.x) > 0.5f ? b.extents.z : b.extents.x) * scale;
        float ahead = Vector3.Dot(d, front) - depthHalf, across = Mathf.Abs(Vector3.Dot(d, side));
        return ahead > 0f && ahead <= frontDepth && across <= lengthHalf + sideSlack && Mathf.Abs(d.y) <= maxHeightGap;
    }

    // the closed chest's size in its own space (from the body + lid meshes: the scene's mesh may be static-batched)
    Bounds LocalBounds()
    {
        if (bodyMesh == null) return new Bounds(Vector3.zero, new Vector3(0.6f, 0.6f, 1.4f));
        Bounds b = bodyMesh.bounds;
        if (lidMesh != null) { Bounds l = lidMesh.bounds; l.center += hingeLocal; b.Encapsulate(l); }
        return b;
    }

    // ------------------------------------------------------------------ opening

    /// <summary>A player character ended a move here: offers to open a chest in front of it. 'then' runs when it is
    /// all over (refused, or opened and the loot handed out). Returns false (and does nothing) if there is none.</summary>
    public static bool Offer(Unit unit, Action then)
    {
        if (unit == null || !unit.IsPlayerControlled || unit.CurrentTile == null) return false;
        BattleChest chest = InFrontOf(unit.CurrentTile);
        if (chest == null) return false;
        ConfirmPopupUI.Ask(AskOpen.Current, yes =>
        {
            if (yes) chest.StartCoroutine(chest.OpenRoutine(unit, then));
            else then?.Invoke();
        });
        return true;
    }

    IEnumerator OpenRoutine(Unit opener, Action then)
    {
        Opened = true;
        InputManager input = InputManager.Instance;
        if (input != null) input.GameplayBlocked = true;

        CameraController.Instance?.FocusOnPosition(transform.position);

        // the character turns to the chest
        Vector3 d = transform.position - opener.transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.0001f)
        {
            Quaternion from = opener.transform.rotation, to = Quaternion.LookRotation(d.normalized);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { opener.transform.rotation = Quaternion.Slerp(from, to, t); yield return null; }
            opener.transform.rotation = to;
        }
        yield return new WaitForSeconds(0.15f);

        // swap the closed model for body + lid (they look the same), then swing the lid open
        Transform lidPivot = BuildOpenModel();
        if (openSound != null) UiSounds.PlayClip(openSound, openVolume);
        StartCoroutine(GlowOut());
        StartCoroutine(GoldFlash());
        if (lidPivot != null)
        {
            Quaternion start = lidPivot.localRotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, openSeconds))
            {
                float k = EaseOutBack(Mathf.Clamp01(t));
                lidPivot.localRotation = start * Quaternion.Euler(0f, 0f, openAngle * k);
                yield return null;
            }
            lidPivot.localRotation = start * Quaternion.Euler(0f, 0f, openAngle);
        }
        yield return new WaitForSeconds(0.25f);

        // the loot
        string bag = PartyInventory.Key(opener.Data);
        string who = opener.Data != null ? opener.Data.UnitName : opener.name;
        var rows = new List<LootWindowUI.Row>();
        var overflow = new List<string>();
        if (gold > 0)
        {
            PlayerWallet.Add(gold);
            rows.Add(new LootWindowUI.Row { icon = goldIcon, name = gold + " " + GoldWord.Current, note = ToShared.Current });
        }
        foreach (string item in items)
        {
            if (string.IsNullOrEmpty(item)) continue;
            bool got = PartyInventory.TryAdd(bag, item);
            if (!got) overflow.Add(item);
            DbItem db = ItemDatabase.Find(ItemDatabase.Fallback ?? opener.Data?.ItemDatabaseFile, item);
            rows.Add(new LootWindowUI.Row { icon = db != null ? ItemIcons.Get(db) : null, name = db != null ? db.DisplayName : item,
                                            note = got ? string.Format(ToBag.Current, who) : BagFullNote.Current });
        }

        bool closed = false;
        LootWindowUI.Show(null, rows, () => closed = true);
        while (!closed) yield return null;

        // a full bag: War Room chest, or discard (asked twice)
        foreach (string item in overflow)
        {
            bool settled = false;
            while (!settled)
            {
                bool answered = false, send = false;
                ConfirmPopupUI.Ask(string.Format(AskSend.Current, who, item), y => { send = y; answered = true; }, SendYes.Current, SendNo.Current);
                while (!answered) yield return null;
                if (send) { PartyStorage.Add(item); settled = true; break; }
                answered = false; bool discard = false;
                ConfirmPopupUI.Ask(string.Format(AskDiscard.Current, item), y => { discard = y; answered = true; });
                while (!answered) yield return null;
                settled = discard;                  // "no" goes back to the first question
            }
        }

        if (input != null) input.GameplayBlocked = false;
        Debug.Log($"[BattleChest] {name} opened by {opener.name}: {gold} gold, {string.Join(", ", items)}");
        then?.Invoke();
    }

    Transform BuildOpenModel()
    {
        MeshRenderer closed = Closed();
        if (closed == null || bodyMesh == null || lidMesh == null) return null;
        Transform m = closed.transform;
        var body = new GameObject("Chest Body", typeof(MeshFilter), typeof(MeshRenderer));
        body.transform.SetParent(m, false);
        body.GetComponent<MeshFilter>().sharedMesh = bodyMesh;
        Material[] mats = openMaterial != null ? new[] { openMaterial } : closed.sharedMaterials;
        body.GetComponent<MeshRenderer>().sharedMaterials = mats;
        var pivot = new GameObject("Chest Lid Hinge").transform;
        pivot.SetParent(m, false); pivot.localPosition = hingeLocal;
        var lid = new GameObject("Chest Lid", typeof(MeshFilter), typeof(MeshRenderer));
        lid.transform.SetParent(pivot, false);
        lid.GetComponent<MeshFilter>().sharedMesh = lidMesh;
        lid.GetComponent<MeshRenderer>().sharedMaterials = mats;
        closed.enabled = false;
        return pivot;
    }

    IEnumerator GlowOut()
    {
        if (glow == null) yield break;
        foreach (ParticleSystem ps in glow.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        yield return new WaitForSeconds(0.35f);
        glow.SetActive(false);
    }

    // a short warm burst of light from inside as the lid lifts
    IEnumerator GoldFlash()
    {
        var go = new GameObject("Chest Flash");
        go.transform.position = transform.position + Vector3.up * 0.6f;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.35f); l.range = 4f; l.intensity = 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f) { l.intensity = Mathf.Sin(t * Mathf.PI) * 6f; yield return null; }
        Destroy(go);
    }

    static float EaseOutBack(float t) { const float c1 = 1.4f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); }

    void OnDrawGizmosSelected()
    {
        if (GridManager.Instance == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        foreach (GridTile t in GridManager.Instance.GetComponentsInChildren<GridTile>())
            if (IsFront(t)) Gizmos.DrawCube(t.WorldPosition + Vector3.up * 0.05f, new Vector3(1.2f, 0.1f, 1.2f));
    }
}
