using UnityEngine;

/// <summary>
/// A flat paper poster on a wall that shows the English or Portuguese version of itself, following the player's language
/// (LocalizationManager). Each language has its own quad mesh (the two versions of a poster can have different shapes,
/// e.g. portrait in English and square in Portuguese, so the mesh carries the size and the sheet UVs) and its own material
/// (one per poster sheet). Swaps at once when the language changes, also while the scene is loaded in the background.
/// Runs in edit mode too, so the scene shows the posters in the editor's current language.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class LocalizedPoster : MonoBehaviour
{
    public Mesh meshEnglish;
    public Material materialEnglish;
    public Mesh meshPortuguese;
    public Material materialPortuguese;

    void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += Apply;
        Apply(LocalizationManager.CurrentLanguage);
    }

    void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= Apply;
    }

    void Apply(GameLanguage lang)
    {
        bool pt = lang == GameLanguage.Portuguese;
        var mesh = pt ? meshPortuguese : meshEnglish;
        var mat = pt ? materialPortuguese : materialEnglish;
        if (!mesh || !mat) return;
        var mf = GetComponent<MeshFilter>();
        var mr = GetComponent<MeshRenderer>();
        // assign only on change so edit mode doesn't dirty the scene on every enable
        if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        if (mr.sharedMaterial != mat) mr.sharedMaterial = mat;
    }
}
