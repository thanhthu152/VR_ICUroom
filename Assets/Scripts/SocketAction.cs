using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Counts a correct action when an object is dropped into this XR Socket.
///
/// Scenario 1: socket at the patient's ET tube / mouth, correct object = suction catheter.
/// Scenario 3: one socket on each gas outlet (O2 / Air / Vacuum), list left empty
///             so any gas tube counts (later: put only the right tube in the list).
/// </summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class SocketAction : MonoBehaviour
{
    public AlarmScenario scenario;

    [Tooltip("Objects that count as correct here. Leave EMPTY = anything counts.")]
    public List<GameObject> correctObjects = new List<GameObject>();

    [Tooltip("If a non-listed object is placed here, count it as a mistake.")]
    public bool wrongObjectIsMistake = true;

    [Tooltip("This socket only counts once per scenario run (taking the tube out and back in doesn't count twice).")]
    public bool countOnlyOnce = true;

    XRSocketInteractor socket;
    bool counted;

    void Awake()
    {
        socket = GetComponent<XRSocketInteractor>();
    }

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnObjectPlaced);
        if (scenario != null) scenario.Started += ResetCount;
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnObjectPlaced);
        if (scenario != null) scenario.Started -= ResetCount;
    }

    public void ResetCount() => counted = false;

    void OnObjectPlaced(SelectEnterEventArgs args)
    {
        if (scenario == null || !scenario.IsActive) return;

        GameObject placed = args.interactableObject.transform.gameObject;
        bool isCorrect = correctObjects.Count == 0 || correctObjects.Contains(placed);

        if (isCorrect)
        {
            if (countOnlyOnce && counted) return;
            counted = true;
            scenario.RegisterCorrectAction();
        }
        else if (wrongObjectIsMistake)
        {
            scenario.RegisterWrongAction("Wrong item: " + placed.name);
        }
    }
}
