using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// The "video monitor" on the wall. It shows:
///   - the orientation video (later, Part 2)
///   - the alarm panel with instruction + 30 s countdown
///   - "Correct action" (green), "Patient at risk" (red), "Your patient died!" (dark)
///
/// Build a World Space Canvas with one child panel per state and drag them in here.
/// Any field can be left empty; the script just skips it.
/// </summary>
public class FeedbackMonitor : MonoBehaviour
{
    [Header("Orientation video")]
    public VideoPlayer orientationVideo;
    [Tooltip("The RawImage (or panel) that displays the video's RenderTexture.")]
    public GameObject videoScreen;

    [Header("Alarm panel")]
    public GameObject alarmPanel;
    public TMP_Text alarmTitle;
    public TMP_Text alarmInstruction;
    public TMP_Text timerText;
    [Tooltip("Optional radial/bar Image (Image Type = Filled).")]
    public Image timerFill;
    [Tooltip("Timer turns this colour in the last 10 seconds.")]
    public Color timerWarningColor = new Color(0.96f, 0.75f, 0.2f);

    [Header("Result panels")]
    public GameObject successPanel;
    public GameObject riskPanel;
    [Tooltip("Optional text inside the risk panel that shows why (e.g. 'No action for 30 seconds').")]
    public TMP_Text riskReason;
    public GameObject diedPanel;

    [Header("Behaviour")]
    [Tooltip("How long 'Patient at risk' stays before going back to the alarm panel.")]
    public float riskMessageSeconds = 3f;
    [Tooltip("How long 'Correct action' stays. 0 = stays until the next scenario.")]
    public float successMessageSeconds = 0f;

    [Header("Sounds (optional)")]
    public AudioSource sfxSource;
    public AudioClip successClip;
    public AudioClip errorClip;
    public AudioClip diedClip;

    Color timerDefaultColor = Color.white;
    Coroutine hideRoutine;

    void Awake()
    {
        if (timerText != null) timerDefaultColor = timerText.color;
        ShowOnly(null);
    }

    // ---------- Orientation video ----------

    [ContextMenu("Play orientation video")]
    public void PlayOrientation()
    {
        ShowOnly(videoScreen);
        if (orientationVideo != null)
        {
            orientationVideo.Stop();
            orientationVideo.Play();
        }
    }

    // ---------- Called by AlarmScenario ----------

    public void ShowAlarm(string title, string instruction)
    {
        if (orientationVideo != null) orientationVideo.Stop();
        ShowOnly(alarmPanel);
        if (alarmTitle != null) alarmTitle.text = title;
        if (alarmInstruction != null) alarmInstruction.text = instruction;
    }

    public void ShowTimer(float secondsLeft, float total)
    {
        if (timerText != null)
        {
            timerText.text = Mathf.CeilToInt(secondsLeft).ToString();
            timerText.color = secondsLeft <= 10f ? timerWarningColor : timerDefaultColor;
        }
        if (timerFill != null) timerFill.fillAmount = total > 0f ? secondsLeft / total : 0f;
    }

    public void ShowProgress(int done, int required)
    {
        if (alarmInstruction != null)
            alarmInstruction.text = "Good! " + done + " / " + required + " done. Keep going.";
        Play(successClip);
    }

    public void ShowSuccess()
    {
        ShowOnly(successPanel);
        Play(successClip);
        if (successMessageSeconds > 0f) hideRoutine = StartCoroutine(HideAfter(successMessageSeconds, null));
    }

    public void ShowRisk(string reason)
    {
        ShowOnly(riskPanel);
        if (riskReason != null) riskReason.text = reason;
        Play(errorClip);
        // After a few seconds go back to the alarm panel so the nurse sees the timer again.
        hideRoutine = StartCoroutine(HideAfter(riskMessageSeconds, alarmPanel));
    }

    public void ShowDied()
    {
        ShowOnly(diedPanel);
        Play(diedClip != null ? diedClip : errorClip);
    }

    public void Clear() => ShowOnly(null);

    // ---------- Helpers ----------

    void ShowOnly(GameObject panel)
    {
        if (hideRoutine != null) { StopCoroutine(hideRoutine); hideRoutine = null; }
        SetActive(videoScreen, panel == videoScreen);
        SetActive(alarmPanel, panel == alarmPanel);
        SetActive(successPanel, panel == successPanel);
        SetActive(riskPanel, panel == riskPanel);
        SetActive(diedPanel, panel == diedPanel);
    }

    IEnumerator HideAfter(float seconds, GameObject thenShow)
    {
        yield return new WaitForSeconds(seconds);
        hideRoutine = null;
        ShowOnly(thenShow);
    }

    static void SetActive(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }

    void Play(AudioClip clip)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip);
    }
}
