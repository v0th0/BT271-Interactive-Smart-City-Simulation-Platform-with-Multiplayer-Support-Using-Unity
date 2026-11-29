using UnityEngine;
using Unity.Cinemachine;

public class CameraModeManager : MonoBehaviour
{
    [Header("Cameras")]
    [SerializeField] private CinemachineCamera playerCamera;
    [SerializeField] private CinemachineCamera hoverCamera;

    [Header("Hover Controller")]
    [SerializeField] private HoverCameraController hoverController;

    [Header("Camera Priority")]
    [SerializeField] private int playerPriority = 10;
    [SerializeField] private int hoverPriority = 20;

    private PlayerMovement localPlayerMovement;
    private bool isHoverMode;
    private bool gameplayStarted;

    private void Start()
    {
        // Hover controls are unavailable until the local player spawns.
        gameplayStarted = false;
        isHoverMode = false;

        playerCamera.Priority = playerPriority;
        hoverCamera.Priority = 0;

        if (hoverController != null)
            hoverController.DisableHoverControl();
    }

    private void Update()
    {
        // Do not allow camera switching in the name-entry/lobby screen.
        if (!gameplayStarted)
            return;

        if (Input.GetKeyDown(KeyCode.H))
            SetHoverMode();

        if (Input.GetKeyDown(KeyCode.P))
            SetPlayerMode();
    }

    public void SetPlayerMode()
    {
        isHoverMode = false;

        playerCamera.Priority = playerPriority;
        hoverCamera.Priority = 0;

        if (hoverController != null)
            hoverController.DisableHoverControl();

        if (localPlayerMovement != null)
            localPlayerMovement.enabled = true;

        Debug.Log("PLAYER MODE ACTIVATED");
    }

    public void SetHoverMode()
    {
        if (!gameplayStarted)
            return;

        isHoverMode = true;

        playerCamera.Priority = 0;
        hoverCamera.Priority = hoverPriority;

        if (localPlayerMovement != null)
            localPlayerMovement.enabled = false;

        if (hoverController != null)
            hoverController.EnableHoverControl();

        Debug.Log("HOVER MODE ACTIVATED");
    }

    public void RegisterPlayer(PlayerMovement player)
    {
        if (!player.IsOwner)
            return;

        localPlayerMovement = player;
        gameplayStarted = true;

        if (isHoverMode)
            localPlayerMovement.enabled = false;
        else
            localPlayerMovement.enabled = true;

        Debug.Log("LOCAL PLAYER REGISTERED - CAMERA CONTROLS ENABLED");
    }
}