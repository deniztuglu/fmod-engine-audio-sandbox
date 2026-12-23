using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Refits the HUD and the camera for phone screens. A landscape screen without touch keeps the original layout.
/// </summary>
public class PhoneLayout : MonoBehaviour
{
    /// <summary>Gap under the throttle, in touch control units. Leaves room for the telemetry chart in portrait.</summary>
    public static float ThrottleBottom => IsPortrait ? 176f : 16f;

    private static bool IsPortrait => Screen.height > Screen.width;

    [Header("HUD")]
    [SerializeField] private CanvasScaler _hud;
    [SerializeField] private RectTransform _telemetry;

    [Header("Portrait")]
    [Tooltip("HUD width in portrait. The landscape HUD is 1920 wide, which makes text unreadable on a phone held upright.")]
    [SerializeField] private float _portraitHudWidth = 1000f;
    [Tooltip("Width of the canvas behind each ship's name in portrait.")]
    [SerializeField] private float _portraitTitleWidth = 1350f;
    [Tooltip("How far down each ship's name sits in portrait, so it clears the heading.")]
    [SerializeField] private float _portraitTitleTop = 230f;
    [Tooltip("The camera widens until it sees at least this many degrees from side to side.")]
    [SerializeField] private float _minHorizontalFov = 50f;

    private CanvasScaler[] _titles;
    private RectTransform[] _titleTexts;
    private Vector2[] _titlePositions;
    private Vector2 _hudReference;
    private Vector2 _telemetrySize;
    private CinemachineCamera[] _cameras; // One per ship.
    private float[] _cameraFovs;
    private (int width, int height, bool touch) _applied;

    void Start()
    {
        _hudReference = _hud.referenceResolution;
        _telemetrySize = _telemetry.sizeDelta;

        var ships = FindObjectsByType<SpaceshipController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _titles = new CanvasScaler[ships.Length];
        _titleTexts = new RectTransform[ships.Length];
        _titlePositions = new Vector2[ships.Length];
        for (int i = 0; i < ships.Length; i++)
        {
            _titles[i] = ships[i].GetComponentInChildren<CanvasScaler>(true);
            _titleTexts[i] = (RectTransform)_titles[i].transform.GetChild(0);
            _titlePositions[i] = _titleTexts[i].anchoredPosition;
        }

        _cameras = FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _cameraFovs = System.Array.ConvertAll(_cameras, camera => camera.Lens.FieldOfView);
    }

    void Update()
    {
        var current = (Screen.width, Screen.height, TouchControls.Active);
        if (current == _applied || Screen.width == 0 || Screen.height == 0) return;
        _applied = current;
        Apply();
    }

    private void Apply()
    {
        bool portrait = IsPortrait;

        _hud.referenceResolution = portrait ? new Vector2(_portraitHudWidth, _hudReference.y) : _hudReference;
        for (int i = 0; i < _titles.Length; i++)
        {
            _titles[i].referenceResolution = portrait ? new Vector2(_portraitTitleWidth, _hudReference.y) : _hudReference;
            _titleTexts[i].anchoredPosition = portrait ? new Vector2(_titlePositions[i].x, -_portraitTitleTop) : _titlePositions[i];
        }

        // In landscape on a phone, shorten the chart and stop it before the throttle in the right corner.
        bool besideThrottle = TouchControls.Active && !portrait;
        float hudHeight = _hud.referenceResolution.x * Screen.height / Screen.width;
        float throttleWidth = 112f / 390f * hudHeight;
        _telemetry.sizeDelta = besideThrottle
            ? new Vector2(_telemetrySize.x - throttleWidth, Mathf.Min(_telemetrySize.y, hudHeight * 0.36f))
            : _telemetrySize;
        _telemetry.anchoredPosition = besideThrottle ? new Vector2(-throttleWidth, 0f) : Vector2.zero;

        float aspect = (float)Screen.width / Screen.height;
        float narrowFov = 2f * Mathf.Atan(Mathf.Tan(_minHorizontalFov * 0.5f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg;
        for (int i = 0; i < _cameras.Length; i++)
            _cameras[i].Lens.FieldOfView = Mathf.Max(_cameraFovs[i], narrowFov);
    }
}
