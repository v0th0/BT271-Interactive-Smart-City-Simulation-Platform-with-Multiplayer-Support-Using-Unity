using UnityEngine;
using Unity.Netcode;

public class TrafficSpawner : NetworkBehaviour
{
    [SerializeField] NetworkObject carPrefab;
    [SerializeField] Transform[] route;
    [SerializeField] int carCount = 10;

    public override void OnNetworkSpawn()
    {
        if (!IsServer || route.Length == 0) return;
        for (int i = 0; i < carCount; i++)
        {
            int start = (i * route.Length / Mathf.Max(1, carCount)) % route.Length;
            var car = Instantiate(carPrefab, route[start].position, Quaternion.identity);
            var npc = car.GetComponent<NpcCar>();
            npc.route = route;
            npc.target = (start + 1) % route.Length;
            car.Spawn();
        }
    }
}