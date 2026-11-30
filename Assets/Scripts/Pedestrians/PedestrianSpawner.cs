using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

public class PedestrianSpawner : NetworkBehaviour
{
    [SerializeField] private NetworkObject[] pedestrianPrefabs;
    [SerializeField] private int count = 10;
    [SerializeField] private bool enforceMaxLimit = false;
    [SerializeField] private int maxPedestrianCount = 10000;

    private const int MaxAttemptsPerPedestrian = 30;
    private readonly List<NetworkObject> spawnedPedestrians = new List<NetworkObject>();

    public NetworkVariable<int> SyncedPedestrianCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public event Action<int> OnPedestrianCountChanged;

    public override void OnNetworkSpawn()
    {
        SyncedPedestrianCount.OnValueChanged += HandleCountChanged;

        if (IsServer)
        {
            SetPedestrianCount(count);
        }
        else
        {
            OnPedestrianCountChanged?.Invoke(SyncedPedestrianCount.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        SyncedPedestrianCount.OnValueChanged -= HandleCountChanged;
    }

    private void HandleCountChanged(int previousValue, int newValue)
    {
        OnPedestrianCountChanged?.Invoke(newValue);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestSetPedestrianCountRpc(int targetCount)
    {
        SetPedestrianCount(targetCount);
    }

    public void SetPedestrianCount(int targetCount)
    {
        if (!IsServer) return;

        targetCount = enforceMaxLimit ? Mathf.Clamp(targetCount, 0, maxPedestrianCount) : Mathf.Max(0, targetCount);
        spawnedPedestrians.RemoveAll(p => p == null || !p.IsSpawned);

        while (spawnedPedestrians.Count > targetCount)
        {
            int lastIndex = spawnedPedestrians.Count - 1;
            NetworkObject pedToRemove = spawnedPedestrians[lastIndex];
            spawnedPedestrians.RemoveAt(lastIndex);

            if (pedToRemove != null && pedToRemove.IsSpawned)
                pedToRemove.Despawn(true);
        }

        int needed = targetCount - spawnedPedestrians.Count;
        for (int i = 0; i < needed; i++)
        {
            SpawnSinglePedestrian();
        }

        count = spawnedPedestrians.Count;
        SyncedPedestrianCount.Value = spawnedPedestrians.Count;
        OnPedestrianCountChanged?.Invoke(SyncedPedestrianCount.Value);
    }

    private void SpawnSinglePedestrian()
    {
        if (pedestrianPrefabs == null || pedestrianPrefabs.Length == 0)
            return;

        NetworkObject prefab = pedestrianPrefabs[UnityEngine.Random.Range(0, pedestrianPrefabs.Length)];
        if (prefab == null) return;

        NavMeshAgent prefabAgent = prefab.GetComponent<NavMeshAgent>();
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            areaMask = NavMesh.AllAreas,
            agentTypeID = prefabAgent != null ? prefabAgent.agentTypeID : 0
        };

        if (!TryFindValidSpawnPoint(filter, out Vector3 spawnPos))
        {
            Debug.LogWarning("PedestrianSpawner: Could not find a Humanoid NavMesh point.");
            return;
        }

        NetworkObject npc = Instantiate(prefab, spawnPos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
        npc.Spawn();
        spawnedPedestrians.Add(npc);
    }

    private bool TryFindValidSpawnPoint(NavMeshQueryFilter filter, out Vector3 result)
    {
        for (int attempt = 0; attempt < MaxAttemptsPerPedestrian; attempt++)
        {
            if (!NavMeshRandom.TryGetPoint(out Vector3 candidate))
                break;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 5f, filter))
            {
                result = hit.position;
                return true;
            }
        }

        result = Vector3.zero;
        return false;
    }
}