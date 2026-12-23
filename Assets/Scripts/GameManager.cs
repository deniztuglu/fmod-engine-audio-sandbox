using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using FMODUnity;

[DefaultExecutionOrder(-300)] // Must switch the ships off before their FMOD emitters (order -220) wake up, see Start.
public class GameManager : MonoBehaviour
{
    [Header("Ships")]
    [SerializeField] private SpaceshipController[] _spaceships;
    private int _activeSpaceShipIndex = 0;

    [Header("Skybox")]
    [SerializeField] private Material[] _skyboxes;
    private int _activeSkyboxIndex = 0;

    [Header("Playables")]
    [SerializeField] private PlayableDirector _transitionPlayable;

    [Header("Audio")]
    [SerializeField] private EventReference _transitionSound;

    public static GameManager Instance;
    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            DisableAllShips();
        }
        else
            Destroy(gameObject);
    }

    IEnumerator Start()
    {
        if (!Application.isMobilePlatform)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        Application.targetFrameRate = -1; // Let the browser pace frames to the display.
#else
        Application.targetFrameRate = 120;
#endif

        // In a browser the FMOD banks are still downloading at this point. A ship that wakes up before they are ready
        // can't find its engine event and stays silent until it is selected again.
        while (!RuntimeManager.HaveAllBanksLoaded) yield return null;

        Initialize();
    }

    void Update()
    {
        HandleSelectShip();
        HandleChangeSkybox();
    }

    void Initialize()
    {
        if (_spaceships.Length < 1) return;

        ActivateShip(0);
    }

    void DisableAllShips()
    {
        foreach (var spaceShip in _spaceships)
        {
            spaceShip.gameObject.SetActive(false);
        }
    }

    void ActivateShip(int index)
    {
        PlayTransitionPlayable();
        DisableAllShips();
        _spaceships[index].gameObject.SetActive(true);
    }

    void HandleSelectShip()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return; // Phones have no keyboard.

        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) PreviousShip();
        else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) NextShip();
    }

    void HandleChangeSkybox()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame) NextSkybox();
    }

    // Called by the keyboard above and by the on-screen buttons in TouchControls.
    public void PreviousShip() => SelectShip(_activeSpaceShipIndex - 1);
    public void NextShip() => SelectShip(_activeSpaceShipIndex + 1);

    void SelectShip(int index)
    {
        _activeSpaceShipIndex = (index + _spaceships.Length) % _spaceships.Length;
        ActivateShip(_activeSpaceShipIndex);
    }

    public bool HasSkyboxChoice => _skyboxes.Length > 1;

    public void NextSkybox()
    {
        if (!HasSkyboxChoice) return;

        _activeSkyboxIndex = (_activeSkyboxIndex + 1) % _skyboxes.Length;
        RenderSettings.skybox = _skyboxes[_activeSkyboxIndex];
        PlayTransitionPlayable();
    }

    void PlayTransitionPlayable()
    {
        PlayTransitionSound();
        _transitionPlayable.Play();
    }

    void PlayTransitionSound()
    {
        if (_transitionSound.IsNull) return;
        RuntimeManager.PlayOneShot(_transitionSound, transform.position);
    }
}