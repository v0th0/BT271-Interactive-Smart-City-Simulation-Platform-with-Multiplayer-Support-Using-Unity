using UnityEngine;
using Unity.Netcode;

public class TrafficSignal : NetworkBehaviour
{
    [SerializeField] float greenTime = 8f, yellowTime = 2f, redTime = 8f;
    [SerializeField] Renderer lamp; // optional: tinted to show the state

    NetworkVariable<int> state = new NetworkVariable<int>(0); // 0 green, 1 yellow, 2 red
    float timer;

    public bool IsGreen => state.Value == 0;

    public override void OnNetworkSpawn()
    {
        state.OnValueChanged += (_, __) => Refresh();
        Refresh();
    }

    void Update()
    {
        if (!IsServer) return;
        timer += Time.deltaTime;
        float limit = state.Value == 0 ? greenTime : state.Value == 1 ? yellowTime : redTime;
        if (timer >= limit) { timer = 0; state.Value = (state.Value + 1) % 3; }
    }

    void Refresh()
    {
        if (lamp == null) return;
        lamp.material.color = state.Value == 0 ? Color.green : state.Value == 1 ? Color.yellow : Color.red;
    }
}