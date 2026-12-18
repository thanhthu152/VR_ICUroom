using ICUSim;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Start / restart / stop the alarms with the Quest controller buttons
/// (there is no keyboard inside the headset).
///
///   A (right controller, lower button) -> alarm 1   - press again to restart
///   B (right controller, upper button) -> alarm 2
///   X (left controller, lower button)  -> alarm 3
///   Y (left controller, upper button)  -> stop everything, back to normal values
///
/// For each button:
///   - if an AlarmScenario is assigned, the full scenario runs (timer, correct action, messages);
///   - if the field is EMPTY, the button only switches the ScenarioManager values
///     (exactly like keys 1 / 2 / 3 on the keyboard) and plays the alarm sound.
///     Useful to test alarms 2 and 3 before their scenarios exist.
///
/// Put it on the "Simulation" object.
/// </summary>
public class ControllerScenarioButtons : MonoBehaviour
{
    [Header("Full scenarios (leave empty = values-only test)")]
    public AlarmScenario buttonA;
    public AlarmScenario buttonB;
    public AlarmScenario buttonX;

    [Header("Values used when a field above is empty (ScenarioManager index)")]
    public int valuesA = 1;
    public int valuesB = 2;
    public int valuesX = 3;

    [Header("Shared")]
    public ScenarioManager scenarioManager;
    [Tooltip("ScenarioManager index with the normal values (button Y).")]
    public int normalValues = 0;
    [Tooltip("Looping alarm sound for values-only tests (use the same AudioSource as the scenarios' Alarm Sound).")]
    public AudioSource alarmSound;
    public FeedbackMonitor feedback;

    InputAction actionA, actionB, actionX, actionY;

    void OnEnable()
    {
        actionA = MakeAction("<XRController>{RightHand}/primaryButton", () => Press(buttonA, valuesA));
        actionB = MakeAction("<XRController>{RightHand}/secondaryButton", () => Press(buttonB, valuesB));
        actionX = MakeAction("<XRController>{LeftHand}/primaryButton", () => Press(buttonX, valuesX));
        actionY = MakeAction("<XRController>{LeftHand}/secondaryButton", StopAll);
    }

    void OnDisable()
    {
        foreach (var a in new[] { actionA, actionB, actionX, actionY })
        {
            if (a == null) continue;
            a.Disable();
            a.Dispose();
        }
    }

    static InputAction MakeAction(string binding, System.Action onPress)
    {
        var action = new InputAction(type: InputActionType.Button, binding: binding);
        action.performed += _ => onPress();
        action.Enable();
        return action;
    }

    void Press(AlarmScenario scenario, int values)
    {
        StopScenarios(scenario);

        if (scenario != null)
        {
            scenario.StartScenario();   // full scenario (also restarts it)
            return;
        }

        // Values-only test, like pressing 1 / 2 / 3 on the keyboard.
        if (scenarioManager != null) scenarioManager.ApplyScenario(values);
        if (alarmSound != null)
        {
            alarmSound.loop = true;
            if (!alarmSound.isPlaying) alarmSound.Play();
        }
        Debug.Log("[ControllerScenarioButtons] Values-only alarm test: scenario " + values);
    }

    void StopScenarios(AlarmScenario keep)
    {
        foreach (var s in new[] { buttonA, buttonB, buttonX })
            if (s != null && s != keep) s.StopScenario();
    }

    void StopAll()
    {
        StopScenarios(null);
        if (alarmSound != null) alarmSound.Stop();
        if (scenarioManager != null) scenarioManager.ApplyScenario(normalValues);
        if (feedback != null) feedback.Clear();
        Debug.Log("[ControllerScenarioButtons] All alarms stopped (button Y).");
    }
}
