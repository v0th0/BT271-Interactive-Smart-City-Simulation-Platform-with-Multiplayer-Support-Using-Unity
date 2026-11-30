using UnityEngine;
using UnityEngine.AI;

public static class NavMeshRandom
{
    static NavMeshTriangulation tri;
    static bool ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState() { ready = false; }

    // Uniformly random point on the baked NavMesh
    public static bool TryGetPoint(out Vector3 point)
    {
        if (!ready) { tri = NavMesh.CalculateTriangulation(); ready = true; }

        point = default;
        if (tri.indices == null || tri.indices.Length < 3) return false;

        int t = Random.Range(0, tri.indices.Length / 3) * 3;
        Vector3 a = tri.vertices[tri.indices[t]];
        Vector3 b = tri.vertices[tri.indices[t + 1]];
        Vector3 c = tri.vertices[tri.indices[t + 2]];

        float r1 = Mathf.Sqrt(Random.value);
        float r2 = Random.value;
        point = (1 - r1) * a + r1 * (1 - r2) * b + r1 * r2 * c;
        return true;
    }
}