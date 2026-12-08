using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Makes objects that stand between the camera and the player fade out, and come back when they move out of the
// way. Added to the camera automatically by ThirdPersonOrbitCamBasic (only works in side view / camera zones).
//
// - Only TALL things fade: at least 'Height Multiple' times the player's own height (4x Ivar = a building, a big
//   tree). Fences, crates, carts, walls, lamp posts never fade.
// - Only when the player is COMPLETELY behind them: thin rays go from the camera to several points of his body
//   (feet, middle, head, left, right) and every one must be blocked by a tall thing. Touching or walking along a
//   wall does nothing. Once faded, a thing stays faded while it still covers part of him (no flicker at the edge).
// - Objects need a COLLIDER to be noticed.
// - Materials of the URP Lit shader fade smoothly (they are copied while faded and restored afterwards).
//   Any other shader can't be faded, so the object stops drawing (its shadow stays) while it is in the way.
// - Big things (the ground, the terrain, anything larger than "Max Object Size") are never touched.
public class CameraOcclusionFader : MonoBehaviour
{
    [Tooltip("Liga/desliga o efeito.")]
    [SerializeField] private bool fade = true;

    [Tooltip("ON = what is in the way switches off at once (its shadow stays). OFF (default) = URP Lit materials fade " +
             "smoothly down to Faded Alpha; they keep writing depth while faded, so a building never shows its own " +
             "inside faces (it does not look deformed).")]
    [SerializeField] private bool hideCompletely = false;

    [Tooltip("Transparencia dos objetos que ficam na frente (0 = invisivel, 1 = normal).")]
    [Range(0f, 1f)]
    [SerializeField] private float fadedAlpha = 0.08f;

    [Tooltip("Velocidade da transicao (maior = mais rapido).")]
    [SerializeField] private float fadeSpeed = 5f;

    [Tooltip("Altura (a partir dos pes) do ponto do personagem que a camera precisa enxergar.")]
    [SerializeField] private float targetHeight = 1.2f;

    [Tooltip("Que camadas podem ficar transparentes. Tire o chao/terreno daqui se ele estiver numa camada propria.")]
    [SerializeField] private LayerMask affectedLayers = ~0;

    [Tooltip("Objetos maiores que isso (em unidades) nunca ficam transparentes: evita sumir com o chao e o cenario inteiro.")]
    [SerializeField] private float maxObjectSize = 25f;

    [Tooltip("So somem objetos com pelo menos esta quantidade de vezes a altura do jogador (medida do proprio modelo, " +
             "ex. Ivar). 4 = predios e arvores grandes; cercas, caixas, muros e postes nunca somem.")]
    [SerializeField] private float heightMultiple = 4f;

    [Tooltip("ON = so some quando o jogador esta COMPLETAMENTE atras do objeto (todos os pontos do corpo dele tapados). " +
             "OFF = basta tapar o meio do corpo.")]
    [SerializeField] private bool requireFullCover = true;

    [Tooltip("Meia largura do corpo do jogador (metros) para os raios dos lados.")]
    [SerializeField] private float bodyHalfWidth = 0.3f;

    private class FadedObject
    {
        public Renderer renderer;
        public Material[] originals;
        public Material[] copies;       // null = the shader can't fade: the object is hidden instead
        public float[] originalAlpha;
        public ShadowCastingMode originalShadows;
        public float alpha = 1f;
        public bool obstructing;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");

    private readonly Dictionary<Renderer, FadedObject> faded = new Dictionary<Renderer, FadedObject>();
    private readonly HashSet<Renderer> obstructing = new HashSet<Renderer>();
    private readonly List<Renderer> finished = new List<Renderer>();

    private ThirdPersonOrbitCamBasic cam;
    private Transform measuredPlayer;
    private float playerHeight = 1.8f;

    // the player's own height, from his model (the rendered bounds), measured once per player
    private float PlayerHeight()
    {
        if (cam.player != measuredPlayer)
        {
            measuredPlayer = cam.player;
            float top = float.MinValue;
            foreach (Renderer r in cam.player.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) top = Mathf.Max(top, r.bounds.max.y);
            playerHeight = top > float.MinValue ? Mathf.Clamp(top - cam.player.position.y, 1f, 3f) : 1.8f;
        }
        return playerHeight;
    }

    private void LateUpdate()
    {
        if (cam == null) cam = GetComponent<ThirdPersonOrbitCamBasic>();

        obstructing.Clear();

        bool active = fade && cam != null && cam.sideView && cam.player != null;
        if (active) FindObstructions();

        foreach (Renderer r in obstructing)
        {
            if (!faded.TryGetValue(r, out FadedObject f))
            {
                f = Begin(r);
                if (f == null) continue;
                faded[r] = f;
            }
            f.obstructing = true;
        }

        finished.Clear();

        foreach (KeyValuePair<Renderer, FadedObject> pair in faded)
        {
            FadedObject f = pair.Value;

            if (f.renderer == null) { finished.Add(pair.Key); continue; }

            if (!obstructing.Contains(pair.Key)) f.obstructing = false;

            float target = f.obstructing ? fadedAlpha : 1f;
            f.alpha = Mathf.MoveTowards(f.alpha, target, fadeSpeed * Time.deltaTime);

            Apply(f);

            if (!f.obstructing && f.alpha >= 1f) finished.Add(pair.Key);
        }

        foreach (Renderer r in finished)
        {
            if (faded.TryGetValue(r, out FadedObject f)) Restore(f);
            faded.Remove(r);
        }
    }

    private void OnDisable()
    {
        foreach (FadedObject f in faded.Values) Restore(f);
        faded.Clear();
    }

    // ------------------------------------------------------------------

    private readonly List<Renderer> rendererBuffer = new List<Renderer>();
    private readonly HashSet<Renderer> hitThisFrame = new HashSet<Renderer>();
    private readonly List<Vector3> samples = new List<Vector3>();

    private void FindObstructions()
    {
        Vector3 from = transform.position;
        Vector3 feet = cam.player.position;
        float h = PlayerHeight();
        Vector3 side = transform.right; side.y = 0f; side = side.sqrMagnitude > 0.001f ? side.normalized * bodyHalfWidth : Vector3.zero;

        samples.Clear();
        samples.Add(feet + Vector3.up * targetHeight);                     // the middle (always)
        if (requireFullCover)
        {
            samples.Add(feet + Vector3.up * 0.25f);                        // feet
            samples.Add(feet + Vector3.up * (h - 0.1f));                   // head
            samples.Add(feet + Vector3.up * targetHeight + side);          // left / right
            samples.Add(feet + Vector3.up * targetHeight - side);
        }

        hitThisFrame.Clear();
        int covered = 0;
        foreach (Vector3 to in samples)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.1f) return;
            RaycastHit[] hits = Physics.RaycastAll(from, dir / dist, dist - 0.05f, affectedLayers, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            foreach (RaycastHit hit in hits)
            {
                Collider c = hit.collider;
                if (c == null || c is TerrainCollider) continue;
                if (c.GetComponentInParent<PlayerController>() != null) continue; // the player
                if (Collect(c, h)) blocked = true;
            }
            if (blocked) covered++;
        }

        // fade only when every point of the player is hidden; what already fades stays while it covers any of him
        bool fullyHidden = covered == samples.Count;
        foreach (Renderer r in hitThisFrame)
            if (fullyHidden || faded.ContainsKey(r)) obstructing.Add(r);
    }

    // The renderers that belong to a collider: its own object and children, else its parent's (a tree whose
    // trunk collider is a sibling of the foliage). Only tall things count (Height Multiple x the player).
    private bool Collect(Collider c, float playerHeight)
    {
        Renderer[] renderers = c.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0 && c.transform.parent != null)
            renderers = c.transform.parent.GetComponentsInChildren<Renderer>();

        rendererBuffer.Clear();
        bool any = false; Bounds b = default;
        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.bounds.size.magnitude > maxObjectSize) continue; // ground, terrain, whole scenery
            rendererBuffer.Add(r);
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return false;
        // the object as a whole (all its pieces, or its collider if taller) must be Height Multiple x the player
        float height = Mathf.Max(b.size.y, c.bounds.size.y);
        if (height < playerHeight * heightMultiple) return false;

        foreach (Renderer r in rendererBuffer) hitThisFrame.Add(r);
        return true;
    }

    private FadedObject Begin(Renderer r)
    {
        if (r == null) return null;

        FadedObject f = new FadedObject
        {
            renderer = r,
            originals = r.sharedMaterials,
            originalShadows = r.shadowCastingMode
        };

        bool canFade = !hideCompletely && f.originals.Length > 0;
        foreach (Material m in f.originals)
            if (m == null || !m.HasProperty(SurfaceId) || !m.HasProperty(BaseColorId)) { canFade = false; break; }

        if (canFade)
        {
            f.copies = new Material[f.originals.Length];
            f.originalAlpha = new float[f.originals.Length];

            for (int i = 0; i < f.originals.Length; i++)
            {
                Material copy = new Material(f.originals[i]);
                f.originalAlpha[i] = copy.GetColor(BaseColorId).a;
                MakeTransparent(copy);
                f.copies[i] = copy;
            }

            r.sharedMaterials = f.copies;
        }

        return f;
    }

    private void Apply(FadedObject f)
    {
        if (f.copies == null)
        {
            // This shader can't fade: hide it (keeping its shadow) while it is in the way.
            bool hidden = f.alpha < 0.999f;
            f.renderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : f.originalShadows;
            return;
        }

        for (int i = 0; i < f.copies.Length; i++)
        {
            Color color = f.copies[i].GetColor(BaseColorId);
            color.a = f.originalAlpha[i] * f.alpha;
            f.copies[i].SetColor(BaseColorId, color);
        }
    }

    private void Restore(FadedObject f)
    {
        if (f == null || f.renderer == null) return;

        if (f.copies != null)
        {
            f.renderer.sharedMaterials = f.originals;
            foreach (Material m in f.copies)
                if (m != null) Destroy(m);
        }
        else
        {
            f.renderer.shadowCastingMode = f.originalShadows;
        }
    }

    // Switches a URP Lit material copy to the transparent surface type.
    private static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        // depth stays on: only the nearest faces of the building are drawn (see-through without its inside faces and
        // back walls showing through - that made faded buildings look deformed); what stands behind is already drawn
        m.SetInt("_ZWrite", 1);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
    }
}
