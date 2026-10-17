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
    FocusCamera         // moves the camera to a unit and waits until it arrives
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

    // PlayDialogue
    public DialogueSequence dialogue;

    // ShowPhaseBanner
    [Tooltip("Use the banner of the phase that just started (only makes sense on OnPhaseChange events).")]
    public bool useCurrentPhase = false;
    public LocalizedText bannerText;
    public Color bannerColor = new Color(0.15f, 0.35f, 0.8f);
    public float bannerDuration = 1.5f;

    // PlayBGM
    public AudioClip music;

    // TriggerUnityEvent
    public UnityEvent unityEvent;

    // Delay
    public float delaySeconds = 1f;

    // FocusCamera
    [Tooltip("Unit to focus on (by its UnitData asset). Put this action BEFORE the PlayDialogue.")]
    public UnitData cameraTarget;
    [Tooltip("Jump straight to the unit instead of a smooth move.")]
    public bool cameraInstant = false;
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

    [Tooltip("Runs only once per battle.")]
    public bool oneShot = true;

    public List<ScenarioAction> actions = new List<ScenarioAction>();

    // Runtime state (not saved).
    [NonSerialized] public bool executed;
    [NonSerialized] public bool armed = true;
    [NonSerialized] public bool seenAlive;
    [NonSerialized] public Unit resolvedUnit;
}
