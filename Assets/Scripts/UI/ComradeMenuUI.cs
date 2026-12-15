using UnityEngine;

public class ComradeMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject comradePanel;
    [SerializeField] private GameObject joystickArea;

    [Header("Settings")]
    [SerializeField] private bool pauseGameplay = true;

    public bool IsOpen { get; private set; }

    private float previousTimeScale;
    private bool previousJoystickState;
    private bool pausedByMenu;

    private void Awake()
    {
        if (comradePanel != null)
            comradePanel.SetActive(false);

        IsOpen = false;
    }

    public void OpenMenu()
    {
        if (IsOpen || comradePanel == null)
            return;

        IsOpen = true;

        if (joystickArea != null)
        {
            previousJoystickState =
                joystickArea.activeSelf;

            joystickArea.SetActive(false);
        }

        if (pauseGameplay)
        {
            previousTimeScale = Time.timeScale;

            Time.timeScale = 0f;

            pausedByMenu = true;
        }

        comradePanel.SetActive(true);
    }

    public void CloseMenu()
    {
        if (!IsOpen)
            return;

        IsOpen = false;

        if (comradePanel != null)
            comradePanel.SetActive(false);

        if (joystickArea != null)
        {
            joystickArea.SetActive(
                previousJoystickState
            );
        }

        if (pausedByMenu)
        {
            Time.timeScale = previousTimeScale;
            pausedByMenu = false;
        }
    }

    private void OnDisable()
    {
        if (IsOpen)
            CloseMenu();
    }
}