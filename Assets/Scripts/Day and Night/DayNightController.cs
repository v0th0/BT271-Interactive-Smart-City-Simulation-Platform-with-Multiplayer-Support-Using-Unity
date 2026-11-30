using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class DayNightController : NetworkBehaviour
{
    [Header("Scene References")]
    [SerializeField] private Light sunLight;
    [SerializeField] private Slider timeSlider;
    [SerializeField] private TMP_Text timeText;

    [Header("Procedural Skybox 2.0 Lite Materials")]
    [SerializeField] private Material daySkybox;
    [SerializeField] private Material eveningSkybox;
    [SerializeField] private Material nightSkybox;

    [Header("Time Settings")]
    [Range(0f, 24f)]
    [SerializeField] private float timeOfDay = 12f;
    [SerializeField] private bool autoAdvanceTime = true;
    [SerializeField] private float dayDurationInSeconds = 240f;

    [Header("Sun Intensity")]
    [SerializeField] private float maxSunIntensity = 1.5f;
    [SerializeField] private float minSunIntensity = 0.05f;

    public NetworkVariable<float> SyncedTime = new NetworkVariable<float>(
        12f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<float> SyncedSpeedMultiplier = new NetworkVariable<float>(
        1f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public event Action<float> OnSpeedChanged;

    private Material runtimeSkybox;
    private bool isUpdatingSlider;
    private float nextGiUpdateTime;

    private void Start()
    {
        if (daySkybox != null)
        {
            runtimeSkybox = new Material(daySkybox);
            RenderSettings.skybox = runtimeSkybox;
        }

        if (timeSlider != null)
        {
            timeSlider.minValue = 0f;
            timeSlider.maxValue = 24f;
            SetSliderValueSilently(timeOfDay);
            timeSlider.onValueChanged.AddListener(OnSliderChanged);
        }

        ApplyTime(timeOfDay, forceGiUpdate: true);
    }

    public override void OnNetworkSpawn()
    {
        SyncedTime.OnValueChanged += HandleSyncedTimeChanged;
        SyncedSpeedMultiplier.OnValueChanged += HandleSpeedChanged;

        if (IsServer)
        {
            SyncedTime.Value = timeOfDay;
            SyncedSpeedMultiplier.Value = autoAdvanceTime ? 1f : 0f;
        }
        else
        {
            timeOfDay = SyncedTime.Value;
        }

        if (timeSlider != null)
        {
            timeSlider.interactable = true;
            SetSliderValueSilently(SyncedTime.Value);
        }

        ApplyTime(SyncedTime.Value, forceGiUpdate: true);
        OnSpeedChanged?.Invoke(SyncedSpeedMultiplier.Value);
    }

    public override void OnNetworkDespawn()
    {
        SyncedTime.OnValueChanged -= HandleSyncedTimeChanged;
        SyncedSpeedMultiplier.OnValueChanged -= HandleSpeedChanged;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (timeSlider != null)
            timeSlider.onValueChanged.RemoveListener(OnSliderChanged);

        if (runtimeSkybox != null)
            Destroy(runtimeSkybox);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetTimeSpeedRpc(float multiplier)
    {
        SetTimeSpeed(multiplier);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetTimeRpc(float hour)
    {
        if (!IsServer) return;
        timeOfDay = Mathf.Clamp(hour, 0f, 24f);
        SyncedTime.Value = timeOfDay;
    }

    public void SetTimeSpeed(float multiplier)
    {
        if (!IsServer) return;

        multiplier = Mathf.Clamp(multiplier, 0f, 10f);
        autoAdvanceTime = multiplier > 0f;
        SyncedSpeedMultiplier.Value = multiplier;
        OnSpeedChanged?.Invoke(multiplier);
        UpdateTimeText(timeOfDay);
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer || !autoAdvanceTime || dayDurationInSeconds <= 0f)
            return;

        float speed = SyncedSpeedMultiplier.Value;
        if (speed <= 0f) return;

        timeOfDay += (24f / dayDurationInSeconds) * speed * Time.deltaTime;
        if (timeOfDay >= 24f)
            timeOfDay -= 24f;

        SyncedTime.Value = timeOfDay;
    }

    private void OnSliderChanged(float value)
    {
        if (isUpdatingSlider) return;

        if (IsSpawned)
        {
            if (IsServer)
            {
                timeOfDay = value;
                SyncedTime.Value = timeOfDay;
            }
            else
            {
                RequestSetTimeRpc(value);
            }
        }
        else
        {
            timeOfDay = value;
            ApplyTime(timeOfDay, forceGiUpdate: true);
        }
    }

    private void HandleSyncedTimeChanged(float previousValue, float newValue)
    {
        timeOfDay = newValue;
        SetSliderValueSilently(newValue);
        ApplyTime(newValue, forceGiUpdate: false);
    }

    private void HandleSpeedChanged(float previousValue, float newValue)
    {
        OnSpeedChanged?.Invoke(newValue);
        UpdateTimeText(timeOfDay);
    }

    private void SetSliderValueSilently(float value)
    {
        if (timeSlider == null) return;
        isUpdatingSlider = true;
        timeSlider.value = value;
        isUpdatingSlider = false;
    }

    private void ApplyTime(float hour, bool forceGiUpdate)
    {
        UpdateSun(hour);
        UpdateSkybox(hour, forceGiUpdate);
        UpdateTimeText(hour);
    }

    private void UpdateSun(float hour)
    {
        if (sunLight == null) return;

        float sunAngle = (hour / 24f) * 360f - 90f;
        sunLight.transform.rotation = Quaternion.Euler(sunAngle, 170f, 0f);

        float sunHeight = Mathf.Sin((hour / 24f) * Mathf.PI * 2f - Mathf.PI / 2f);
        float dayFactor = Mathf.Clamp01((sunHeight + 0.15f) / 1.15f);
        sunLight.intensity = Mathf.Lerp(minSunIntensity, maxSunIntensity, dayFactor);
    }

    private void UpdateSkybox(float hour, bool forceGiUpdate)
    {
        if (runtimeSkybox == null || daySkybox == null || eveningSkybox == null || nightSkybox == null)
            return;

        if (hour >= 5f && hour < 7f)
            runtimeSkybox.Lerp(nightSkybox, eveningSkybox, Mathf.InverseLerp(5f, 7f, hour));
        else if (hour >= 7f && hour < 9f)
            runtimeSkybox.Lerp(eveningSkybox, daySkybox, Mathf.InverseLerp(7f, 9f, hour));
        else if (hour >= 9f && hour < 17f)
            runtimeSkybox.CopyPropertiesFromMaterial(daySkybox);
        else if (hour >= 17f && hour < 19f)
            runtimeSkybox.Lerp(daySkybox, eveningSkybox, Mathf.InverseLerp(17f, 19f, hour));
        else if (hour >= 19f && hour < 21f)
            runtimeSkybox.Lerp(eveningSkybox, nightSkybox, Mathf.InverseLerp(19f, 21f, hour));
        else
            runtimeSkybox.CopyPropertiesFromMaterial(nightSkybox);

        if (forceGiUpdate || Time.unscaledTime >= nextGiUpdateTime)
        {
            DynamicGI.UpdateEnvironment();
            nextGiUpdateTime = Time.unscaledTime + 0.25f;
        }
    }

    private void UpdateTimeText(float hour)
    {
        if (timeText == null) return;

        int totalMinutes = Mathf.FloorToInt(hour * 60f) % (24 * 60);
        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;
        string phase = GetTimePhase(hour);
        float speed = IsSpawned ? SyncedSpeedMultiplier.Value : (autoAdvanceTime ? 1f : 0f);

        timeText.text = $"Sim Time: {hours:00}:{minutes:00} | {phase} ({speed:0.#}x)";
    }

    private string GetTimePhase(float hour)
    {
        if (hour >= 5f && hour < 7f) return "Dawn";
        if (hour >= 7f && hour < 12f) return "Morning";
        if (hour >= 12f && hour < 17f) return "Afternoon";
        if (hour >= 17f && hour < 19f) return "Sunset";
        if (hour >= 19f && hour < 21f) return "Dusk";
        return "Night";
    }
}