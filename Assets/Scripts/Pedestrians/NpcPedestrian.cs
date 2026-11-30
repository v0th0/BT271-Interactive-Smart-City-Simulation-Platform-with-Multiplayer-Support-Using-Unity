using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;

[RequireComponent(typeof(NavMeshAgent))]
public class NpcPedestrian : NetworkBehaviour
{
    [SerializeField] float walkSpeed = 1.4f;
    [SerializeField] float arriveDistance = 0.6f;
    [SerializeField] Vector2 waitTime = new Vector2(0f, 3f);
    [SerializeField] Animator animator; // optional

    NavMeshAgent agent;
    Vector3 lastPos;
    float waitUntil = -1f;

    void Awake() { agent = GetComponent<NavMeshAgent>(); }

    public override void OnNetworkSpawn()
    {
        // Only the server runs the agent. Clients get positions via NetworkTransform.
        agent.enabled = IsServer;

        if (IsServer)
        {
            agent.speed = walkSpeed;
            PickDestination();
        }
        lastPos = transform.position;
    }

    void Update()
    {
        if (IsServer && agent.enabled && agent.isOnNavMesh && !agent.pathPending
            && agent.remainingDistance <= arriveDistance)
        {
            if (waitUntil < 0f) waitUntil = Time.time + Random.Range(waitTime.x, waitTime.y);
            if (Time.time >= waitUntil) { waitUntil = -1f; PickDestination(); }
        }

        // Animation runs on every machine, driven by observed movement
        if (animator != null)
        {
            float speed = (transform.position - lastPos).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            animator.speed = speed > 0.1f ? 1f : 0f;
        }
        lastPos = transform.position;
    }

    void PickDestination()
    {
        var path = new NavMeshPath();
        for (int i = 0; i < 10; i++)
        {
            if (!NavMeshRandom.TryGetPoint(out Vector3 p)) return;

            // Only accept destinations that are really reachable (the footpath
            // may be split into separate islands)
            if (agent.CalculatePath(p, path) && path.status == NavMeshPathStatus.PathComplete)
            {
                agent.SetPath(path);
                return;
            }
        }
    }
}