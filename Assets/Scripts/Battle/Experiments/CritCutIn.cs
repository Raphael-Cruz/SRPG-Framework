using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// EXPERIMENT (BattleExperiments.critCutIn): a comic-book panel on a critical hit. The screen darkens, the page tears
/// open along a slanted band, the attacker's 'Crit Portrait' (UnitData, e.g. Ivar_Angry) slides in over speed lines
/// and halftone dots, a sound word for the weapon slams down ("SLASH!", "CRACK!"...), the page closes and the blow
/// lands. Only units with a Crit Portrait get it (the party's five).
/// Look = prefab Resources/UI/Battle/CritCutIn (parts by name: Dim, Band, Band/Lines, Band/PortraitPanel/Portrait, Band/Word,
/// Band/Caption, Edges/TearTop, Edges/TearBottom, Flash). Off: untick Crit Cut-In in BattleExperiments, or the prefab root.
/// </summary>
public static class CritCutIn
{
    const string PrefabResource = "UI/Battle/CritCutIn";
    static GameObject _prefab;

    static readonly LocalizedText Caption = new LocalizedText("CRITICAL!", "CRÍTICO!");

    public static bool Wants(Unit attacker)
    {
        if (attacker == null || attacker.Data == null || attacker.Data.CritPortrait == null) return false;
        if (!BattleExperiments.Get().critCutIn) return false;
        if (_prefab == null) _prefab = Resources.Load<GameObject>(PrefabResource);
        return _prefab != null && _prefab.activeSelf;
    }

    static LocalizedText Word(Unit u)
    {
        WeaponType w = u.Data.CharacterClass != null ? u.Data.CharacterClass.Weapon : WeaponType.Sword;
        switch (w)
        {
            case WeaponType.Axe: case WeaponType.DualAxes: case WeaponType.AxeAndShield: return new LocalizedText("THWACK!", "TCHAC!");
            case WeaponType.Dagger: case WeaponType.DualDaggers: return new LocalizedText("SHNK!", "TSIC!");
            case WeaponType.Bow: case WeaponType.Crossbow: return new LocalizedText("THWIP!", "FIUU!");
            case WeaponType.Mace: case WeaponType.MaceAndShield: return new LocalizedText("CRACK!", "CRÁC!");
            case WeaponType.Staff: case WeaponType.Tome: case WeaponType.Relic: return new LocalizedText("FWOOM!", "VUUUM!");
            case WeaponType.Gadget: return new LocalizedText("KA-CHUNK!", "CA-TRAC!");
            default: return new LocalizedText("SLASH!", "ZAS!");
        }
    }

    public static IEnumerator Play(Unit attacker)
    {
        var go = Object.Instantiate(_prefab);
        go.name = "CritCutIn";
        Transform t = go.transform;
        var dim = t.Find("Dim")?.GetComponent<Image>();
        var band = t.Find("Band") as RectTransform;
        var lines = t.Find("Band/Lines") as RectTransform;
        var portrait = (t.Find("Band/PortraitPanel/Portrait") ?? t.Find("Band/Portrait"))?.GetComponent<Image>();
        var word = t.Find("Band/Word")?.GetComponent<TMP_Text>();
        var caption = t.Find("Band/Caption")?.GetComponent<TMP_Text>();
        var top = t.Find("Edges/TearTop") as RectTransform;
        var bottom = t.Find("Edges/TearBottom") as RectTransform;
        var flash = t.Find("Flash")?.GetComponent<Image>();
        if (band == null || portrait == null) { Object.Destroy(go); yield break; }

        portrait.sprite = attacker.Data.CritPortrait;
        portrait.preserveAspect = true;
        var pr = portrait.rectTransform;
        Vector3 ps = pr.localScale; ps.x = Mathf.Abs(ps.x) * (attacker.Data.CritPortraitFlip ? -1f : 1f); pr.localScale = ps;
        if (word != null) word.text = Word(attacker).Current;
        if (caption != null) caption.text = Caption.Current;

        float open = band.sizeDelta.y;                    // the prefab's band height = fully open
        Vector2 portraitEnd = pr.anchoredPosition, portraitStart = portraitEnd + new Vector2(-900f, 0f);
        Vector2 bandHome = band.anchoredPosition;
        Vector3 wordScale = word != null ? word.rectTransform.localScale : Vector3.one;
        float dimAlpha = dim != null ? dim.color.a : 0f;
        Vector2 linesHome = lines != null ? lines.anchoredPosition : Vector2.zero;

        void SetOpen(float h)
        {
            band.sizeDelta = new Vector2(band.sizeDelta.x, h);
            if (top != null) top.anchoredPosition = new Vector2(top.anchoredPosition.x, h * 0.5f);
            if (bottom != null) bottom.anchoredPosition = new Vector2(bottom.anchoredPosition.x, -h * 0.5f);
        }
        void SetAlpha(Graphic g, float a) { if (g == null) return; Color c = g.color; c.a = a; g.color = c; }

        SetOpen(0f); SetAlpha(dim, 0f); SetAlpha(flash, 0f);
        pr.anchoredPosition = portraitStart;
        if (word != null) word.rectTransform.localScale = Vector3.zero;
        if (caption != null) SetAlpha(caption, 0f);

        float hold = Mathf.Max(0.2f, BattleExperiments.Get().cutInHold);

        // 1. the page tears open (0.16 s), the face slides in
        for (float e = 0f; e < 0.18f; e += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(e / 0.16f);
            SetOpen(open * BackOut(k));
            SetAlpha(dim, dimAlpha * k);
            pr.anchoredPosition = Vector2.LerpUnclamped(portraitStart, portraitEnd, CubicOut(Mathf.Clamp01(e / 0.18f)));
            if (lines != null) lines.anchoredPosition = linesHome + new Vector2(-e * 2600f, 0f);
            yield return null;
        }
        SetOpen(open); pr.anchoredPosition = portraitEnd;

        // 2. the sound word slams down: flash + shake, then the panel holds (lines keep rushing, face drifts)
        float total = 0.12f + hold;
        for (float e = 0f; e < total; e += Time.unscaledDeltaTime)
        {
            float s = Mathf.Clamp01(e / 0.1f);
            if (word != null) word.rectTransform.localScale = wordScale * Mathf.Lerp(2.6f, 1f, CubicOut(s));
            if (caption != null) SetAlpha(caption, Mathf.Clamp01((e - 0.08f) / 0.1f));
            SetAlpha(flash, e < 0.16f ? 0.55f * (1f - e / 0.16f) : 0f);
            float shake = e < 0.18f ? 14f * (1f - e / 0.18f) : 0f;
            band.anchoredPosition = bandHome + new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake));
            pr.anchoredPosition = portraitEnd + new Vector2(e * 40f, 0f);
            if (lines != null) lines.anchoredPosition = linesHome + new Vector2(-Mathf.Repeat((0.18f + e) * 2600f, 1000f), 0f);
            yield return null;
        }
        band.anchoredPosition = bandHome;

        // 3. the page closes
        for (float e = 0f; e < 0.13f; e += Time.unscaledDeltaTime)
        {
            float k = 1f - CubicIn(Mathf.Clamp01(e / 0.13f));
            SetOpen(open * k);
            SetAlpha(dim, dimAlpha * k);
            yield return null;
        }
        Object.Destroy(go);
    }

    static float CubicOut(float x) => 1f - Mathf.Pow(1f - x, 3f);
    static float CubicIn(float x) => x * x * x;
    static float BackOut(float x) { const float c = 1.4f; float y = x - 1f; return 1f + (c + 1f) * y * y * y + c * y * y; }
}
