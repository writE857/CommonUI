using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class PondWaterController : MonoBehaviour
{
    public const int WaterLevelSteps = 10;

    private static readonly int WaterLevelProperty = Shader.PropertyToID("_WaterLevel");
    private static readonly int[] DemoLevels = { 10, 2, 8, 0, 6 };

    [SerializeField, Range(0f, 1f)] private float initialWaterLevel = 0.6f;
    [SerializeField, Min(0f)] private float transitionDuration = 1.15f;
    [SerializeField] private bool autoDemo;
    [SerializeField] private bool showDemoControls;

    private MeshRenderer pondRenderer;
    private MaterialPropertyBlock waterProperties;
    private float transitionStart;
    private float targetLevel;
    private float transitionElapsed;
    private bool demoPlaying;
    private float demoCountdown;
    private int demoIndex;

    public float CurrentWaterLevel { get; private set; }

    private void OnEnable()
    {
        Initialize();
        ApplyLevel();
    }

    private void Initialize()
    {
        if (waterProperties != null)
            return;

        pondRenderer = GetComponent<MeshRenderer>();
        waterProperties = new MaterialPropertyBlock();
        CurrentWaterLevel = Mathf.Clamp01(initialWaterLevel);
        targetLevel = CurrentWaterLevel;
        demoPlaying = autoDemo;
        demoCountdown = 0.9f;
    }

    public void SetWaterLevel(float normalizedLevel)
    {
        Initialize();
        demoPlaying = false;
        TransitionTo(Mathf.Clamp01(normalizedLevel));
    }

    public void SetWaterLevelStep(int step)
    {
        SetWaterLevel(Mathf.Clamp(step, 0, WaterLevelSteps) / (float)WaterLevelSteps);
    }

    private void Update()
    {
        float elapsed = Time.deltaTime;
        if (demoPlaying)
        {
            demoCountdown -= elapsed;
            if (demoCountdown <= 0f)
            {
                TransitionTo(DemoLevels[demoIndex] / (float)WaterLevelSteps);
                demoIndex = (demoIndex + 1) % DemoLevels.Length;
                demoCountdown = transitionDuration + 1.1f;
            }
        }

        if (CurrentWaterLevel == targetLevel)
            return;

        transitionElapsed += elapsed;
        float fraction = transitionDuration > 0f ? Mathf.Clamp01(transitionElapsed / transitionDuration) : 1f;
        CurrentWaterLevel = fraction < 1f ? Mathf.SmoothStep(transitionStart, targetLevel, fraction) : targetLevel;
        ApplyLevel();
    }

    private void TransitionTo(float nextLevel)
    {
        if (nextLevel == targetLevel)
            return;

        transitionStart = CurrentWaterLevel;
        targetLevel = nextLevel;
        transitionElapsed = 0f;

        if (transitionDuration <= 0f)
        {
            CurrentWaterLevel = targetLevel;
            ApplyLevel();
        }
    }

    private void ApplyLevel()
    {
        pondRenderer.GetPropertyBlock(waterProperties);
        waterProperties.SetFloat(WaterLevelProperty, CurrentWaterLevel);
        pondRenderer.SetPropertyBlock(waterProperties);
    }

    private void OnGUI()
    {
        if (!showDemoControls)
            return;

        float width = Mathf.Min(250f, Screen.width - 24f);
        GUILayout.BeginArea(new Rect(12f, 12f, width, 90f), GUI.skin.box);
        int step = Mathf.RoundToInt(targetLevel * WaterLevelSteps);
        GUILayout.Label($"Water level  {step} / {WaterLevelSteps}");

        int sliderStep = Mathf.RoundToInt(GUILayout.HorizontalSlider(step, 0f, WaterLevelSteps));
        if (sliderStep != step)
            SetWaterLevelStep(sliderStep);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-"))
            SetWaterLevelStep(step - 1);
        if (GUILayout.Button("+"))
            SetWaterLevelStep(step + 1);
        bool playDemo = GUILayout.Toggle(demoPlaying, "Auto");
        if (playDemo && !demoPlaying)
            demoCountdown = 0.25f;
        demoPlaying = playDemo;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
