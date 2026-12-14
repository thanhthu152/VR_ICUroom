using System;
using ICUSim;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// One alarm scenario: the alarm sounds, the nurse must perform the correct
/// action(s) within the time limit, then the alarm stops.
///
/// Flow:
///   StartScenario()  -> alarm sounds, timer starts (30 s by default)
///   correct action   -> RegisterCorrectAction()  (called by SocketAction / ClickAction)
///   enough actions   -> "Correct action" + onResolved (values back to normal)
///   no action / wrong action -> "Patient at risk - try again" (timer restarts)
///   too many mistakes        -> "Your patient died!" + onPatientDied
///
/// Put one AlarmScenario component per scenario (e.g. on empty objects
/// Scenario1_HighPressure, Scenario2_LowVolume, Scenario3_GasConnection).
/// </summary>
public class AlarmScenario : MonoBehaviour
{
    public enum State { Idle, Alarming, Resolved, Failed }

    [Header("Info (shown on the feedback monitor)")]
    public string scenarioName = "High pressure alarm";
    [TextArea] public string instruction = "Check the patient and act!";

    [Header("Action")]
    [Tooltip("How many correct actions silence the alarm. Scenario 1 and 2 = 1, Scenario 3 = 3 (one per gas outlet).")]
    [Min(1)] public int requiredActions = 1;

    [Header("Timing")]
    [Tooltip("Seconds without any correct action before a mistake is counted.")]
    public float timeLimit = 30f;
    [Tooltip("How many 'Patient at risk' warnings the nurse gets before 'Your patient died!'. 0 = first mistake is fatal.")]
    [Min(0)] public int warningsBeforeDeath = 1;

    [Header("Start")]
    [Tooltip("Keyboard number key that starts this alarm in Play mode (same keys as ScenarioManager: 1, 2, 3). -1 = no key.")]
    public int startKey = 1;
    [Tooltip("Pressing 0 stops this alarm (ScenarioManager also sets the normal values with 0).")]
    public bool stopWithKey0 = true;
    [Tooltip("Start this scenario automatically when Play is pressed.")]
    public bool startOnPlay = false;
    public float startDelay = 3f;

    [Header("Patient values (uses your ScenarioManager)")]
    public ScenarioManager scenarioManager;
    [Tooltip("ScenarioManager index with the alarm values. 1 = High airway pressure, 2 = Low exhaled volume, 3 = High respiratory rate.")]
    public int alarmValues = 1;
    [Tooltip("ScenarioManager index with the normal values (0 = Normal).")]
    public int normalValues = 0;

    [Header("References")]
    [Tooltip("Optional for now: the video monitor that shows the messages.")]
    public FeedbackMonitor feedback;
    [Tooltip("Looping alarm sound (optional).")]
    public AudioSource alarmSound;

    [Header("Hooks - wire these to ScenarioManager / PatientModel in the Inspector")]
    [Tooltip("e.g. ScenarioManager -> set scenario 1 (alarm values)")]
    public UnityEvent onAlarmStart;
    [Tooltip("Called after each correct action that does not yet resolve the alarm (Scenario 3: 1/3, 2/3).")]
    public UnityEvent onActionProgress;
    [Tooltip("e.g. ScenarioManager -> set scenario 0 (normal values)")]
    public UnityEvent onResolved;
    public UnityEvent onPatientDied;

    /// <summary>Raised from code when the scenario (re)starts, so actions can reset themselves.</summary>
    public event Action Started;

    public State CurrentState { get; private set; } = State.Idle;
    public bool IsActive => CurrentState == State.Alarming;
    public int ActionsDone { get; private set; }
    public float TimeLeft { get; private set; }

    int warningsGiven;

    void Start()
    {
        if (startOnPlay) Invoke(nameof(StartScenario), startDelay);
    }

    /// <summary>Starts (or restarts) the alarm. In Play mode you can also right-click the component > Start scenario.</summary>
    [ContextMenu("Start scenario")]
    public void StartScenario()
    {
        CancelInvoke(nameof(StartScenario));
        ActionsDone = 0;
        warningsGiven = 0;
        TimeLeft = timeLimit;
        CurrentState = State.Alarming;

        if (alarmSound != null)
        {
            alarmSound.loop = true;
            alarmSound.Play();
        }

        if (scenarioManager != null) scenarioManager.ApplyScenario(alarmValues);
        Debug.Log("[AlarmScenario] ALARM: " + scenarioName + " - you have " + timeLimit + " s to act.");

        Started?.Invoke();
        onAlarmStart.Invoke();
        if (feedback != null) feedback.ShowAlarm(scenarioName, instruction);
    }

    /// <summary>Stops the scenario silently (no message). Useful when switching scenarios.</summary>
    [ContextMenu("Stop scenario")]
    public void StopScenario()
    {
        CancelInvoke(nameof(StartScenario));
        CurrentState = State.Idle;
        StopAlarmSound();
    }

    void Update()
    {
        if (startKey >= 0 && KeyPressed(startKey))
        {
            StartScenario();
            return;
        }
        if (stopWithKey0 && IsActive && KeyPressed(0))
        {
            StopScenario();
            Debug.Log("[AlarmScenario] Alarm stopped with key 0: " + scenarioName);
            if (feedback != null) feedback.Clear();
            return;
        }

        if (CurrentState != State.Alarming) return;

        TimeLeft -= Time.deltaTime;
        if (feedback != null) feedback.ShowTimer(Mathf.Max(TimeLeft, 0f), timeLimit);

        if (TimeLeft <= 0f) Mistake("No action for " + Mathf.RoundToInt(timeLimit) + " seconds");
    }

    /// <summary>Call this when the nurse does the right thing.</summary>
    public void RegisterCorrectAction()
    {
        if (!IsActive) return;

        ActionsDone++;
        if (ActionsDone >= requiredActions)
        {
            Resolve();
            return;
        }

        // Partial progress (Scenario 3): give the nurse a fresh timer.
        TimeLeft = timeLimit;
        onActionProgress.Invoke();
        if (feedback != null) feedback.ShowProgress(ActionsDone, requiredActions);
    }

    /// <summary>Call this when the nurse does something wrong.</summary>
    public void RegisterWrongAction(string reason)
    {
        if (!IsActive) return;
        Mistake(reason);
    }

    /// <summary>Inspector-friendly version (UnityEvents can't pass a custom string easily).</summary>
    public void RegisterWrongAction() => RegisterWrongAction("Wrong action");

    void Mistake(string reason)
    {
        if (warningsGiven < warningsBeforeDeath)
        {
            warningsGiven++;
            TimeLeft = timeLimit; // try again
            Debug.Log("[AlarmScenario] PATIENT AT RISK (" + reason + ") - try again.");
            if (feedback != null) feedback.ShowRisk(reason);
        }
        else
        {
            CurrentState = State.Failed;
            StopAlarmSound();
            Debug.Log("[AlarmScenario] YOUR PATIENT DIED (" + reason + ").");
            if (feedback != null) feedback.ShowDied();
            onPatientDied.Invoke();
        }
    }

    void Resolve()
    {
        CurrentState = State.Resolved;
        StopAlarmSound();
        if (scenarioManager != null) scenarioManager.ApplyScenario(normalValues);
        Debug.Log("[AlarmScenario] CORRECT ACTION - alarm resolved: " + scenarioName);
        if (feedback != null) feedback.ShowSuccess();
        onResolved.Invoke();
    }

    void StopAlarmSound()
    {
        if (alarmSound != null) alarmSound.Stop();
    }

    /// <summary>True on the frame a number key (top row or numpad) is pressed.</summary>
    static bool KeyPressed(int n)
    {
        if (n < 0 || n > 9) return false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        Key[] digits = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
                         Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        Key[] numpad = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4,
                         Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
        return kb[digits[n]].wasPressedThisFrame || kb[numpad[n]].wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n);
#endif
    }
}
