using UnityEngine;

public class WorldMapUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private GameObject joystickArea;

    [Header("Settings")]
    [SerializeField] private bool pauseGameplay = true;

    public bool IsOpen { get; private set; }

    private float previousTimeScale = 1f;
    private bool previousJoystickState;
    private bool pausedByMap;

    private void Awake()
    {
        if (mapPanel != null)
            mapPanel.SetActive(false);

        IsOpen = false;
    }

    public void OpenMap()
    {
        if (IsOpen || mapPanel == null)
            return;

        IsOpen = true;

        if (joystickArea != null)
        {
            previousJoystickState = joystickArea.activeSelf;
            joystickArea.SetActive(false);
        }

        if (pauseGameplay)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            pausedByMap = true;
        }

        mapPanel.SetActive(true);
    }

    public void CloseMap()
    {
        if (!IsOpen)
            return;

        IsOpen = false;

        if (mapPanel != null)
            mapPanel.SetActive(false);

        if (joystickArea != null)
            joystickArea.SetActive(previousJoystickState);

        if (pausedByMap)
        {
            Time.timeScale = previousTimeScale;
            pausedByMap = false;
        }
    }

    public void SelectCurrentRegion()
    {
        CloseMap();
    }

    private void OnDisable()
    {
        if (IsOpen)
            CloseMap();
    }
}