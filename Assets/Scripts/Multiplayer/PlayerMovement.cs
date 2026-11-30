using UnityEngine;
using Unity.Netcode;
using Unity.Cinemachine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerMovement : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Player Height")]
    [SerializeField] private float playerHeight = 2f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float minPitch = -60f;
    [SerializeField] private float maxPitch = 60f;

    [Header("Spawn")]
    [SerializeField] private float spawnSpacing = 3f;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float spawnRayHeight = 100f;
    [SerializeField] private float spawnRayDistance = 200f;
    [SerializeField] private float groundClearance = 0.03f;

    private static readonly Color[] PlayerColors =
    {
        Color.red,
        Color.green,
        Color.blue,
        Color.yellow,
        Color.cyan,
        Color.magenta,
        new Color(1f, 0.5f, 0f)
    };

    private NetworkVariable<Color> playerColor =
        new NetworkVariable<Color>(
            Color.white,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Renderer rend;
    private Rigidbody rb;
    private Animator animator;

    private Camera playerCam;
    private float yaw;
    private float pitch;
    private bool cursorLocked;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            int colorIndex =
                (int)(OwnerClientId % (ulong)PlayerColors.Length);

            playerColor.Value = PlayerColors[colorIndex];

            Vector3 spawnPosition = GetSpawnPosition(OwnerClientId);

            rb.position = spawnPosition;
            transform.position = spawnPosition;
        }

        ApplyColor(playerColor.Value);
        playerColor.OnValueChanged += OnPlayerColorChanged;

        SetupCamera();
    }

    private Vector3 GetSpawnPosition(ulong clientId)
    {
        float offsetX = clientId * spawnSpacing;

        Vector3 rayOrigin = new Vector3(
            offsetX,
            spawnRayHeight,
            0f
        );

        if (Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            spawnRayDistance,
            groundLayer,
            QueryTriggerInteraction.Ignore))
        {
            float halfHeight = playerHeight * 0.5f;

            float targetY =
                hit.point.y + halfHeight + groundClearance;

            Debug.Log(
                $"SPAWN RAY HIT | Client: {clientId} | " +
                $"Ground: {hit.collider.name} | " +
                $"Ground Y: {hit.point.y:F3} | " +
                $"Spawn Y: {targetY:F3}"
            );

            return new Vector3(
                offsetX,
                targetY,
                0f
            );
        }

        Debug.LogWarning(
            $"No Ground detected for Client {clientId} at X={offsetX}, Z=0. " +
            "Check the Ground layer, colliders, and spawn coordinates."
        );

        return new Vector3(offsetX, 2f, 0f);
    }

    private void ApplyColor(Color color)
    {
        if (rend != null)
            rend.material.color = color;
    }

    private void OnPlayerColorChanged(Color oldColor, Color newColor)
    {
        ApplyColor(newColor);
    }

    private void SetupCamera()
    {
        Camera playerCamera = GetComponentInChildren<Camera>(true);

        if (playerCamera == null)
        {
            Debug.LogWarning("PlayerCamera was not found.");
            return;
        }

        if (!IsOwner)
        {
            playerCamera.gameObject.SetActive(false);
            return;
        }

        // Keep PlayerCamera active as the Cinemachine tracking target.
        // Disable its actual rendering.
        playerCamera.gameObject.SetActive(true);
        playerCamera.enabled = false;

        AudioListener listener =
            playerCamera.GetComponent<AudioListener>();

        if (listener != null)
            listener.enabled = false;

        CinemachineBrain strayBrain =
            playerCamera.GetComponent<CinemachineBrain>();

        if (strayBrain != null)
            strayBrain.enabled = false;

        playerCam = playerCamera;

        // Smooth Rigidbody movement for camera tracking.
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Assign the local PlayerCamera to PlayerCMCamera.
        GameObject playerCMObject =
            GameObject.Find("PlayerCMCamera");

        if (playerCMObject != null)
        {
            CinemachineCamera playerCMCamera =
                playerCMObject.GetComponent<CinemachineCamera>();

            if (playerCMCamera != null)
            {
                playerCMCamera.Target.TrackingTarget =
                    playerCamera.transform;

                Debug.Log(
                    "PlayerCMCamera assigned to local PlayerCamera."
                );
            }
            else
            {
                Debug.LogWarning(
                    "CinemachineCamera component not found on PlayerCMCamera."
                );
            }
        }
        else
        {
            Debug.LogWarning(
                "PlayerCMCamera GameObject was not found."
            );
        }

        yaw = transform.eulerAngles.y;

        pitch = playerCam.transform.localEulerAngles.x;

        if (pitch > 180f)
            pitch -= 360f;

        SetCursorLocked(true);

        // Disable other MainCamera-tagged cameras,
        // but never disable a Cinemachine Brain camera.
        Camera[] cameras = FindObjectsByType<Camera>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (Camera cam in cameras)
        {
            if (cam == playerCamera)
                continue;

            if (cam.GetComponent<CinemachineBrain>() != null)
                continue;

            if (cam.CompareTag("MainCamera"))
                cam.gameObject.SetActive(false);
        }

        foreach (Camera cam in cameras)
        {
            Debug.Log(
                $"CAMERA | {cam.name} | " +
                $"active={cam.gameObject.activeInHierarchy} | " +
                $"enabled={cam.enabled} | " +
                $"tag={cam.tag} | " +
                $"brain={(cam.GetComponent<CinemachineBrain>() != null)}"
            );
        }

        // Register local player with CameraModeManager (H / P switching).
        CameraModeManager cameraManager =
            FindFirstObjectByType<CameraModeManager>();

        if (cameraManager != null)
        {
            cameraManager.RegisterPlayer(this);
        }
        else
        {
            Debug.LogWarning("CameraModeManager was not found.");
        }
    }

    private void Update()
    {
        if (!IsOwner || rb == null)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
            SetCursorLocked(!cursorLocked);

        if (cursorLocked)
            HandleMouseLook();

        float moveX = Input.GetAxis("Horizontal");
        float moveZ = Input.GetAxis("Vertical");

        Vector3 movement =
            (transform.right * moveX +
             transform.forward * moveZ).normalized;

        // Walking animation control
        if (animator != null)
        {
            bool isMoving =
                Mathf.Abs(moveX) > 0.01f ||
                Mathf.Abs(moveZ) > 0.01f;

            animator.speed = isMoving ? 1f : 0f;
        }

        rb.MovePosition(
            rb.position +
            movement * moveSpeed * Time.deltaTime
        );
    }

    private void HandleMouseLook()
    {
        float mouseX =
            Input.GetAxis("Mouse X") * mouseSensitivity;

        float mouseY =
            Input.GetAxis("Mouse Y") * mouseSensitivity;

        yaw += mouseX;

        rb.rotation = Quaternion.Euler(
            0f,
            yaw,
            0f
        );

        pitch = Mathf.Clamp(
            pitch - mouseY,
            minPitch,
            maxPitch
        );

        if (playerCam != null)
        {
            playerCam.transform.localRotation =
                Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void SetCursorLocked(bool locked)
    {
        cursorLocked = locked;

        Cursor.lockState = locked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !locked;
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
            SetCursorLocked(false);

        playerColor.OnValueChanged -= OnPlayerColorChanged;
    }
}