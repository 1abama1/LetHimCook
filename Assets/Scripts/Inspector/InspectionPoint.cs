using UnityEngine;
using UnityEngine.AI;

public enum InspectionCategory
{
    Station,
    Counter,
    Waste,
    Trash,
    ServiceWindow,
    Cupboard,
    Freezer
}

public sealed class InspectionPoint : MonoBehaviour
{
    private static readonly Vector3[] RingOffsets =
    {
        new(0f, 0f, -1f),
        new(0f, 0f, 1f),
        new(-1f, 0f, 0f),
        new(1f, 0f, 0f),
        new(-0.707f, 0f, -0.707f),
        new(0.707f, 0f, -0.707f),
        new(-0.707f, 0f, 0.707f),
        new(0.707f, 0f, 0.707f)
    };

    public string label;
    public InspectionCategory category;
    public Transform standPoint;
    public Transform lookTarget;
    public Component subject;

    public Vector3 LookPosition => lookTarget != null ? lookTarget.position : transform.position;
    public string PointKey => $"{category}:{label}";

    public static InspectionPoint Ensure(Component subject, string label, InspectionCategory category, Transform lookTarget = null)
    {
        if (subject == null) return null;
        if (subject.TryGetComponent<InspectionPoint>(out var existing)) return existing;
        var point = subject.gameObject.AddComponent<InspectionPoint>();
        point.subject = subject;
        point.label = string.IsNullOrEmpty(label) ? subject.name : label;
        point.category = category;
        point.lookTarget = lookTarget != null ? lookTarget : subject.transform;
        return point;
    }

    public bool TryGetAccessibleStandPosition(Vector3 agentPos, float floorY, out Vector3 standPos)
    {
        if (standPoint != null && IsFloorReachable(agentPos, standPoint.position, floorY, out standPos))
            return true;

        Vector3 center = new Vector3(LookPosition.x, floorY, LookPosition.z);
        Vector3 preferred = (agentPos - center);
        preferred.y = 0f;
        if (preferred.sqrMagnitude > 0.01f) preferred.Normalize();

        float bestDist = float.PositiveInfinity;
        standPos = default;
        bool found = false;

        foreach (float radius in new[] { 0.95f, 1.28f, 1.65f })
        {
            if (preferred.sqrMagnitude > 0.01f)
            {
                Vector3 directProbe = center + preferred * radius;
                if (IsFloorReachable(agentPos, directProbe, floorY, out var directHit))
                {
                    float d = (directHit - agentPos).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        standPos = directHit;
                        found = true;
                    }
                }
            }

            foreach (var dir in RingOffsets)
            {
                Vector3 probe = center + dir * radius;
                if (!IsFloorReachable(agentPos, probe, floorY, out var hit)) continue;
                float d = (hit - agentPos).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    standPos = hit;
                    found = true;
                }
            }

            if (found) return true;
        }

        return false;
    }

    private static bool IsFloorReachable(Vector3 fromPos, Vector3 probe, float floorY, out Vector3 result)
    {
        result = default;
        if (!NavMesh.SamplePosition(probe, out var hit, 0.75f, NavMesh.AllAreas)) return false;
        if (Mathf.Abs(hit.position.y - floorY) > 0.35f) return false;
        if (!NavMesh.SamplePosition(fromPos, out var startHit, 1.5f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(startHit.position, hit.position, NavMesh.AllAreas, path)
            || path.status != NavMeshPathStatus.PathComplete)
            return false;
        result = hit.position;
        return true;
    }
}
