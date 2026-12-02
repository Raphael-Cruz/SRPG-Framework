using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum ScenarioTriggerType
{
    OnBattleStart,      // as soon as the battle enters the Fighting state
    OnRoundStart,       // when TurnManager reaches a specific round
    OnPhaseChange,      // when the turn passes between Player / Ally / Enemy
    OnUnitHealthBelow,  // a specific unit drops below X% HP
    OnUnitDeath,        // a specific unit is defeated
    Manual              // fired by code / UnityEvent: director.TriggerEvent("name")
}

public enum ScenarioActionType
{
    PlayDialogue,       // plays a DialogueSequence and waits for it to end
    ShowPhaseBanner,    // animated banner
    PlayBGM,            // changes the music
    TriggerUnityEvent,  // anything you wire in the inspector
    Delay,              // waits some seconds
    FocusCamera,        // moves the camera to a unit and waits until it arrives
    PlaySFX,            // plays a sound effect once
    ShowBattleStart,    // the "TO ARMS!" battle start banner (BattleStartBanner)
    ShowTip,            // full-screen tip / tutorial (TipsUI), waits until the player closes it
    FocusPosition,      // moves the battle camera to look at a place (a Transform) and waits until it arrives
    CameraShot          // a fixed camera at a Transform (its position + rotation): stays until the next camera action / the event ends
}

/// <summary>OnUnitDeath: which kind of fall fires the event.</summary>
public enum ScenarioFallType
{
    Any,
    KnockedOut,
    Died
}

public enum ScenarioPhase
{
    Any,
    Player,
    Ally,
    Enemy
}

[Serializable]
public class ScenarioAction
{
    public ScenarioActionType type = ScenarioActionType.PlayDialogue;

    [Tooltip("ON = starts this action and immediately starts the next one at the same time " +
             "(e.g. play a sound AND show the banner). The event still waits for all of them to end.")]
    public bool runWithNext = false;

    [Tooltip("ON = this action runs only the FIRST time the event fires in a battle, then is skipped " +
             "(e.g. a sound that plays on the first phase change only, while the banner shows every time).")]
    public bool runOnce = false;

    [NonSerialized] public bool hasRun;

    // PlayDialogue
    public DialogueSequence dialogue;

    // ShowPhaseBanner
    [Tooltip("Use the banner of the phase that just started (only makes sense on OnPhaseChange events).")]
    public bool useCurrentPhase = false;
    [Tooltip("Which phase banner to show when 'Use Current Phase' is off (PhaseSplashUI).")]
    public ScenarioPhase bannerPhase = ScenarioPhase.Player;
    public float bannerDuration = 1.5f;

    // PlayBGM
    public AudioClip music;

    // TriggerUnityEvent
    public UnityEvent unityEvent;

    // Delay
    public float delaySeconds = 1f;

    // PlaySFX
    public AudioClip sfx;
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Tooltip("Lowers the soundtrack while this sound plays, then brings it back.")]
    public bool duckMusic = true;
    [Tooltip("Soundtrack volume during the sound, as a fraction of normal (0.25 = 25%).")]
    [Range(0f, 1f)] public float duckLevel = 0.25f;

    // ShowBattleStart
    [Tooltip("Seconds the TO ARMS! logo stays after its impact (look and sound: Resources/UI/Battle/BattleStartBanner).")]
    public float battleStartHold = 1.4f;

    // ShowTip
    [Tooltip("The tip to show (Create > SRPG > UI > Tip).")]
    public TipData tip;

    // FocusCamera
    [Tooltip("Unit to focus on (by its UnitData asset). Put this action BEFORE the PlayDialogue.")]
    public UnitData cameraTarget;
    [Tooltip("Jump straight to the unit instead of a smooth move.")]
    public bool cameraInstant = false;

    // FocusPosition / CameraShot
    [Tooltip("FocusPosition: the place the battle camera looks at. CameraShot: where the camera stands and how it is turned " +
             "(use an empty object; its blue arrow is where the camera looks).")]
    public Transform cameraPoint;
    [Tooltip("CameraShot: field of view.")]
    [Range(15f, 80f)] public float shotFieldOfView = 50f;
    [Tooltip("CameraShot: seconds the camera glides from where it was into the shot (0 = a cut).")]
    public float shotBlend = 0.8f;
}

[Serializable]
public class ScenarioEvent
{
    [Tooltip("Name for you; also used by TriggerEvent(\"name\") for Manual events.")]
    public string eventName = "New Event";

    public ScenarioTriggerType trigger = ScenarioTriggerType.OnBattleStart;

    // OnRoundStart
    [Min(1)] public int round = 1;

    // OnPhaseChange
    public ScenarioPhase phase = ScenarioPhase.Any;

    // OnUnitHealthBelow / OnUnitDeath
    [Tooltip("Which unit (by its UnitData asset). Works for units spawned at runtime.")]
    public UnitData targetUnit;
    [Range(1f, 100f)] public float healthPercent = 50f;

    // OnUnitDeath
    [Tooltip("Which fall fires it. Any: every defeat. Knocked Out: a playable character who only withdraws " +
             "(Rookie, or a battle where nobody dies) - comes back after the battle. Died: dead for good " +
             "(Veteran, Always Die; enemies always die).")]
    public ScenarioFallType fall = ScenarioFallType.Any;

    [Tooltip("Optional: the event fires only while this unit is alive and still on the field " +
             "(e.g. the one who speaks it). Empty = always.")]
    public UnitData requiresAlive;

    [Tooltip("Runs only once per battle.")]
    public bool oneShot = true;

    public List<ScenarioAction> actions = new List<ScenarioAction>();

    // Runtime state (not saved).
    [NonSerialized] public bool executed;
    [NonSerialized] public bool armed = true;
    [NonSerialized] public bool seenAlive;
    [NonSerialized] public Unit resolvedUnit;
}
