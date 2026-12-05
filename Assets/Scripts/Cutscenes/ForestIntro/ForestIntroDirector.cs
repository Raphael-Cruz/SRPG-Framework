using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ForestIntro
{
    /// <summary>One caption line of the cutscene (speaker + text, English and Portuguese).</summary>
    [Serializable]
    public class CutsceneLine
    {
        [Tooltip("Animations of this line (DialogueActor IDs here: Mads, Ingrid, Gunnar, Ivar, Bandit_Leader, Bandit_Left, Bandit_Right).")]
        public List<DialogueAnimation> animations = new List<DialogueAnimation>();

        public LocalizedText speaker;
        public LocalizedText text;
        [Tooltip("Extra seconds this line stays on screen (added to the automatic time).")]
        public float extraHold;
        [Tooltip("Voice of this line (optional). The caption stays at least until the voice ends.")]
        public AudioClip voiceClip;
        [Range(0f, 1.5f)] public float voiceVolume = 1f;

        public CutsceneLine() { }
        public CutsceneLine(string speakerEn, string speakerPt, string en, string pt)
        {
            speaker = new LocalizedText(speakerEn, speakerPt);
            text = new LocalizedText(en, pt);
        }
    }

    /// <summary>A party member following the path: 'trail' metres behind the leader, 'side' metres to the right (negative = left).</summary>
    [Serializable]
    public class PartyMember
    {
        [Tooltip("Model used after the battle (the battle prefab copy).")]
        public Transform actor;
        [Tooltip("Model used until the battle (e.g. Ivar_Intro, with Idle / Walking / Equip_Weapon; its weapons are switched on by animation events). Empty = 'actor' all the time.")]
        public Transform introActor;
        public float trail;
        public float side;
        [Tooltip("Sound when this character draws the weapon (Equip_Weapon), e.g. OST/Sounds/draw-sword.")]
        public AudioClip equipSound;
        [Tooltip("Seconds into Equip_Weapon when the blade leaves the sheath.")]
        public float equipSoundDelay = 0.35f;

        [NonSerialized] public bool armed;
        /// <summary>The model on screen right now.</summary>
        public Transform Current => !armed && introActor != null ? introActor : actor;
    }

    /// <summary>A bandit: hidden at the start, walks out of the woods to its stop point when the ambush begins.</summary>
    [Serializable]
    public class BanditEntry
    {
        public Transform actor;
        public Transform stopPoint;
        [Tooltip("Death animation; its last frame is the body's pose after the battle. Empty = the controller's death clip.")]
        public AnimationClip deathClip;
    }

    /// <summary>
    /// The mountain-forest intro, driven by code (no Timeline needed):
    ///  1. opens from black (the chapel ends in black and loads this scene);
    ///  2. the party walks down the path, the camera follows over the shoulder with Kirkestrand far ahead; the walk dialogue plays;
    ///  3. the party stops, bandits come out of the woods, the ambush dialogue plays;
    ///  4. BATTLE card (placeholder: the real battle will be called here later), fade;
    ///  5. back in the forest (bandits gone), the after dialogue plays;
    ///  6. the camera rises to the aerial view of the city, the game logo fades in, fade to black, end.
    /// Every position is an object in the scene (path points, stop points, camera shots) so it can be moved by hand.
    /// Captions auto-advance; E / Space / Enter advances a line sooner. The cutscene cannot be skipped.
    /// </summary>
    public class ForestIntroDirector : MonoBehaviour
    {
        [Header("Party")]
        [Tooltip("The path: its children, in order, are the points the party walks through.")]
        public Transform pathRoot;
        [Tooltip("The first member is the leader; the others follow on the same path.")]
        public List<PartyMember> party = new List<PartyMember>();
        public float walkSpeed = 1.5f;
        [Tooltip("Where the party stops for the ambush, as a fraction of the path length (0..1).")]
        [Range(0.05f, 1f)] public float ambushStopAt = 0.8f;
        [Tooltip("Animator bool set while a character walks (ignored if the controller has no such parameter).")]
        public string walkBool = "IsWalking";
        [Tooltip("Animator states played directly (for controllers without parameters, like the *_Intro ones). Case does not matter.")]
        public string walkState = "Walking";
        public string idleState = "Idle";
        public float animationBlend = 0.25f;
        [Tooltip("Each character's animation runs a little faster or slower (+/- this fraction), so the steps never line up.")]
        [Range(0f, 0.25f)] public float animationSpeedVariation = 0.08f;
        [Tooltip("Feet follow the terrain slope (Humanoid models; the controller needs IK Pass).")]
        public bool footIK = true;
        public float turnSpeed = 6f;

        [Header("Bandits")]
        public List<BanditEntry> bandits = new List<BanditEntry>();
        public float banditSpeed = 2.0f;
        [Tooltip("How fast the bandits turn to face the party once they reach their spot.")]
        public float banditFaceTurnSpeed = 14f;

        [Header("Sounds")]
        [Tooltip("Footsteps, synced to the walking feet of the party and the bandits (OST/Sounds/footsteps-on-the-nature-trail*).")]
        public AudioClip[] footstepClips;
        [Range(0f, 1f)] public float footstepVolume = 0.75f;
        [Tooltip("Played where each bandit comes out of the bushes (OST/Sounds/bush_rustling).")]
        public AudioClip bushRustle;
        [Range(0f, 1f)] public float bushRustleVolume = 1f;
        [Tooltip("Mix: the cutscene music sits this much under the sound effects (0.6 = about -4.5 dB), so steps and bushes read over it.")]
        [Range(0.2f, 1f)] public float musicUnderEffects = 0.6f;
        [Tooltip("After the battle the bandits stay where they stood, dead (last frame of their death animation), in a pool of blood.")]
        public bool deadBanditsAfterBattle = true;
        [Tooltip("Same blood as the Industrial District dead NPC (Assets/Art/Blood).")]
        public Material bloodPoolMaterial;
        public Material bloodSplatterMaterial;
        public float bloodPoolSize = 1.7f;
        [Tooltip("Seconds for the pool to spread to full size once the picture fades back in.")]
        public float bloodGrowSeconds = 8f;

        [Header("Camera")]
        public Camera cam;
        [Tooltip("Follow camera, in the leader's frame: x = right, y = up, z = forward (negative = behind).")]
        public Vector3 followOffset = new Vector3(1.4f, 2.0f, -4.8f);
        [Tooltip("The follow camera looks this far ahead of the party (shows the city on the horizon).")]
        public float followLookAhead = 14f;
        public float followLookHeight = 1.5f;
        public float followSmoothTime = 0.6f;
        [Tooltip("Seconds the aim point takes to catch up (smooths the turning).")]
        public float followLookSmoothTime = 0.45f;
        [Tooltip("The path direction is averaged over +/- this many metres (higher = rounder turns).")]
        public float followDirectionSpan = 4f;
        [Tooltip("How fast the camera swings to the new path direction (per second).")]
        public float followTurnRate = 1.5f;
        [Tooltip("Shot used when the bandits appear (empty = keep following).")]
        public Transform ambushShot;
        public float ambushBlendSeconds = 1.6f;
        [Tooltip("Shot used after the battle, while the party talks (empty = follow pose).")]
        public Transform afterShot;
        [Tooltip("Final aerial view of Kirkestrand: the camera rises to this point.")]
        public Transform aerialShot;
        public float craneSeconds = 12f;
        [Tooltip("Extra height of the arc while the camera rises.")]
        public float craneArcHeight = 25f;
        public float farClipPlane = 4000f;
        [Tooltip("Objects turned off during the cutscene (e.g. a free-fly camera).")]
        public List<GameObject> disableDuringCutscene = new List<GameObject>();

        [Header("Distance fog")]
        [Tooltip("During the cutscene the scene fog is replaced by a light distance haze, so the city far away keeps its colours. " +
                 "The scene's own fog settings come back at the end.")]
        public bool overrideFog = true;
        public FogMode fogMode = FogMode.ExponentialSquared;
        [Tooltip("ExponentialSquared 0.0006 = clear forest, city at ~650 m with a light haze. Higher = more haze.")]
        public float fogDensity = 0.0006f;
        [Tooltip("Keep the colour set in the Lighting window.")]
        public bool keepSceneFogColor = true;
        public Color fogColor = new Color(0.72f, 0.80f, 0.86f, 1f);
        [Tooltip("No distance fog at all: only the haze over the city (City Fog). The forest and the mountains stay clear.")]
        public bool fogOnlyOverCity = true;
        [Tooltip("Banks of mist sitting over Kirkestrand (Tools > Cutscenes > Forest Intro - Fog Only Over The City makes it).")]
        public ParticleSystem cityFog;

        [Header("Dialogue")]
        public List<CutsceneLine> walkLines = new List<CutsceneLine>();
        public List<CutsceneLine> ambushLines = new List<CutsceneLine>();
        public List<CutsceneLine> afterLines = new List<CutsceneLine>();
        [Tooltip("Seconds after the fade-in before the walk dialogue begins.")]
        public float walkDialogueDelay = 2.5f;
        public float charactersPerSecond = 40f;
        [Tooltip("A line stays at least this long, plus reading time.")]
        public float minLineSeconds = 2.2f;
        public float readingSecondsPerCharacter = 0.045f;
        public float pauseBetweenLines = 0.35f;
        public TMP_FontAsset textFont;
        public TMP_FontAsset titleFont;
        public Color speakerColor = new Color32(0xC9, 0xA4, 0x5C, 0xFF);
        public bool letterbox = true;
        [Tooltip("Height of each black bar (fraction of the screen). The captions sit inside the bottom bar.")]
        [Range(0f, 0.25f)] public float letterboxSize = 0.13f;

        [Header("Battle (placeholder card)")]
        public LocalizedText battleTitle = new LocalizedText("BATTLE", "BATALHA");
        public LocalizedText battleSubtitle = new LocalizedText(
            "Bandits on the mountain road. (The real battle will be called here.)",
            "Bandidos na estrada da montanha. (A batalha real entrará aqui.)");
        public float battleCardSeconds = 3.5f;
        public UnityEvent onBattle;

        [Header("Logo")]
        [Tooltip("The game logo. Empty = the placeholder title below is shown instead.")]
        public Sprite logo;
        public LocalizedText titlePlaceholder = new LocalizedText("WHEN HEAVEN FALLS", "WHEN HEAVEN FALLS");
        [Tooltip("Seconds into the crane when the logo starts to appear.")]
        public float logoAt = 7f;
        public float logoFadeSeconds = 3f;
        public float logoHoldSeconds = 4f;

        [Header("Performance (only while the cutscene plays, restored after)")]
        [Tooltip("URP shadow distance during the cutscene (metres). Shadows redraw every caster once per cascade: "
               + "the party area needs ~60-80 m. 0 = leave the project setting.")]
        public float cutsceneShadowDistance = 70f;
        [Tooltip("Shadow cascades during the cutscene (every caster is drawn once per cascade). 0 = leave the project setting. "
               + "Measured here: ~2,200 shadow casters = ~2,000 SetPass calls on the CPU.")]
        [Range(0, 4)] public int cutsceneShadowCascades = 2;
        [Tooltip("Terrain mesh precision: higher = fewer terrain triangles far away (5 = very fine, 8-10 is hard to tell apart).")]
        public float terrainPixelError = 8f;
        [Tooltip("Grass/detail drawn up to this distance (metres). 0 = leave the terrain setting. "
               + "The grass mesh here is ~1,400 triangles per tuft: this and the density are the biggest savings.")]
        public float grassDistance = 45f;
        [Tooltip("Fraction of the painted grass that is drawn (1 = all).")]
        [Range(0.05f, 1f)] public float grassDensity = 0.5f;
        [Tooltip("Highest LOD bias during the cutscene (Quality setting; above 1 keeps detailed LODs farther away). 0 = leave it.")]
        public float maxLodBias = 1f;
        [Tooltip("Trees drawn up to this distance (metres). 0 = leave the terrain setting.")]
        public float treeDistance = 0f;
        [Tooltip("Switch off colliders while the cutscene plays (nothing here needs physics: the party walks on the terrain height).")]
        public bool disableCollidersDuringCutscene = true;

        float _oldShadowDistance = -1f;
        float _oldLodBias = -1f;
        int _oldCascades = -1;
        readonly List<Collider> _disabledColliders = new List<Collider>();

        [Tooltip("Write FPS, CPU/GPU times, batches and triangles to the Console every few seconds (for tuning).")]
        public bool logPerformance = true;

        void ApplyPerformance()
        {
            if (logPerformance && GetComponent<PerfProbe>() == null) gameObject.AddComponent<PerfProbe>();
            if (cutsceneShadowDistance > 0f && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            {
                _oldShadowDistance = urp.shadowDistance;
                urp.shadowDistance = Mathf.Min(urp.shadowDistance, cutsceneShadowDistance);
                if (cutsceneShadowCascades > 0 && urp.shadowCascadeCount > cutsceneShadowCascades)
                { _oldCascades = urp.shadowCascadeCount; urp.shadowCascadeCount = cutsceneShadowCascades; }
            }
            foreach (var t in Terrain.activeTerrains)
            {
                if (t == null) continue;
                t.drawInstanced = true;
                if (terrainPixelError > 0f) t.heightmapPixelError = Mathf.Max(t.heightmapPixelError, terrainPixelError);
                if (grassDistance > 0f) t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, grassDistance);
                t.detailObjectDensity = Mathf.Min(t.detailObjectDensity, grassDensity);
                if (treeDistance > 0f) t.treeDistance = Mathf.Min(t.treeDistance, treeDistance);
            }
            if (maxLodBias > 0f && QualitySettings.lodBias > maxLodBias) { _oldLodBias = QualitySettings.lodBias; QualitySettings.lodBias = maxLodBias; }
            if (disableCollidersDuringCutscene)
                foreach (var c in FindObjectsByType<Collider>())
                    if (c != null && c.enabled && !(c is TerrainCollider) && !c.isTrigger) { c.enabled = false; _disabledColliders.Add(c); }
        }

        void RestorePerformance()
        {
            // the URP asset is a project file: always put the shadow distance back (in the Editor it would stay changed)
            if (_oldShadowDistance >= 0f && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = _oldShadowDistance;
                if (_oldCascades > 0) urp.shadowCascadeCount = _oldCascades;
            }
            _oldShadowDistance = -1f; _oldCascades = -1;
            if (_oldLodBias > 0f) { QualitySettings.lodBias = _oldLodBias; _oldLodBias = -1f; }
            foreach (var c in _disabledColliders) if (c != null) c.enabled = true;
            _disabledColliders.Clear();
        }

        void OnApplicationQuit() { RestorePerformance(); }

        [Header("Into the battle")]
        [Tooltip("The screen breaks into dozens of pieces that fall away (instead of a plain fade to black).")]
        public bool shatterIntoBattle = true;
        public ScreenShatter.Settings shatter = new ScreenShatter.Settings();

        [Header("Fades")]
        public float startBlackSeconds = 1f;
        public float fadeInSeconds = 2.5f;
        public float fadeOutSeconds = 1.5f;
        public float endFadeSeconds = 2.5f;

        public enum CaptionLanguage { GameSetting, English, Portuguese }

        [Header("Language")]
        [Tooltip("Language of the captions in this cutscene. GameSetting = the player's language option. "
               + "English / Portuguese force it here only (the player's saved setting is not changed).")]
        public CaptionLanguage captionLanguageOverride = CaptionLanguage.GameSetting;

        string Loc(LocalizedText t)
        {

            switch (captionLanguageOverride)
            {
                case CaptionLanguage.English: return t.Get(GameLanguage.English);
                case CaptionLanguage.Portuguese: return t.Get(GameLanguage.Portuguese);
                default: return t.Current;
            }
        }

        public enum MusicStart { SceneStart, Ambush }

        [Header("Music")]
        [Tooltip("Soundtrack of the cutscene (e.g. OST/Ambush at Dusk). Empty = no music.")]
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.8f;
        [Tooltip("SceneStart: fades in with the picture. Ambush: starts when the bandits appear.")]
        public MusicStart musicStartsAt = MusicStart.SceneStart;
        [Tooltip("Second of the track to start from (to line a moment of the song up with the ambush).")]
        public float musicStartTime = 0f;
        public float musicFadeInSeconds = 2.5f;
        public bool loopMusic = true;
        [Tooltip("Silence the game's MusicManager while the cutscene plays (it comes back afterwards).")]
        public bool muteMusicManager = true;

        [Header("End")]
        public KeyCode skipKey = KeyCode.Escape;
        [Tooltip("Scene loaded at the end (empty = stay).")]
        public string nextScene = "";
        [Tooltip("In the Editor, leave Play Mode at the end (when there is no next scene).")]
        public bool stopPlayModeInEditor = false;
        public UnityEvent onFinished;

        // ---- runtime
        readonly List<Vector3> _pts = new List<Vector3>();
        readonly List<float> _len = new List<float>();
        float _pathLength;
        float _leaderDist;
        bool _partyWalking;
        Vector3 _camVel;
        bool _followCam = true;
        bool _finished;
        bool _skipping;
        readonly List<Behaviour> _disabledCamScripts = new List<Behaviour>();

        Image _black;
        RectTransform _barTop, _barBottom;
        CanvasGroup _captionGroup, _cardGroup, _logoGroup;
        TMP_Text _speaker, _line, _cardTitle, _cardSub, _logoText;
        Image _logoImage;
        bool _advance;

        void Awake()
        {
            BuildUI();
            SetBlack(1f);       // the chapel ended in black: stay black until the fade-in
        }

        // scene fog, saved while the cutscene uses its own
        bool _fogSaved, _oldFog;
        FogMode _oldFogMode;
        float _oldFogDensity;
        Color _oldFogColor;

        void ApplyFog()
        {
            if (!overrideFog || _fogSaved) return;
            _fogSaved = true;
            _oldFog = RenderSettings.fog; _oldFogMode = RenderSettings.fogMode;
            _oldFogDensity = RenderSettings.fogDensity; _oldFogColor = RenderSettings.fogColor;
            RenderSettings.fog = !fogOnlyOverCity;
            if (fogOnlyOverCity) UseDepthTexture();       // soft edges of the mist where it meets the buildings
            if (cityFog != null) cityFog.gameObject.SetActive(fogOnlyOverCity);
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogDensity = fogDensity;
            if (fogMode == FogMode.Linear) { RenderSettings.fogStartDistance = 40f; RenderSettings.fogEndDistance = 1600f; }
            if (!keepSceneFogColor) RenderSettings.fogColor = fogColor;
        }

        UnityEngine.Rendering.Universal.UniversalAdditionalCameraData _depthCam;
        UnityEngine.Rendering.Universal.CameraOverrideOption _oldDepthOption;

        void UseDepthTexture()
        {
            var c = cam != null ? cam : Camera.main;
            if (c == null) return;
            var data = c.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data == null) return;
            _depthCam = data; _oldDepthOption = data.requiresDepthOption;
            data.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.On;
        }

        void RestoreFog()
        {
            if (_depthCam != null) { _depthCam.requiresDepthOption = _oldDepthOption; _depthCam = null; }
            if (!_fogSaved) return;
            _fogSaved = false;
            RenderSettings.fog = _oldFog; RenderSettings.fogMode = _oldFogMode;
            RenderSettings.fogDensity = _oldFogDensity; RenderSettings.fogColor = _oldFogColor;
        }

        void OnDestroy() { RestoreFog(); ReleaseMusicManager(); RestorePerformance(); }

        [Header("Loading")]
        [Tooltip("Stay black until the scene has settled (shaders compiled, no loading hitches), so it never shows "
               + "frozen frames or the Editor's blue placeholder shaders. Longest wait in seconds.")]
        public float maxWaitForReady = 20f;

        IEnumerator WaitUntilReady()
        {
            float waited = 0f;
            int smoothFrames = 0;
            while (waited < maxWaitForReady)
            {
                bool compiling = false;
#if UNITY_EDITOR
                compiling = UnityEditor.ShaderUtil.anythingCompiling;
#endif
                // a settled scene = no shader compiling and 15 smooth frames in a row
                smoothFrames = (!compiling && Time.unscaledDeltaTime < 0.1f) ? smoothFrames + 1 : 0;
                if (smoothFrames >= 15) break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (waited >= maxWaitForReady) Debug.LogWarning("[ForestIntro] Scene still busy after " + maxWaitForReady + " s; starting anyway.");
        }

        [Tooltip("Seconds to fade out the chapel's intro music when this scene starts.")]
        public float stopChapelMusicSeconds = 1.5f;
        static bool IntroAudioActive() => Ritual.IntroAudio.Instance != null;

        Coroutine _banditWalk;

        [Header("Battle")]
        [Tooltip("Battle scene played after the screen shatters (must be in the Build Settings). Empty = the placeholder card.")]
        public string battleScene = "BattleMap1";
        public bool BattleWon { get; private set; } = true;

        /// <summary>
        /// The real battle: loaded ON TOP of this scene. Everything here is hidden (not destroyed) while it runs, and
        /// comes back exactly as it was when the battle ends; then the cutscene goes on with the after-battle part.
        /// </summary>
        IEnumerator PlayBattle()
        {
            // the cutscene music fades out and PAUSES (it continues from here after the battle)
            yield return FadeMusicRoutine(0f, 0.8f);
            _resumeAt = MusicManager.Get().CurrentClip == music ? MusicManager.Get().CurrentTime : 0f;   // the battle track replaces it
            LoadingScreen.ShowNow();                     // black + LOADING before our camera goes away
            var hidden = new List<GameObject>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject && root.activeSelf) { root.SetActive(false); hidden.Add(root); }
            foreach (Transform c in transform)
                if (c.gameObject.activeSelf) { c.gameObject.SetActive(false); hidden.Add(c.gameObject); }
            bool fogWasOn = RenderSettings.fog;

            bool done = false;
            GameManager.Ensure().StartBattleAdditive(battleScene, won => { BattleWon = won; done = true; });
            while (!done) yield return null;

            foreach (var go in hidden) if (go != null) go.SetActive(true);
            RenderSettings.fog = fogWasOn;
            SetBlack(1f);
            LoadingScreen.HideNow();                     // (the victory screen left black + LOADING up) our own black is under it
            if (_musicStarted && music != null)
                MusicManager.Get().Play(music, musicVolume * musicUnderEffects, 1.5f, _resumeAt, loopMusic);   // continues where it was
            else StartMusic();
        }

        IEnumerator LayBanditsDead()
        {
#if UNITY_EDITOR
            if (bloodPoolMaterial == null) bloodPoolMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Blood/BloodPool.mat");
            if (bloodSplatterMaterial == null) bloodSplatterMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Blood/BloodSplatter.mat");
#endif
            foreach (var b in bandits)
            {
                if (b.actor == null) continue;
                b.actor.gameObject.SetActive(true);
                if (b.stopPoint != null) b.actor.position = Ground(b.stopPoint.position);
            }
            yield return null;                       // let the Animators wake up before posing them
            int seed = 11;
            foreach (var b in bandits)
            {
                if (b.actor == null) continue;
                if (!DeadBody.Pose(b.actor, b.deathClip)) continue;
                DeadBody.LieOnGround(b.actor);
                DeadBody.Blood(b.actor, bloodPoolMaterial, bloodSplatterMaterial, bloodPoolSize, bloodGrowSeconds, seed++);
            }
        }

        /// <summary>After the battle: the armed intro models give way to the regular ones, in the same spot.</summary>
        void SwapToAfterBattleModels()
        {
            foreach (var m in party) if (!m.armed) ShowArmed(m);
            KeepOffTheBodies();
            FaceEachOtherAfterBattle();
        }


        // ================= music
        const string DefaultMusicPath = "Assets/OST/Ambush at Dusk.mp3";
        // the music goes through the MusicManager (the game's only music player)
        bool _musicStarted;
        float _resumeAt;

        void StartMusic()
        {
#if UNITY_EDITOR
            // the field was left empty in the scene: use the project's track (a build needs it assigned)
            if (music == null) music = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultMusicPath);
#endif
            if (music == null || _musicStarted) return;
            _musicStarted = true;
            MusicManager.Get().Play(music, musicVolume * musicUnderEffects, musicFadeInSeconds, musicStartTime, loopMusic);
        }

        void FadeMusic(float to, float seconds)
        {
            if (!_musicStarted || MusicManager.Get().CurrentClip != music) return;
            MusicManager.Get().SetVolume(to, seconds);
        }

        IEnumerator FadeMusicRoutine(float to, float seconds)
        {
            FadeMusic(to, seconds);
            yield return new WaitForSecondsRealtime(seconds);
        }

        void ReleaseMusicManager() { }   // nothing to release any more (kept for the old calls)

        void Start()
        {
            ApplyFog();
            ApplyPerformance();
#if UNITY_EDITOR
            if (footstepClips == null || footstepClips.Length == 0)
                footstepClips = new[] { "footsteps-on-the-nature-trail.mp3", "footsteps-on-the-nature-trail 2.mp3" }
                    .Select(n => UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/" + n)).Where(c => c != null).ToArray();
            foreach (var m in party)
            {
                if (m.equipSound != null) continue;
                string who = m.actor != null ? m.actor.name : m.introActor != null ? m.introActor.name : "";
                string file = who.StartsWith("Ivar") ? "draw-sword.mp3" : who.StartsWith("Mads") ? "draw-sword2.mp3" : null;
                if (file != null) m.equipSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/" + file);
            }
            if (bushRustle == null)
                foreach (var g in UnityEditor.AssetDatabase.FindAssets("bush t:AudioClip", new[] { "Assets/OST" }))
                { bushRustle = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)); break; }
#endif
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClipPlane);
                // every script that could move the camera is switched off (game cameras, Unity's FreeCamera, Cinemachine...);
                // only the render-pipeline data the camera needs to draw stays on
                foreach (var b in cam.GetComponents<MonoBehaviour>())
                    if (b != null && b.enabled && !KeepOnCamera(b)) { b.enabled = false; _disabledCamScripts.Add(b); }
            }
            // a mouse-look camera somewhere else in the scene (FreeCamera, free-look rigs, orbit scripts) must not steer either
            foreach (var b in FindObjectsByType<MonoBehaviour>())
            {
                if (b == null || !b.enabled || b == this || _disabledCamScripts.Contains(b)) continue;
                string n = b.GetType().Name;
                if (n == "FreeCamera" || n.Contains("FreeLook") || n.Contains("OrbitCam") || n == "CinemachineBrain" || n == "CinemachineInputAxisController")
                { b.enabled = false; _disabledCamScripts.Add(b); }
            }
            foreach (var go in disableDuringCutscene) if (go != null && (cam == null || go != cam.gameObject)) go.SetActive(false);

            BuildPath();
            if (IntroAudioActive()) Ritual.IntroAudio.Instance.FadeOutAndStop(stopChapelMusicSeconds);   // the chapel's OST must not keep playing here
            if (Ritual.NarrationPlayer.Instance != null) Ritual.NarrationPlayer.Instance.StopAndRemove();       // nor its narration
            foreach (var m in party)
            {
                m.armed = m.introActor == null;                   // 'armed' = the battle model is shown (after the battle)
                PrepareActor(m.actor); PrepareActor(m.introActor);
                if (m.introActor != null) m.introActor.gameObject.SetActive(true);
                if (m.actor != null) m.actor.gameObject.SetActive(m.introActor == null);
            }
            foreach (var b in bandits) { PrepareActor(b.actor); if (b.actor != null) b.actor.gameObject.SetActive(false); }
            _leaderDist = 0f;
            PlaceParty(0f, true);
            SetPartyWalking(true, true);        // from the very first frame: never the controller's default state
            StartCoroutine(DesyncSteps());
            if (shatterIntoBattle)
            {
#if UNITY_EDITOR
                if (shatter.sound == null) shatter.sound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Glass-breaking.mp3");
#endif
                StartCoroutine(ScreenShatter.Prewarm(shatter));     // compile the shard shaders while the screen is still black
            }
            if (cam != null) SnapFollowCamera();

            StartCoroutine(Run());
        }

        static bool KeepOnCamera(MonoBehaviour b)
        {
            var t = b.GetType();
            string ns = t.Namespace ?? "";
            return ns.StartsWith("UnityEngine.Rendering.Universal") || ns.StartsWith("UnityEngine.Rendering.HighDefinition")
                || t.Name == "Volume" || t.Name.Contains("CameraData") || t.Name == "PostProcessLayer";
        }

        void Update()
        {
            if (GameInput.ConfirmDown) _advance = true;                         // E / Enter / Space / A
            // (no skip: no intro can be skipped unless the designer decides so)
        }

        void LateUpdate()
        {
            if (_partyWalking)
            {
                float stop = _pathLength * ambushStopAt;
                _leaderDist = Mathf.MoveTowards(_leaderDist, stop, walkSpeed * Time.deltaTime);
                PlaceParty(_leaderDist, false);
                if (_leaderDist >= stop - 0.001f) { _partyWalking = false; SetPartyWalking(false); }
            }
            if (_followCam && cam != null) UpdateFollowCamera(false);
        }

        // ================= sequence

        IEnumerator Run()
        {
            // QUICK-RESUME of the battle: no walk, no ambush - everyone where the ambush left them, straight into the battle
            if (QuickSave.IsResumingInto(gameObject.scene.name, battleScene))
            {
                yield return WaitUntilReady();
                PlaceForResumedBattle();
                StartCoroutine(Letterbox(true, 0.01f));
                onBattle?.Invoke();
                yield return PlayBattle();
                yield return AfterBattle();
                yield break;
            }

            yield return new WaitForSeconds(startBlackSeconds);
            yield return WaitUntilReady();
            LoadingScreen.HideNow();                     // our own black is under it: no flash
            if (musicStartsAt == MusicStart.SceneStart) StartMusic();
            StartCoroutine(Letterbox(true, 1.5f));
            // 1. walk + walk dialogue (already walking when the picture fades in)
            _partyWalking = true;
            yield return Fade(1f, 0f, fadeInSeconds);
            yield return new WaitForSeconds(walkDialogueDelay);
            yield return PlayLines(walkLines);
            while (_partyWalking) yield return null;

            // 2. ambush
            foreach (var b in bandits) if (b.actor != null) b.actor.gameObject.SetActive(true);
            if (musicStartsAt == MusicStart.Ambush) StartMusic();
            _banditWalk = StartCoroutine(BanditsWalkOut());
            if (ambushShot != null) { _followCam = false; StartCoroutine(BlendCamera(ambushShot.position, ambushShot.rotation, ambushBlendSeconds)); }
            StartCoroutine(PartyFaceBandits());
            StartCoroutine(EquipWeapons());
            yield return new WaitForSeconds(1.2f);
            yield return PlayLines(ambushLines);

            // 3. battle (placeholder): the screen breaks into pieces, then black
            if (shatterIntoBattle)
            {
#if UNITY_EDITOR
                if (shatter.sound == null) shatter.sound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Glass-breaking.mp3");
#endif
                HideCaption();
                yield return null;                                  // the caption is gone from the captured frame
                Canvas ui = _black != null ? _black.canvas : null;
                Canvas.ForceUpdateCanvases();
                yield return ScreenShatter.Play(shatter, () => { if (ui != null) ui.enabled = false; });   // our bars would cover the flying shards
                SetBlack(1f);
                if (ui != null) ui.enabled = true;
            }
            else yield return Fade(0f, 1f, fadeOutSeconds);
            onBattle?.Invoke();
            if (!string.IsNullOrEmpty(battleScene) && Application.CanStreamedLevelBeLoaded(battleScene))
                yield return PlayBattle();
            else
            {
                // no battle scene in the Build Settings: the old placeholder card
                yield return ShowCard(true, 0.6f);
                yield return new WaitForSeconds(battleCardSeconds);
                yield return ShowCard(false, 0.6f);
            }

            yield return AfterBattle();
        }

        // the party at the end of the walk, the bandits at their stop points facing it (as the ambush leaves them)
        void PlaceForResumedBattle()
        {
            _leaderDist = _pathLength * ambushStopAt;
            _partyWalking = false;
            PlaceParty(_leaderDist, true);
            SetPartyWalking(false);
            Vector3 center = PartyCenter();
            foreach (var b in bandits)
            {
                if (b.actor == null) continue;
                b.actor.gameObject.SetActive(true);
                if (b.stopPoint != null) b.actor.position = Ground(b.stopPoint.position);
                SetWalking(b.actor, false);
                Vector3 f = center - b.actor.position; f.y = 0f;
                if (f.sqrMagnitude > 0.01f) b.actor.rotation = Quaternion.LookRotation(f);
            }
            SetBlack(1f);
        }

        IEnumerator AfterBattle()
        {
            // 4. after the battle: the bandits lie dead where they stood, party facing the camera (regular, unarmed models from here on)
            if (_banditWalk != null) StopCoroutine(_banditWalk);
            if (deadBanditsAfterBattle) yield return LayBanditsDead();
            else foreach (var b in bandits) if (b.actor != null) b.actor.gameObject.SetActive(false);
            SwapToAfterBattleModels();
            _followCam = false;
            if (cam != null)
            {
                if (afterShot != null) cam.transform.SetPositionAndRotation(afterShot.position, afterShot.rotation);
                else UpdateFollowCamera(true);
            }
            yield return new WaitForSeconds(0.5f);
            yield return Fade(1f, 0f, fadeInSeconds);
            yield return PlayLines(afterLines);

            // 5. crane up to Kirkestrand + logo
            StartCoroutine(Letterbox(false, 3f));
            Coroutine crane = null;
            if (aerialShot != null && cam != null) crane = StartCoroutine(Crane(aerialShot.position, aerialShot.rotation, craneSeconds));
            yield return new WaitForSeconds(Mathf.Min(logoAt, craneSeconds));
            yield return FadeGroup(_logoGroup, 0f, 1f, logoFadeSeconds);
            if (crane != null) yield return crane;
            yield return new WaitForSeconds(logoHoldSeconds);

            FadeMusic(0f, endFadeSeconds);
            yield return Fade(0f, 1f, endFadeSeconds);
            Finish();
        }

        IEnumerator SkipToEnd()
        {
            HideCaption();
            var shatterLeft = GameObject.Find("ScreenShatter");     // skipped while the screen was breaking
            if (shatterLeft != null) Destroy(shatterLeft);
            FadeMusic(0f, 0.6f);
            yield return Fade(_black.color.a, 1f, 0.6f);
            Finish();
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            foreach (var b in _disabledCamScripts) if (b != null) b.enabled = true;
            if (_musicStarted && MusicManager.Get().CurrentClip == music) MusicManager.Get().Stop(0.3f);
            RestorePerformance();
            onFinished?.Invoke();
            if (!string.IsNullOrEmpty(nextScene)) { LoadingScreen.ShowNow(); LoadingScreen.Load(nextScene); return; }
#if UNITY_EDITOR
            if (stopPlayModeInEditor) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        // ================= path & actors

        void BuildPath()
        {
            _pts.Clear(); _len.Clear(); _pathLength = 0f;
            var raw = new List<Vector3>();
            if (pathRoot != null) foreach (Transform c in pathRoot) raw.Add(c.position);
            if (raw.Count == 0 && party.Count > 0 && party[0].actor != null) { raw.Add(party[0].actor.position); raw.Add(party[0].actor.position + party[0].actor.forward * 20f); }
            if (raw.Count == 1) raw.Add(raw[0] + Vector3.forward * 20f);
            if (raw.Count == 0) { raw.Add(transform.position); raw.Add(transform.position + Vector3.forward * 20f); }

            // Catmull-Rom through the points, sampled every ~0.5 m
            for (int i = 0; i < raw.Count - 1; i++)
            {
                Vector3 p0 = raw[Mathf.Max(0, i - 1)], p1 = raw[i], p2 = raw[i + 1], p3 = raw[Mathf.Min(raw.Count - 1, i + 2)];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.5f));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    _pts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            _pts.Add(raw[raw.Count - 1]);
            _len.Add(0f);
            for (int i = 1; i < _pts.Count; i++) { _pathLength += Vector3.Distance(_pts[i - 1], _pts[i]); _len.Add(_pathLength); }
        }

        void Sample(float dist, out Vector3 pos, out Vector3 fwd)
        {
            if (dist < 0f)
            {
                // behind the first point (followers at the start): continue the first segment backwards
                fwd = _pts[1] - _pts[0]; fwd.y = 0f;
                fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
                pos = _pts[0] + fwd * dist;
                return;
            }
            dist = Mathf.Min(dist, _pathLength);
            int i = 1;
            while (i < _len.Count - 1 && _len[i] < dist) i++;
            float seg = Mathf.Max(0.0001f, _len[i] - _len[i - 1]);
            pos = Vector3.Lerp(_pts[i - 1], _pts[i], (dist - _len[i - 1]) / seg);
            fwd = _pts[i] - _pts[i - 1]; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            fwd.Normalize();
        }

        static Vector3 Ground(Vector3 p)
        {
            Terrain t = Terrain.activeTerrain;
            if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
            return p;
        }

        void PlaceParty(float leaderDist, bool snap)
        {
            foreach (var m in party)
            {
                Transform a = m.Current;
                if (a == null) continue;
                Sample(leaderDist - m.trail, out Vector3 pos, out Vector3 fwd);
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 target = Ground(pos + right * m.side);
                a.position = snap ? target : Vector3.Lerp(a.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
                Quaternion look = Quaternion.LookRotation(fwd, Vector3.up);
                a.rotation = snap ? look : Quaternion.Slerp(a.rotation, look, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
            }
        }

        void PrepareActor(Transform t)
        {
            if (t == null) return;
            foreach (var a in t.GetComponentsInChildren<Animator>(true))
            {
                a.applyRootMotion = false;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.speed = 1f + UnityEngine.Random.Range(-animationSpeedVariation, animationSpeedVariation);
                if (footIK && a.GetComponent<TerrainFootIK>() == null) a.gameObject.AddComponent<TerrainFootIK>();
            }
            if (t.GetComponent<DialogueActor>() == null)
            {
                // dialogue animations find the characters by these IDs (both models of a person share it)
                string n = t.name;
                // a bandit is known by its "Bandit_..." part wherever it is in the name (e.g. Commom_Bandit_Leader)
                int bi = n.IndexOf("Bandit_", System.StringComparison.Ordinal);
                string id = bi >= 0 ? n.Substring(bi).Split(' ')[0] : n.Split('_', ' ')[0];
                t.gameObject.AddComponent<DialogueActor>().actorID = id;
                if (t.gameObject.activeInHierarchy) { var da = t.GetComponent<DialogueActor>(); da.enabled = false; da.enabled = true; }
            }
            if (footstepClips != null && footstepClips.Length > 0 && t.GetComponent<FootstepSounds>() == null)
            {
                var fs = t.gameObject.AddComponent<FootstepSounds>();
                fs.clips = footstepClips; fs.volume = footstepVolume;
            }
        }

        /// <summary>One frame after the start (the Animators are ready by then): every character at its own point of the step.</summary>
        IEnumerator DesyncSteps()
        {
            yield return null;
            var used = new List<float>();
            foreach (var m in party)
            {
                var t = m.Current;
                if (t == null) continue;
                // spread the phases apart (at least 0.2 of a cycle between any two characters)
                float phase = UnityEngine.Random.value;
                for (int tries = 0; tries < 20; tries++)
                {
                    bool close = false;
                    foreach (var u in used) { float d = Mathf.Abs(phase - u); if (Mathf.Min(d, 1f - d) < 0.2f) { close = true; break; } }
                    if (!close) break;
                    phase = UnityEngine.Random.value;
                }
                used.Add(phase);
                foreach (var a in t.GetComponentsInChildren<Animator>())
                {
                    if (a.runtimeAnimatorController == null) continue;
                    int hash = FindState(a, walkState);
                    if (hash != 0) a.Play(hash, 0, phase);
                }
            }
        }

        void SetWalking(Transform t, bool on, bool instant = false)
        {
            if (t == null) return;
            foreach (var a in t.GetComponentsInChildren<Animator>())
            {
                if (a.runtimeAnimatorController == null) continue;
                bool hasBool = false;
                if (!string.IsNullOrEmpty(walkBool))
                    foreach (var p in a.parameters)
                        if (p.type == AnimatorControllerParameterType.Bool && p.name == walkBool) { a.SetBool(walkBool, on); hasBool = true; break; }
                if (hasBool) continue;
                // no parameter: play the state by name (the *_Intro controllers have Idle / Walking / Running)
                int hash = FindState(a, on ? walkState : idleState);
                if (hash == 0) continue;
                if (instant) a.Play(hash, 0, UnityEngine.Random.value);     // random phase: the four don't step in sync
                else a.CrossFadeInFixedTime(hash, animationBlend, 0);
            }
        }

        static int FindState(Animator a, string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            string[] tries = { name, name.ToLowerInvariant(), char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant(), name.ToUpperInvariant() };
            foreach (var n in tries)
            {
                int h = Animator.StringToHash(n);
                if (a.HasState(0, h)) return h;
                h = Animator.StringToHash("Base Layer." + n);
                if (a.HasState(0, h)) return h;
            }
            return 0;
        }

        void SetPartyWalking(bool on, bool instant = false) { foreach (var m in party) SetWalking(m.Current, on, instant); }

        IEnumerator BanditsWalkOut()
        {
            foreach (var b in bandits) SetWalking(b.actor, true);
            if (bushRustle != null)
            {
                int order = 0;
                foreach (var b in bandits)
                    if (b.actor != null)
                    {
                        // the bushes rustle where each bandit breaks out, a little apart in time
                        var go = new GameObject("BushRustle"); go.transform.position = b.actor.position + Vector3.up;
                        var src = go.AddComponent<AudioSource>();
                        src.spatialBlend = 0.5f; src.minDistance = 8f; src.maxDistance = 50f; src.rolloffMode = AudioRolloffMode.Linear;
                        src.clip = bushRustle; src.volume = bushRustleVolume; AudioManager.Route(src, AudioCategory.SFX); src.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                        // three bandits: one after the other, ~0.3 s apart, so it reads as three bodies breaking out
                        float delay = order++ * 0.3f + UnityEngine.Random.Range(0f, 0.08f);
                        src.PlayDelayed(delay);
                        Destroy(go, bushRustle.length + delay + 0.5f);
                    }
            }
            bool moving = true;
            while (moving)
            {
                moving = false;
                foreach (var b in bandits)
                {
                    if (b.actor == null || b.stopPoint == null) continue;
                    Vector3 target = Ground(b.stopPoint.position);
                    Vector3 to = target - b.actor.position; to.y = 0f;
                    if (to.magnitude > 0.05f)
                    {
                        moving = true;
                        Vector3 step = Vector3.MoveTowards(b.actor.position, target, banditSpeed * Time.deltaTime);
                        b.actor.position = Ground(step);
                        b.actor.rotation = Quaternion.Slerp(b.actor.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
                    }
                    else
                    {
                        SetWalking(b.actor, false);
                        // arrived: turn to the party right away (the others may still be running in)
                        Vector3 f = PartyCenter() - b.actor.position; f.y = 0f;
                        if (f.sqrMagnitude > 0.01f) b.actor.rotation = Quaternion.Slerp(b.actor.rotation, Quaternion.LookRotation(f), 1f - Mathf.Exp(-banditFaceTurnSpeed * Time.deltaTime));
                    }
                }
                yield return null;
            }
            // face the party
            Vector3 partyCenter = PartyCenter();
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                foreach (var b in bandits)
                {
                    if (b.actor == null) continue;
                    Vector3 d = partyCenter - b.actor.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) b.actor.rotation = Quaternion.Slerp(b.actor.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-banditFaceTurnSpeed * Time.deltaTime));
                }
                yield return null;
            }
        }

        /// <summary>Who each party member faces at the ambush (matched by name): the rest face the leader.</summary>
        Transform FaceTarget(PartyMember m)
        {
            string who = m.actor != null ? m.actor.name : m.introActor != null ? m.introActor.name : "";
            string want = who.StartsWith("Ingrid") ? "Bandit_Left" : who.StartsWith("Ivar") ? "Bandit_Right" : "Bandit_Leader";
            Transform fallback = null;
            foreach (var b in bandits)
            {
                if (b.actor == null) continue;
                Transform spot = b.stopPoint != null ? b.stopPoint : b.actor;
                if (b.actor.name.Contains(want)) return spot;                 // also with a prefix (Commom_Bandit_Leader)
                if (b.actor.name.Contains("Bandit_Leader")) fallback = spot;
            }
            return fallback;
        }

        IEnumerator PartyFaceBandits()
        {
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                foreach (var m in party)
                {
                    Transform a = m.Current, target = FaceTarget(m);
                    if (a == null || target == null) continue;
                    Vector3 d = target.position - a.position; d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) a.rotation = Quaternion.Slerp(a.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
                }
                yield return null;
            }
        }

        [Header("Equip at the ambush")]
        [Tooltip("Animator state played on the unarmed model when the bandits come out; when it ends the armed model takes over.")]
        public string equipState = "Equip_Weapon";
        [Tooltip("Seconds after the bandits appear before the party reacts.")]
        public float equipDelay = 0.4f;
        [Tooltip("Small differences so the four don't move as one.")]
        public float equipStagger = 0.15f;

        /// <summary>After the battle: the battle model takes over in the same spot and direction, standing still.</summary>
        [Tooltip("After the battle, party members closer than this to a dead bandit are moved away from the body.")]
        public float clearanceFromBodies = 1.6f;

        /// <summary>After the battle (still black): everyone turns to Mads, and Mads to Ivar.</summary>
        void FaceEachOtherAfterBattle()
        {
            Transform Who(string n) { foreach (var m in party) { var t = m.Current; if (t != null && (m.actor != null && m.actor.name.StartsWith(n) || m.introActor != null && m.introActor.name.StartsWith(n))) return t; } return null; }
            Transform mads = Who("Mads"), ivar = Who("Ivar");
            foreach (var m in party)
            {
                Transform a = m.Current;
                if (a == null) continue;
                Transform target = a == mads ? ivar : mads;
                if (target == null) continue;
                Vector3 d = target.position - a.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) a.rotation = Quaternion.LookRotation(d);
            }
        }

        void KeepOffTheBodies()
        {
            if (!deadBanditsAfterBattle) return;
            foreach (var m in party)
            {
                Transform a = m.Current;
                if (a == null) continue;
                for (int pass = 0; pass < 3; pass++)
                    foreach (var b in bandits)
                    {
                        if (b.actor == null) continue;
                        Vector3 body = b.stopPoint != null ? b.stopPoint.position : b.actor.position;
                        Vector3 d = a.position - body; d.y = 0f;
                        if (d.magnitude >= clearanceFromBodies) continue;
                        Vector3 away = d.sqrMagnitude > 0.0001f ? d.normalized : -a.forward;
                        a.position = Ground(body + away * clearanceFromBodies);
                    }
            }
        }

        IEnumerator PlayAt(AudioClip clip, Transform where, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            var go = new GameObject("SFX_" + clip.name);
            go.transform.position = where != null ? where.position + Vector3.up : transform.position;
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 0.4f; src.minDistance = 8f; src.maxDistance = 50f; src.rolloffMode = AudioRolloffMode.Linear;
            AudioManager.Route(src, AudioCategory.SFX); src.PlayOneShot(clip, 0.95f);
            Destroy(go, clip.length + 0.3f);
        }

        void ShowArmed(PartyMember m)
        {
            m.armed = true;
            if (m.actor == null || m.introActor == null) return;
            m.actor.SetPositionAndRotation(m.introActor.position, m.introActor.rotation);
            m.actor.gameObject.SetActive(true);
            m.introActor.gameObject.SetActive(false);
            SetWalking(m.actor, false, true);
        }

        IEnumerator EquipWeapons()
        {
            yield return new WaitForSeconds(equipDelay);
            int i = 0;
            foreach (var m in party) StartCoroutine(EquipOne(m, i++ * equipStagger + UnityEngine.Random.Range(0f, 0.08f)));
        }

        IEnumerator EquipOne(PartyMember m, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (m.armed || m.introActor == null) yield break;
            var anim = m.introActor.GetComponentInChildren<Animator>();
            int hash = anim != null && anim.runtimeAnimatorController != null ? FindState(anim, equipState) : 0;
            if (hash != 0)
            {
                anim.CrossFadeInFixedTime(hash, 0.15f, 0);
                if (m.equipSound != null) StartCoroutine(PlayAt(m.equipSound, m.introActor, m.equipSoundDelay));
                // wait until the state has started, then until it has played to the end
                float guard = 0f;
                while (guard < 1f && !(anim.GetCurrentAnimatorStateInfo(0).shortNameHash == hash || anim.GetCurrentAnimatorStateInfo(0).fullPathHash == hash)) { guard += Time.deltaTime; yield return null; }
                guard = 0f;
                while (guard < 8f)
                {
                    var st = anim.GetCurrentAnimatorStateInfo(0);
                    bool inEquip = st.shortNameHash == hash || st.fullPathHash == hash;
                    if (!inEquip || st.normalizedTime >= 0.98f) break;
                    guard += Time.deltaTime; yield return null;
                }
            }
            else Debug.LogWarning($"[ForestIntro] '{m.introActor.name}' has no '{equipState}' state in its Animator.");

            // back to Idle on the same model (the weapons are switched on by the animation's own events)
            if (anim != null)
            {
                int idle = FindState(anim, idleState);
                if (idle != 0) anim.CrossFadeInFixedTime(idle, 0.25f, 0);
            }
        }

        Vector3 PartyCenter()
        {
            Vector3 c = Vector3.zero; int n = 0;
            foreach (var m in party) { var t = m.Current; if (t != null) { c += t.position; n++; } }
            return n > 0 ? c / n : transform.position;
        }

        // ================= camera

        // smoothed follow state: the path is made of short straight pieces, so its direction (and the ground under
        // the camera) change in small steps; everything the camera uses is smoothed so it glides instead of hopping
        Vector3 _camFwd, _lookPos, _lookVel;
        bool _camInit;

        /// <summary>Path direction averaged over several metres (not the current 0.5 m piece).</summary>
        Vector3 SmoothPathDir(float dist)
        {
            Sample(dist - followDirectionSpan, out Vector3 a, out Vector3 fa);
            Sample(dist + followDirectionSpan, out Vector3 b, out Vector3 fb);
            Vector3 d = b - a; d.y = 0f;
            return d.sqrMagnitude > 0.01f ? d.normalized : (fa + fb).normalized;
        }

        void FollowTargets(bool snap, out Vector3 pos, out Vector3 look)
        {
            Sample(_leaderDist, out Vector3 lp, out _);
            lp = Ground(lp);
            Vector3 fwd = SmoothPathDir(_leaderDist);
            if (snap || !_camInit) _camFwd = fwd;
            else _camFwd = Vector3.Slerp(_camFwd, fwd, 1f - Mathf.Exp(-followTurnRate * Time.deltaTime)).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, _camFwd);
            pos = lp + right * followOffset.x + Vector3.up * followOffset.y + _camFwd * followOffset.z;
            // never under the slope: ground sampled over an area, so a bump right under the camera doesn't kick it up
            float g = (Ground(pos).y + Ground(pos + _camFwd * 2f).y + Ground(pos - _camFwd * 2f).y + Ground(pos + right * 2f).y + Ground(pos - right * 2f).y) / 5f;
            if (pos.y < g + 1.2f) pos.y = g + 1.2f;
            look = Vector3.Lerp(PartyCenter() + Vector3.up * followLookHeight, lp + _camFwd * followLookAhead + Vector3.up * followLookHeight, 0.45f);
        }

        void FollowPose(out Vector3 pos, out Quaternion rot)
        {
            FollowTargets(true, out pos, out Vector3 look);
            rot = Quaternion.LookRotation(look - pos, Vector3.up);
        }

        void SnapFollowCamera()
        {
            FollowTargets(true, out Vector3 p, out Vector3 look);
            _lookPos = look; _lookVel = Vector3.zero; _camVel = Vector3.zero; _camInit = true;
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p, Vector3.up));
        }

        void UpdateFollowCamera(bool snap)
        {
            if (snap || !_camInit) { SnapFollowCamera(); return; }
            FollowTargets(false, out Vector3 p, out Vector3 look);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);          // a hitch frame must not throw the camera
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, p, ref _camVel, followSmoothTime, Mathf.Infinity, dt);
            _lookPos = Vector3.SmoothDamp(_lookPos, look, ref _lookVel, followLookSmoothTime, Mathf.Infinity, dt);
            // position and aim are both smoothed the same way, so they move together
            cam.transform.rotation = Quaternion.LookRotation(_lookPos - cam.transform.position, Vector3.up);
        }

        IEnumerator BlendCamera(Vector3 toPos, Quaternion toRot, float seconds)
        {
            Vector3 fromPos = cam.transform.position; Quaternion fromRot = cam.transform.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            cam.transform.SetPositionAndRotation(toPos, toRot);
        }

        IEnumerator Crane(Vector3 toPos, Quaternion toRot, float seconds)
        {
            _followCam = false;
            Vector3 fromPos = cam.transform.position; Quaternion fromRot = cam.transform.rotation;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                float k = u * u * (3f - 2f * u);                         // ease in-out
                float rk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.25f)); // turns a bit before it arrives
                Vector3 p = Vector3.Lerp(fromPos, toPos, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * craneArcHeight);
                cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, toRot, rk));
                yield return null;
            }
            cam.transform.SetPositionAndRotation(toPos, toRot);
        }

        // ================= captions

        static float TextSpeedFactor => GameSettings.TextSpeed == 0 ? 0.6f : GameSettings.TextSpeed == 2 ? 1.7f : 1f;

        IEnumerator PlayLines(List<CutsceneLine> lines)
        {
            if (lines == null) yield break;
            foreach (var l in lines)
            {
                if (l == null) continue;
                string text = Loc(l.text);
                if (string.IsNullOrEmpty(text)) continue;
                _speaker.text = Loc(l.speaker);
                _line.text = text;
                _line.maxVisibleCharacters = 0;
                DialogueAnimator.LineStarted(l.animations, null);
                DialogueVoice.Play(l.voiceClip, l.voiceVolume);
                float voiceEnd = Time.time + (l.voiceClip != null ? l.voiceClip.length + 0.15f : 0f);
                _line.ForceMeshUpdate();
                yield return FadeGroup(_captionGroup, _captionGroup.alpha, 1f, 0.2f);

                _advance = false;
                int total = _line.textInfo.characterCount;
                float shown = 0f;
                while (shown < total)
                {
                    if (_advance) { _advance = false; break; }
                    shown += charactersPerSecond * TextSpeedFactor * Time.deltaTime;
                    _line.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
                    yield return null;
                }
                _line.maxVisibleCharacters = 99999;

                float hold = Mathf.Max(minLineSeconds, text.Length * readingSecondsPerCharacter) + l.extraHold;
                hold = Mathf.Max(hold, voiceEnd - Time.time);   // never cut the voice
                for (float t = 0f; t < hold; t += Time.deltaTime)
                {
                    if (_advance) { _advance = false; break; }
                    yield return null;
                }
                DialogueVoice.Stop();
                DialogueAnimator.LineEnded(l.animations, null);
                yield return FadeGroup(_captionGroup, 1f, 0f, 0.2f);
                yield return new WaitForSeconds(pauseBetweenLines);
            }
        }

        void HideCaption() { if (_captionGroup != null) _captionGroup.alpha = 0f; }

        // ================= UI (built in code)

        void BuildUI()
        {
            var canvasGo = new GameObject("ForestIntroUI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _barTop = Bar("LetterboxTop", true, canvasGo.transform);
            _barBottom = Bar("LetterboxBottom", false, canvasGo.transform);

            // captions: inside the bottom black bar (they follow its height); free on screen if the letterbox is off
            if (letterbox)
            {
                _captionGroup = Group("Caption", _barBottom, new Vector2(0.15f, 0.06f), new Vector2(0.85f, 0.95f));
                _speaker = Text("Speaker", _captionGroup.transform, textFont, 28, speakerColor, new Vector2(0, 0.66f), new Vector2(1, 1), TextAlignmentOptions.Bottom);
                _line = Text("Line", _captionGroup.transform, textFont, 32, new Color(0.94f, 0.92f, 0.88f), new Vector2(0, 0), new Vector2(1, 0.64f), TextAlignmentOptions.Top);
                // the bar is short: shrink long lines instead of letting them spill out of it
                _speaker.enableAutoSizing = true; _speaker.fontSizeMin = 18; _speaker.fontSizeMax = 28;
                _line.enableAutoSizing = true; _line.fontSizeMin = 18; _line.fontSizeMax = 32;
            }
            else
            {
                _captionGroup = Group("Caption", canvasGo.transform, new Vector2(0.15f, 0.02f), new Vector2(0.85f, 0.2f));
                _speaker = Text("Speaker", _captionGroup.transform, textFont, 34, speakerColor, new Vector2(0, 0.62f), new Vector2(1, 1), TextAlignmentOptions.Bottom);
                _line = Text("Line", _captionGroup.transform, textFont, 38, new Color(0.94f, 0.92f, 0.88f), new Vector2(0, 0), new Vector2(1, 0.62f), TextAlignmentOptions.Top);
            }
            _speaker.fontStyle = FontStyles.SmallCaps;
            _captionGroup.alpha = 0f;

            // battle card
            _cardGroup = Group("BattleCard", canvasGo.transform, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.7f));
            _cardTitle = Text("Title", _cardGroup.transform, titleFont != null ? titleFont : textFont, 110, new Color(0.78f, 0.12f, 0.08f), new Vector2(0, 0.45f), new Vector2(1, 1), TextAlignmentOptions.Bottom);
            _cardSub = Text("Subtitle", _cardGroup.transform, textFont, 36, new Color(0.9f, 0.88f, 0.82f), new Vector2(0, 0), new Vector2(1, 0.42f), TextAlignmentOptions.Top);
            _cardGroup.alpha = 0f;

            // logo
            _logoGroup = Group("Logo", canvasGo.transform, new Vector2(0.2f, 0.35f), new Vector2(0.8f, 0.85f));
            if (logo != null)
            {
                _logoImage = new GameObject("LogoImage").AddComponent<Image>();
                _logoImage.transform.SetParent(_logoGroup.transform, false);
                Stretch(_logoImage.rectTransform, Vector2.zero, Vector2.one);
                _logoImage.sprite = logo; _logoImage.preserveAspect = true; _logoImage.raycastTarget = false;
            }
            else
            {
                _logoText = Text("LogoPlaceholder", _logoGroup.transform, titleFont != null ? titleFont : textFont, 150, new Color(0.93f, 0.86f, 0.7f), Vector2.zero, Vector2.one, TextAlignmentOptions.Center);
                _logoText.characterSpacing = 18f;
            }
            _logoGroup.alpha = 0f;

            // black fade on top of everything
            var fadeGo = new GameObject("Fade");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            _black = fadeGo.AddComponent<Image>();
            _black.raycastTarget = false;
            Stretch(_black.rectTransform, Vector2.zero, Vector2.one);
            _black.color = Color.black;
        }

        void OnEnable() { LocalizationRefresh(); }
        void LocalizationRefresh()
        {
            if (_cardTitle != null) _cardTitle.text = Loc(battleTitle);
            if (_cardSub != null) _cardSub.text = Loc(battleSubtitle);
            if (_logoText != null) _logoText.text = Loc(titlePlaceholder);
        }

        RectTransform Bar(string name, bool top, Transform parent)
        {
            var img = new GameObject(name).AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = Color.black; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, top ? 1 : 0); rt.anchorMax = new Vector2(1, top ? 1 : 0);
            rt.pivot = new Vector2(0.5f, top ? 1 : 0);
            rt.sizeDelta = new Vector2(0, 0);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        static CanvasGroup Group(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform, min, max);
            var g = go.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false; g.interactable = false;
            return g;
        }

        static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 min, Vector2 max, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform, min, max);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.color = color; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
            t.outlineWidth = 0.15f; t.outlineColor = new Color32(0, 0, 0, 200); TextFit.Auto(t);
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        void SetBlack(float a) { if (_black != null) _black.color = new Color(0, 0, 0, a); }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { SetBlack(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds))); yield return null; }
            SetBlack(to);
        }

        static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float seconds)
        {
            if (g == null) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime) { g.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
            g.alpha = to;
        }

        IEnumerator ShowCard(bool show, float seconds)
        {
            LocalizationRefresh();
            yield return FadeGroup(_cardGroup, show ? 0f : 1f, show ? 1f : 0f, seconds);
        }

        IEnumerator Letterbox(bool on, float seconds)
        {
            if (!letterbox || _barTop == null) yield break;
            float h = 1080f * letterboxSize;
            float from = _barTop.sizeDelta.y, to = on ? h : 0f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float y = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                _barTop.sizeDelta = new Vector2(0, y); _barBottom.sizeDelta = new Vector2(0, y);
                yield return null;
            }
            _barTop.sizeDelta = new Vector2(0, to); _barBottom.sizeDelta = new Vector2(0, to);
        }

        void OnDrawGizmos()
        {
            if (pathRoot == null || pathRoot.childCount < 2) return;
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            for (int i = 1; i < pathRoot.childCount; i++) Gizmos.DrawLine(pathRoot.GetChild(i - 1).position, pathRoot.GetChild(i).position);
            Gizmos.color = Color.red;
            foreach (var b in bandits) if (b.actor != null && b.stopPoint != null) Gizmos.DrawLine(b.actor.position, b.stopPoint.position);
        }
    }
}
