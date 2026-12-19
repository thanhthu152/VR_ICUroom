using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

/// <summary>
/// Training video screen for the ICU room (World Space Canvas, works with XR ray interactors).
/// Plays one or more VideoClips onto a RawImage via a RenderTexture, with
/// Play/Pause, Stop, -10s/+10s, Previous/Next and a seek slider.
/// </summary>
[RequireComponent(typeof(VideoPlayer))]
public class TrainingVideoPlayer : MonoBehaviour
{
    [Header("Videos")]
    public VideoClip[] clips;
    [Tooltip("Optional titles, same order as clips. Falls back to the clip name.")]
    public string[] clipTitles;
    public bool playOnStart = false;

    [Header("Display")]
    public RawImage screen;
    [Tooltip("Optional. A 1920x1080 RenderTexture is created if left empty.")]
    public RenderTexture renderTexture;
    public AudioSource audioSource;

    [Header("Controls (all optional)")]
    public Button playPauseButton;
    public TMP_Text playPauseLabel;
    public Button stopButton;
    public Button back10Button;
    public Button forward10Button;
    public Button prevButton;
    public Button nextButton;
    public Slider progressSlider;
    public TMP_Text timeText;
    public TMP_Text titleText;

    VideoPlayer vp;
    int index;
    bool finished;

    void Awake()
    {
        vp = GetComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.isLooping = false;
        vp.source = VideoSource.VideoClip;

        // Video -> RenderTexture -> RawImage
        if (renderTexture == null)
        {
            renderTexture = new RenderTexture(1920, 1080, 0);
            renderTexture.name = "RT_TrainingVideo";
        }
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = renderTexture;
        vp.aspectRatio = VideoAspectRatio.FitInside;
        if (screen != null) screen.texture = renderTexture;
        ClearScreen();

        // Sound through a 3D AudioSource placed at the screen
        if (audioSource != null)
        {
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.EnableAudioTrack(0, true);
            vp.SetTargetAudioSource(0, audioSource);
        }

        vp.prepareCompleted += OnPrepared;
        vp.loopPointReached += OnFinished;
        vp.errorReceived += (p, msg) => Debug.LogError("[TrainingVideoPlayer] " + msg);

        if (playPauseButton) playPauseButton.onClick.AddListener(TogglePlayPause);
        if (stopButton) stopButton.onClick.AddListener(StopVideo);
        if (back10Button) back10Button.onClick.AddListener(() => Skip(-10));
        if (forward10Button) forward10Button.onClick.AddListener(() => Skip(10));
        if (prevButton) prevButton.onClick.AddListener(() => LoadClip(index - 1, true));
        if (nextButton) nextButton.onClick.AddListener(() => LoadClip(index + 1, true));
        if (progressSlider)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.onValueChanged.AddListener(OnSliderMoved);
        }
    }

    void Start()
    {
        if (clips != null && clips.Length > 0) LoadClip(0, playOnStart);
        else if (titleText) titleText.text = "No video assigned";
    }

    // ---------- Public controls (can also be called from other scripts, e.g. ScenarioManager) ----------

    public void TogglePlayPause()
    {
        if (vp.clip == null) return;
        if (vp.isPlaying) vp.Pause();
        else
        {
            if (finished) { vp.time = 0; finished = false; }
            vp.Play();
        }
        RefreshLabel();
    }

    public void StopVideo()
    {
        vp.Stop();          // Stop also releases the prepared state
        finished = false;
        ClearScreen();
        vp.Prepare();       // prepare again so seeking works right away
        RefreshLabel();
    }

    public void Skip(double seconds)
    {
        if (!vp.isPrepared) return;
        vp.time = Mathf.Clamp((float)(vp.time + seconds), 0f, (float)vp.length);
        finished = false;
    }

    public void LoadClip(int i, bool autoPlay)
    {
        if (clips == null || clips.Length == 0) return;
        index = (i % clips.Length + clips.Length) % clips.Length; // wrap around
        vp.Stop();
        ClearScreen();
        finished = false;
        vp.clip = clips[index];
        if (titleText)
        {
            bool hasTitle = clipTitles != null && index < clipTitles.Length && !string.IsNullOrEmpty(clipTitles[index]);
            titleText.text = hasTitle ? clipTitles[index] : clips[index].name;
        }
        pendingAutoPlay = autoPlay;
        vp.Prepare();
        RefreshLabel();
    }

    // ---------- Internals ----------

    bool pendingAutoPlay;

    void OnPrepared(VideoPlayer p)
    {
        if (pendingAutoPlay) { p.Play(); pendingAutoPlay = false; }
        RefreshLabel();
    }

    void OnFinished(VideoPlayer p)
    {
        finished = true;
        RefreshLabel();
    }

    void OnSliderMoved(float value)
    {
        if (!vp.isPrepared || vp.length <= 0) return;
        vp.time = value * vp.length;
        finished = false;
    }

    void Update()
    {
        if (!vp.isPrepared || vp.length <= 0) return;

        if (progressSlider) progressSlider.SetValueWithoutNotify((float)(vp.time / vp.length));
        if (timeText) timeText.text = Format(vp.time) + " / " + Format(vp.length);
    }

    void RefreshLabel()
    {
        if (!playPauseLabel) return;
        if (vp.isPlaying) playPauseLabel.text = "Pause";
        else playPauseLabel.text = finished ? "Replay" : "Play";
    }

    void ClearScreen()
    {
        var old = RenderTexture.active;
        RenderTexture.active = renderTexture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = old;
    }

    static string Format(double seconds)
    {
        int s = Mathf.Max(0, (int)seconds);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    void OnDestroy()
    {
        if (vp != null)
        {
            vp.prepareCompleted -= OnPrepared;
            vp.loopPointReached -= OnFinished;
        }
    }
}
