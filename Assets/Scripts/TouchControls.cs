using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// On-screen controls for phones and tablets: throttle, previous/next ship, skybox, drag to orbit, pinch to zoom.
/// Nothing is created until the device is a phone or the screen is touched, so mouse and keyboard play is unchanged.
/// </summary>
public class TouchControls : MonoBehaviour
{
    [Header("HUD")]
    [SerializeField] private Canvas _hud;
    [Tooltip("Keyboard hints that the touch buttons replace. The first one also provides the font.")]
    [SerializeField] private TextMeshProUGUI[] _keyboardHints;

    [Header("Feel")]
    [Tooltip("Degrees of orbit for a drag across the short side of the screen.")]
    [SerializeField] private float _orbitDegreesPerSwipe = 180f;

    /// <summary>True once touch controls are on screen.</summary>
    public static bool Active { get; private set; }

    /// <summary>Throttle position from 0 to 1. Springs back to 0 on release, like letting go of W.</summary>
    public static float Throttle { get; private set; }

    /// <summary>How much two fingers spread this frame. 1 means no change, 2 means twice as far apart.</summary>
    public static float PinchRatio { get; private set; } = 1f;

    private static readonly Color _backing = new(0f, 0f, 0f, 0.35f); // Keeps labels readable in the bright hall.
    private static Vector2 _look;
    private Vector2 _pendingLook;
    private float _pendingPinch = 1f;
    private RectTransform _throttleTrack;

    void Start()
    {
        if (Application.isMobilePlatform) Show();
    }

    void Update()
    {
        // iPads report themselves as Macs, so a real touch is the reliable signal there.
        if (!Active && Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) Show();
        if (_throttleTrack != null) _throttleTrack.anchoredPosition = new Vector2(-16f, PhoneLayout.ThrottleBottom); // Moves when the phone rotates.
    }

    void LateUpdate()
    {
        // Publish one frame's worth of dragging at a time, so every reader sees the same value during Update.
        _look = _pendingLook;
        PinchRatio = _pendingPinch;
        _pendingLook = Vector2.zero;
        _pendingPinch = 1f;
    }

    void OnDestroy()
    {
        Active = false;
        Throttle = 0f;
        PinchRatio = 1f;
        _look = Vector2.zero;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) Throttle = 0f;
    }

    private void Show()
    {
        Active = true;
        Cursor.lockState = CursorLockMode.None; // A locked cursor hides touches from the interface.
        foreach (var hint in _keyboardHints) hint.gameObject.SetActive(false);
        BuildInterface();

        // Each ship has its own camera.
        foreach (var cameraInput in FindObjectsByType<CinemachineInputAxisController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            cameraInput.ReadControlValueOverride = ReadLook;
    }

    /// <summary>
    /// The default Look action follows any pointer, so holding the throttle would also spin the camera.
    /// While touch is in use, only drags on the open part of the screen reach the camera.
    /// </summary>
    private float ReadLook(InputAction action, IInputAxisOwner.AxisDescriptor.Hints hint, Object context,
        CinemachineInputAxisController.Reader.ControlValueReader defaultReader)
    {
        var device = action.activeControl?.device;
        if (device != null && device is not Touchscreen) return defaultReader(action, hint, context, null);

        float degreesPerPixel = _orbitDegreesPerSwipe / Mathf.Min(Screen.width, Screen.height);
        Vector2 speed = _look * degreesPerPixel / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
        return hint switch
        {
            IInputAxisOwner.AxisDescriptor.Hints.X => speed.x,
            IInputAxisOwner.AxisDescriptor.Hints.Y => speed.y,
            _ => 0f,
        };
    }

    // ---- Interface ----
    // The canvas scales so that the short side of the screen is 390 units, which is close to one unit per point on a phone.

    private void BuildInterface()
    {
        var canvasObject = new GameObject("Touch Controls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = _hud.gameObject.layer;

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; // Same camera as the HUD, so it gets the same screen effects.
        canvas.worldCamera = _hud.worldCamera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 10;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390f, 390f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var look = CreateImage("Look Area", canvasObject.transform, Color.clear);
        Place(look.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        look.gameObject.AddComponent<TouchPad>().Moved = OnLookPadMoved;

        CreateButton(canvasObject.transform, "[ <- ]\n<size=50%>Previous", new Vector2(0f, 0.6f), new Vector2(12f, 0f),
            () => GameManager.Instance.PreviousShip());
        CreateButton(canvasObject.transform, "[ -> ]\n<size=50%>Next", new Vector2(1f, 0.6f), new Vector2(-12f, 0f),
            () => GameManager.Instance.NextShip());
        if (GameManager.Instance.HasSkyboxChoice)
            CreateButton(canvasObject.transform, "[ * ]\n<size=50%>Skybox", new Vector2(0f, 0.6f), new Vector2(12f, -66f),
            () => GameManager.Instance.NextSkybox());

        CreateThrottle(canvasObject.transform);
    }

    private void CreateButton(Transform parent, string label, Vector2 anchor, Vector2 position, System.Action pressed)
    {
        var area = CreateImage(label, parent, _backing);
        Place(area.rectTransform, anchor, anchor, new Vector2(anchor.x, 0.5f), position, new Vector2(88f, 64f));
        area.gameObject.AddComponent<TouchPad>().Pressed = pressed;
        CreateLabel(area.transform, label, 26f);
    }

    private void CreateThrottle(Transform parent)
    {
        Color accent = _keyboardHints[0].color;

        var track = CreateImage("Throttle", parent, _backing);
        Place(track.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-16f, PhoneLayout.ThrottleBottom), new Vector2(80f, 150f));

        _throttleTrack = track.rectTransform;

        var fill = CreateImage("Fill", track.transform, new Color(accent.r, accent.g, accent.b, 0.35f));
        fill.raycastTarget = false;
        Place(fill.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

        for (int edge = 0; edge < 2; edge++)
        {
            var line = CreateImage("Edge", track.transform, new Color(accent.r, accent.g, accent.b, 0.8f));
            line.raycastTarget = false;
            Place(line.rectTransform, new Vector2(0f, edge), new Vector2(1f, edge), new Vector2(0.5f, edge), Vector2.zero, new Vector2(0f, 2f));
        }

        CreateLabel(track.transform, "Throttle", 14f);

        var pad = track.gameObject.AddComponent<TouchPad>();
        pad.Held = position =>
        {
            Rect rect = track.rectTransform.rect;
            // Leave a margin at both ends so idle and full power are easy to reach with a thumb.
            Throttle = Mathf.InverseLerp(rect.yMin + rect.height * 0.1f, rect.yMax - rect.height * 0.15f, position.y);
            fill.rectTransform.anchorMax = new Vector2(1f, Throttle);
        };
        pad.Released = () =>
        {
            Throttle = 0f;
            fill.rectTransform.anchorMax = new Vector2(1f, 0f);
        };
    }

    private void CreateLabel(Transform parent, string text, float size)
    {
        var label = Instantiate(_keyboardHints[0], parent);
        label.gameObject.SetActive(true);
        label.name = "Label";
        label.text = text;
        label.fontSize = size;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.gameObject.layer = parent.gameObject.layer;
        image.transform.SetParent(parent, false);
        image.color = color;
        return image;
    }

    private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private void OnLookPadMoved(IReadOnlyDictionary<int, Vector2> fingers, int movedFinger, Vector2 delta)
    {
        if (fingers.Count == 1)
        {
            _pendingLook += delta;
            return;
        }

        // Two or more fingers: compare the distance to another finger before and after this move.
        foreach (var finger in fingers)
        {
            if (finger.Key == movedFinger) continue;
            float after = Vector2.Distance(fingers[movedFinger], finger.Value);
            float before = Vector2.Distance(fingers[movedFinger] - delta, finger.Value);
            if (before > 1f && after > 1f) _pendingPinch *= after / before;
            return;
        }
    }
}
