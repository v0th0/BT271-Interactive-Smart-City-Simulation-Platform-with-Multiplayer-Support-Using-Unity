using UnityEngine;
using Unity.Netcode;

public class NpcCar : NetworkBehaviour
{
    [HideInInspector] public Transform[] route;
    [HideInInspector] public int target;
    public float speed = 6f, turnSpeed = 5f, reachDistance = 1.5f, stopDistance = 4f;

    void Update()
    {
        if (!IsServer || route == null || route.Length == 0) return;

        Transform wp = route[target];
        Vector3 toWp = wp.position - transform.position;
        toWp.y = 0;

        var node = wp.GetComponent<WaypointNode>();
        if (node != null && node.signal != null && !node.signal.IsGreen && toWp.magnitude < stopDistance)
            return; // wait at the stop line

        if (toWp.magnitude < reachDistance) { target = (target + 1) % route.Length; return; }

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toWp), turnSpeed * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;
    }
}