using UnityEngine;
using Unity.Netcode;
using Unity.Collections;
using Unity.Cinemachine;
using TMPro;

public class PlayerNameTag : NetworkBehaviour
{
    [Header("Name Label")]
    [SerializeField] private TextMeshPro nameLabel;

    [SerializeField]
    private Vector3 labelOffset = new Vector3(0f, 2.2f, 0f);

    private NetworkVariable<FixedString32Bytes> playerName =
        new NetworkVariable<FixedString32Bytes>(
            "Player",
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );

    private Camera viewCamera;

    public override void OnNetworkSpawn()
    {
        if (IsOwner)
            playerName.Value = NetworkUIButtons.LocalPlayerName;

        UpdateNameLabel(playerName.Value);
        playerName.OnValueChanged += OnPlayerNameChanged;
    }

    private void OnPlayerNameChanged(FixedString32Bytes oldName, FixedString32Bytes newName)
    {
        UpdateNameLabel(newName);
    }

    private void UpdateNameLabel(FixedString32Bytes newName)
    {
        if (nameLabel != null)
            nameLabel.text = newName.ToString();
    }

    private void LateUpdate()
    {
        if (nameLabel == null)
            return;

        if (viewCamera == null)
        {
            CinemachineBrain brain = FindFirstObjectByType<CinemachineBrain>();
            viewCamera = brain != null ? brain.OutputCamera : Camera.main;

            if (viewCamera == null)
                return;
        }

        nameLabel.transform.position = transform.position + labelOffset;
        nameLabel.transform.rotation = viewCamera.transform.rotation;
    }

    public override void OnNetworkDespawn()
    {
        playerName.OnValueChanged -= OnPlayerNameChanged;
    }
}