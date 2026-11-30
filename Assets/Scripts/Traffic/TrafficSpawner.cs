using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public class TrafficSpawner : NetworkBehaviour
{
    [SerializeField] private NetworkObject[] carPrefabs;
    [SerializeField] private Transform[] route;
    [SerializeField] private int carCount = 10;
    [SerializeField] private bool enforceMaxLimit = false;
    [SerializeField] private int maxCarCount = 10000;

    private readonly List<NetworkObject> spawnedCars = new List<NetworkObject>();
    private int spawnCursor = 0;

    public NetworkVariable<int> SyncedCarCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public event Action<int> OnCarCountChanged;

    public override void OnNetworkSpawn()
    {
        SyncedCarCount.OnValueChanged += HandleCountChanged;

        if (IsServer)
        {
            SetCarCount(carCount);
        }
        else
        {
            OnCarCountChanged?.Invoke(SyncedCarCount.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        SyncedCarCount.OnValueChanged -= HandleCountChanged;
    }

    private void HandleCountChanged(int previousValue, int newValue)
    {
        OnCarCountChanged?.Invoke(newValue);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetCarCountRpc(int targetCount)
    {
        SetCarCount(targetCount);
    }

    public void SetCarCount(int targetCount)
    {
        if (!IsServer) return;

        targetCount = enforceMaxLimit ? Mathf.Clamp(targetCount, 0, maxCarCount) : Mathf.Max(0, targetCount);
        spawnedCars.RemoveAll(c => c == null || !c.IsSpawned);

        while (spawnedCars.Count > targetCount)
        {
            int lastIndex = spawnedCars.Count - 1;
            NetworkObject carToRemove = spawnedCars[lastIndex];
            spawnedCars.RemoveAt(lastIndex);

            if (carToRemove != null && carToRemove.IsSpawned)
                carToRemove.Despawn(true);
        }

        int needed = targetCount - spawnedCars.Count;
        for (int i = 0; i < needed; i++)
        {
            SpawnSingleCar();
        }

        carCount = spawnedCars.Count;
        SyncedCarCount.Value = spawnedCars.Count;
        OnCarCountChanged?.Invoke(SyncedCarCount.Value);
    }

    private void SpawnSingleCar()
    {
        if (route == null || route.Length == 0 || carPrefabs == null || carPrefabs.Length == 0)
            return;

        int start = spawnCursor % route.Length;
        NetworkObject prefab = carPrefabs[spawnCursor % carPrefabs.Length];
        spawnCursor++;

        if (prefab == null || route[start] == null)
            return;

        Vector3 spawnPos = route[start].position;

        NavMeshAgent prefabAgent = prefab.GetComponent<NavMeshAgent>();
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            areaMask = NavMesh.AllAreas,
            agentTypeID = prefabAgent != null ? prefabAgent.agentTypeID : 0
        };

        if (!NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 25f, filter))
        {
            Debug.LogWarning($"TrafficSpawner: Waypoint {route[start].name} is not near the Car NavMesh.");
            return;
        }

        NetworkObject car = Instantiate(prefab, hit.position, Quaternion.identity);

        NpcCar npc = car.GetComponent<NpcCar>();
        if (npc != null)
        {
            npc.route = route;
            npc.target = (start + 1) % route.Length;
        }

        car.Spawn();
        spawnedCars.Add(car);
    }
}