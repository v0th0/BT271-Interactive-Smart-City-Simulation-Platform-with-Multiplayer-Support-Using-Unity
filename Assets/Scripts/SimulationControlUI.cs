using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class SimulationControlUI : MonoBehaviour
{
    [Header("Simulation Managers")]
    [SerializeField] private TrafficSpawner trafficSpawner;
    [SerializeField] private PedestrianSpawner pedestrianSpawner;
    [SerializeField] private DayNightController dayNightController;

    [Header("Role Indicator")]
    [SerializeField] private TMP_Text roleStatusText;

    [Header("Car Count UI")]
    [SerializeField] private TMP_Text carCountLabel;
    [SerializeField] private TMP_InputField carCountInput;
    [SerializeField] private Button applyCarsButton;

    [Header("People Count UI")]
    [SerializeField] private TMP_Text peopleCountLabel;
    [SerializeField] private TMP_InputField peopleCountInput;
    [SerializeField] private Button applyPeopleButton;

    [Header("Day/Night Speed UI")]
    [SerializeField] private Button speed1xButton;
    [SerializeField] private Button speed2xButton;
    [SerializeField] private Button speed5xButton;
    [SerializeField] private Button speed10xButton;
    [SerializeField] private Color activeSpeedColor = new Color(0.2f, 0.7f, 1f, 1f);
    [SerializeField] private Color normalSpeedColor = Color.white;

    private bool lastConnectedState;
    private bool lastServerState;
    private bool initializedRole;

    private void OnEnable()
    {
        if (applyCarsButton != null) applyCarsButton.onClick.AddListener(OnApplyCarsClicked);
        if (applyPeopleButton != null) applyPeopleButton.onClick.AddListener(OnApplyPeopleClicked);

        if (speed1xButton != null) speed1xButton.onClick.AddListener(() => OnSpeedClicked(1f));
        if (speed2xButton != null) speed2xButton.onClick.AddListener(() => OnSpeedClicked(2f));
        if (speed5xButton != null) speed5xButton.onClick.AddListener(() => OnSpeedClicked(5f));
        if (speed10xButton != null) speed10xButton.onClick.AddListener(() => OnSpeedClicked(10f));

        if (trafficSpawner != null) trafficSpawner.OnCarCountChanged += UpdateCarUI;
        if (pedestrianSpawner != null) pedestrianSpawner.OnPedestrianCountChanged += UpdatePeopleUI;
        if (dayNightController != null) dayNightController.OnSpeedChanged += UpdateSpeedHighlight;

        RefreshAll();
    }

    private void OnDisable()
    {
        if (applyCarsButton != null) applyCarsButton.onClick.RemoveListener(OnApplyCarsClicked);
        if (applyPeopleButton != null) applyPeopleButton.onClick.RemoveListener(OnApplyPeopleClicked);

        if (speed1xButton != null) speed1xButton.onClick.RemoveAllListeners();
        if (speed2xButton != null) speed2xButton.onClick.RemoveAllListeners();
        if (speed5xButton != null) speed5xButton.onClick.RemoveAllListeners();
        if (speed10xButton != null) speed10xButton.onClick.RemoveAllListeners();

        if (trafficSpawner != null) trafficSpawner.OnCarCountChanged -= UpdateCarUI;
        if (pedestrianSpawner != null) pedestrianSpawner.OnPedestrianCountChanged -= UpdatePeopleUI;
        if (dayNightController != null) dayNightController.OnSpeedChanged -= UpdateSpeedHighlight;
    }

    private void Update()
    {
        bool isConnected = IsConnected();
        bool isServer = isConnected && NetworkManager.Singleton.IsServer;

        if (!initializedRole || isConnected != lastConnectedState || isServer != lastServerState)
        {
            initializedRole = true;
            lastConnectedState = isConnected;
            lastServerState = isServer;
            ApplyRolePermissions(isConnected, isServer);
            RefreshAll();
        }
    }

    private bool IsConnected()
    {
        return NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
    }

    private void ApplyRolePermissions(bool canEdit, bool isServer)
    {
        if (carCountInput != null) carCountInput.interactable = canEdit;
        if (applyCarsButton != null) applyCarsButton.interactable = canEdit;

        if (peopleCountInput != null) peopleCountInput.interactable = canEdit;
        if (applyPeopleButton != null) applyPeopleButton.interactable = canEdit;

        if (speed1xButton != null) speed1xButton.interactable = canEdit;
        if (speed2xButton != null) speed2xButton.interactable = canEdit;
        if (speed5xButton != null) speed5xButton.interactable = canEdit;
        if (speed10xButton != null) speed10xButton.interactable = canEdit;

        if (roleStatusText != null)
        {
            if (!canEdit)
                roleStatusText.text = "Offline";
            else
                roleStatusText.text = isServer ? "HOST CONTROLS" : "CLIENT CONTROLS";
        }
    }

    private void RefreshAll()
    {
        if (trafficSpawner != null && trafficSpawner.IsSpawned)
            UpdateCarUI(trafficSpawner.SyncedCarCount.Value);

        if (pedestrianSpawner != null && pedestrianSpawner.IsSpawned)
            UpdatePeopleUI(pedestrianSpawner.SyncedPedestrianCount.Value);

        if (dayNightController != null && dayNightController.IsSpawned)
            UpdateSpeedHighlight(dayNightController.SyncedSpeedMultiplier.Value);
    }

    private void OnApplyCarsClicked()
    {
        if (!IsConnected() || trafficSpawner == null || !trafficSpawner.IsSpawned || carCountInput == null)
            return;

        if (int.TryParse(carCountInput.text, out int target))
        {
            trafficSpawner.RequestSetCarCountRpc(target);
        }
    }

    private void OnApplyPeopleClicked()
    {
        if (!IsConnected() || pedestrianSpawner == null || !pedestrianSpawner.IsSpawned || peopleCountInput == null)
            return;

        if (int.TryParse(peopleCountInput.text, out int target))
        {
            pedestrianSpawner.RequestSetPedestrianCountRpc(target);
        }
    }

    private void OnSpeedClicked(float multiplier)
    {
        if (!IsConnected() || dayNightController == null || !dayNightController.IsSpawned)
            return;

        dayNightController.RequestSetTimeSpeedRpc(multiplier);
    }

    private void UpdateCarUI(int count)
    {
        if (carCountLabel != null)
            carCountLabel.text = $"Cars: {count}";

        if (carCountInput != null && !carCountInput.isFocused)
            carCountInput.text = count.ToString();
    }

    private void UpdatePeopleUI(int count)
    {
        if (peopleCountLabel != null)
            peopleCountLabel.text = $"People: {count}";

        if (peopleCountInput != null && !peopleCountInput.isFocused)
            peopleCountInput.text = count.ToString();
    }

    private void UpdateSpeedHighlight(float speed)
    {
        SetButtonColor(speed1xButton, Mathf.Approximately(speed, 1f));
        SetButtonColor(speed2xButton, Mathf.Approximately(speed, 2f));
        SetButtonColor(speed5xButton, Mathf.Approximately(speed, 5f));
        SetButtonColor(speed10xButton, Mathf.Approximately(speed, 10f));
    }

    private void SetButtonColor(Button btn, bool active)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        if (img != null)
            img.color = active ? activeSpeedColor : normalSpeedColor;
    }
}