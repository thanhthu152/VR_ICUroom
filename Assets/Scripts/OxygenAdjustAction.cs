using ICUSim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scenario 2 (Low exhaled volume): the nurse opens Settings on the ventilator screen,
/// adjusts O2 with the + / - buttons until the white marker is in the green zone,
/// and keeps it there for a few seconds.
///
///   green zone for holdSeconds  -> correct action (alarm resolved, panel closes)
///   orange zone for holdSeconds -> "Patient at risk" (too much oxygen)
///   no action for 30 s          -> "Patient at risk" (handled by AlarmScenario)
///
/// While the nurse adjusts, the patient values move live between the alarm values
/// and the normal values, so VTe / FiO2 / SpO2 react on the screens.
///
/// Put this script on Ventilator_screen (NOT on SettingsPanel, because the panel is
/// switched off most of the time). It finds the panel parts by name automatically:
/// SettingsPanel, Btn_Plus, Btn_Minus, Txt_O2Value, Txt_Hint, Bar, Bar/Marker.
///
/// Values are for DEMONSTRATION ONLY, not clinically validated.
/// </summary>
public class OxygenAdjustAction : MonoBehaviour
{
    [Header("Scenario")]
    [Tooltip("The AlarmScenario of Scenario 2 (Scenario2_LowVolume).")]
    public AlarmScenario scenario;
    public ScenarioManager scenarioManager;
    public PatientModel patient;
    [Tooltip("ScenarioManager index with the alarm values (2 = Low exhaled volume).")]
    public int alarmValues = 2;
    [Tooltip("ScenarioManager index with the normal values (0 = Normal).")]
    public int normalValues = 0;

    [Header("Panel parts (leave empty = found automatically by name)")]
    public GameObject settingsPanel;
    public Button plusButton;
    public Button minusButton;
    public TMP_Text valueText;
    public TMP_Text hintText;
    public RectTransform bar;
    public RectTransform marker;

    [Header("O2 scale (must match the coloured zones of the bar)")]
    public int startValue = 40;
    public int minValue = 21;
    public int maxValue = 100;
    public int step = 5;
    public int targetMin = 50;
    public int targetMax = 70;

    [Header("Timing")]
    [Tooltip("Seconds the value must stay in the green (or orange) zone.")]
    public float holdSeconds = 3f;

    [Header("Hint texts")]
    public string hintDefault = "Keep O2 in the green zone!!";
    public string hintHold = "Hold it there... {0}";
    public string hintTooHigh = "Too much O2!";

    int value;
    float holdTimer;
    bool wrongReported;

    void Awake()
    {
        if (patient == null) patient = FindFirstObjectByType<PatientModel>();
        if (scenarioManager == null) scenarioManager = FindFirstObjectByType<ScenarioManager>();

        // Transform.Find also finds children that are switched off.
        Transform panel = settingsPanel != null ? settingsPanel.transform : transform.Find("SettingsPanel");
        if (panel == null)
        {
            Debug.LogWarning("[OxygenAdjustAction] Could not find 'SettingsPanel' under " + name);
            return;
        }
        settingsPanel = panel.gameObject;

        if (plusButton == null)  plusButton  = Find<Button>(panel, "Btn_Plus");
        if (minusButton == null) minusButton = Find<Button>(panel, "Btn_Minus");
        if (valueText == null)   valueText   = Find<TMP_Text>(panel, "Txt_O2Value");
        if (hintText == null)    hintText    = Find<TMP_Text>(panel, "Txt_Hint");
        if (bar == null)         bar         = Find<RectTransform>(panel, "Bar");
        if (marker == null)      marker      = Find<RectTransform>(panel, "Bar/Marker");

        if (plusButton != null)  plusButton.onClick.AddListener(() => Change(+step));
        if (minusButton != null) minusButton.onClick.AddListener(() => Change(-step));

        value = startValue;
        UpdateUI();
    }

    void OnEnable()
    {
        if (scenario != null) scenario.Started += ResetValue;
    }

    void OnDisable()
    {
        if (scenario != null) scenario.Started -= ResetValue;
    }

    /// <summary>Back to the start value when the alarm (re)starts.</summary>
    public void ResetValue()
    {
        value = startValue;
        holdTimer = 0f;
        wrongReported = false;
        UpdateUI();
    }

    /// <summary>Called by the + / - buttons.</summary>
    public void Change(int delta)
    {
        int newValue = Mathf.Clamp(value + delta, minValue, maxValue);
        if (newValue == value) return;
        value = newValue;
        holdTimer = 0f;
        UpdateUI();
        UpdatePatient();
    }

    void Update()
    {
        bool running = scenario != null && scenario.IsActive
                       && settingsPanel != null && settingsPanel.activeInHierarchy;
        if (!running)
        {
            holdTimer = 0f;
            return;
        }

        bool inGreen = value >= targetMin && value <= targetMax;
        bool tooHigh = value > targetMax;

        if (inGreen)
        {
            holdTimer += Time.deltaTime;
            int left = Mathf.CeilToInt(holdSeconds - holdTimer);
            SetHint(string.Format(hintHold, Mathf.Max(left, 1)));

            if (holdTimer >= holdSeconds)
            {
                holdTimer = 0f;
                scenario.RegisterCorrectAction();   // AlarmScenario sets the normal values
                settingsPanel.SetActive(false);
                SetHint(hintDefault);
            }
        }
        else if (tooHigh)
        {
            holdTimer += Time.deltaTime;
            SetHint(hintTooHigh);

            if (holdTimer >= holdSeconds && !wrongReported)
            {
                wrongReported = true;               // only once until the nurse leaves the orange zone
                scenario.RegisterWrongAction("Too much oxygen");
            }
        }
        else
        {
            holdTimer = 0f;
            wrongReported = false;
            SetHint(hintDefault);
        }

        if (!tooHigh) wrongReported = false;
    }

    // ---------- Screen ----------

    void UpdateUI()
    {
        if (valueText != null) valueText.text = value.ToString();

        if (marker != null && bar != null)
        {
            float w = bar.rect.width;
            float t = Mathf.InverseLerp(minValue, maxValue, value);
            Vector2 p = marker.anchoredPosition;
            p.x = -w / 2f + t * w;
            marker.anchoredPosition = p;
        }
    }

    void SetHint(string text)
    {
        if (hintText != null && hintText.text != text) hintText.text = text;
    }

    // ---------- Patient reaction ----------

    /// <summary>0 = alarm values, 1 = normal values.</summary>
    float Recovery()
    {
        if (value < targetMin)
            return Mathf.Clamp01(Mathf.InverseLerp(startValue, targetMin, value));
        if (value <= targetMax)
            return 1f;
        // Above the green zone it gets worse again
        return 1f - 0.5f * Mathf.InverseLerp(targetMax, maxValue, value);
    }

    void UpdatePatient()
    {
        if (scenario == null || !scenario.IsActive) return;
        if (patient == null || scenarioManager == null || scenarioManager.scenarios == null) return;
        if (alarmValues >= scenarioManager.scenarios.Length || normalValues >= scenarioManager.scenarios.Length) return;

        VitalSet a = scenarioManager.scenarios[alarmValues];
        VitalSet n = scenarioManager.scenarios[normalValues];
        float k = Recovery();

        VitalSet v = a.Clone();
        v.name = "Scenario 2 - adjusting O2";
        v.heartRate       = Mathf.Lerp(a.heartRate, n.heartRate, k);
        v.spO2            = Mathf.Lerp(a.spO2, n.spO2, k);
        v.etCO2           = Mathf.Lerp(a.etCO2, n.etCO2, k);
        v.systolic        = Mathf.Lerp(a.systolic, n.systolic, k);
        v.diastolic       = Mathf.Lerp(a.diastolic, n.diastolic, k);
        v.respRate        = Mathf.Lerp(a.respRate, n.respRate, k);
        v.peakPressure    = Mathf.Lerp(a.peakPressure, n.peakPressure, k);
        v.peep            = Mathf.Lerp(a.peep, n.peep, k);
        v.tidalVolumeInsp = Mathf.Lerp(a.tidalVolumeInsp, n.tidalVolumeInsp, k);
        v.tidalVolumeExp  = Mathf.Lerp(a.tidalVolumeExp, n.tidalVolumeExp, k);
        v.fiO2            = value;   // the FiO2 tile shows what the nurse set

        patient.SetTarget(v);
    }

    static T Find<T>(Transform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        if (t == null)
        {
            Debug.LogWarning("[OxygenAdjustAction] Could not find '" + path + "' in " + root.name);
            return null;
        }
        return t.GetComponent<T>();
    }
}
