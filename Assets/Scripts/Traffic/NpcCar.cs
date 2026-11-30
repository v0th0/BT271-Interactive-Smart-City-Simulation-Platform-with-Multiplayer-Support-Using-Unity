using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

[RequireComponent(typeof(NavMeshAgent))]
public class NpcCar : NetworkBehaviour
{
    [HideInInspector] public Transform[] route;
    [HideInInspector] public int target;

    [Header("Movement & Waypoints")]
    public float speed = 6f;
    public float angularSpeed = 120f;
    public float reachDistance = 2.0f;
    public float stopDistance = 4.5f;

    [Header("Queuing & Obstacle Yielding")]
    public float followCheckDistance = 6.5f;
    public float sensorRadius = 0.7f;
    public float fallbackSensorHeight = 0.8f;
    public LayerMask obstacleLayers = ~0;

    private NavMeshAgent agent;
    private Collider vehicleCollider;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        vehicleCollider = GetComponentInChildren<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer)
        {
            // Clients only follow NetworkTransform; disable NavMeshAgent to prevent conflicts
            if (agent != null) agent.enabled = false;
            return;
        }

        if (agent != null)
        {
            agent.speed = speed;
            agent.angularSpeed = angularSpeed;
            agent.autoBraking = false;

            if (route != null && route.Length > 0)
            {
                target = Mathf.Clamp(target, 0, route.Length - 1);
                agent.SetDestination(route[target].position);
            }
        }
    }

    private void Update()
    {
        if (!IsServer || agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

        if (route == null || route.Length == 0)
            return;

        Transform wp = route[target];
        if (wp == null)
            return;

        // Horizontal (XZ) distance so Base Offset height adjustments don't skew stop checks
        Vector3 toWp = wp.position - transform.position;
        toWp.y = 0f;
        float distToWp = toWp.magnitude;

        // 1. Stop before the stop-line waypoint on yellow/red (only if still approaching it)
        bool blockedBySignal = false;
        var node = wp.GetComponent<WaypointNode>();
        if (node != null && node.signal != null && !node.signal.IsGreen)
        {
            bool approachingWaypoint = toWp.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, toWp.normalized) > 0f;
            if (approachingWaypoint && distToWp < stopDistance)
            {
                blockedBySignal = true;
            }
        }

        // 2. Queue behind cars in the same lane or brake for players in the road
        bool blockedByObstacle = IsBlockedAhead();

        if (blockedBySignal || blockedByObstacle)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            return;
        }

        agent.isStopped = false;

        // 3. Move to the next waypoint once reached
        if ((!agent.pathPending && agent.hasPath && agent.remainingDistance <= reachDistance) || distToWp <= reachDistance)
        {
            target = (target + 1) % route.Length;
            agent.SetDestination(route[target].position);
        }
    }

    private bool IsBlockedAhead()
    {
        Vector3 origin = GetSensorOrigin();
        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            sensorRadius,
            transform.forward,
            followCheckDistance,
            obstacleLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTransform = hits[i].transform;
            if (hitTransform.IsChildOf(transform))
                continue;

            NpcCar otherCar = hitTransform.GetComponentInParent<NpcCar>();
            if (otherCar != null && otherCar != this)
            {
                // Queue behind cars traveling in the same direction; ignore oncoming traffic
                if (Vector3.Dot(transform.forward, otherCar.transform.forward) > 0.25f)
                    return true;
            }
            else if (hitTransform.CompareTag("Player") || hitTransform.GetComponentInParent<CharacterController>() != null)
            {
                return true;
            }
        }

        return false;
    }

    private Vector3 GetSensorOrigin()
    {
        // Uses the car's collider center so negative Base Offsets (like the bus) don't cast underground
        if (vehicleCollider != null)
            return vehicleCollider.bounds.center;

        return transform.position + Vector3.up * fallbackSensorHeight;
    }

    private void OnDrawGizmosSelected()
    {
        Collider col = vehicleCollider != null ? vehicleCollider : GetComponentInChildren<Collider>();
        Vector3 origin = col != null ? col.bounds.center : transform.position + Vector3.up * fallbackSensorHeight;

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, origin + transform.forward * followCheckDistance);
        Gizmos.DrawWireSphere(origin + transform.forward * followCheckDistance, sensorRadius);
    }
}