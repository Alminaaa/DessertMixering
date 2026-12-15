using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared bounded navigation grid. A* samples current solid colliders,
/// so opened/closed gates are reflected on the next search.</summary>
[DisallowMultipleComponent]
public class NavigationGrid2D : MonoBehaviour
{
    public static NavigationGrid2D Instance { get; private set; }

    [Header("World Bounds (world units, centered on this object)")]
    [SerializeField] private Vector2 worldSize = new Vector2(40f, 40f);
    [SerializeField, Min(0.1f)] private float cellSize = 0.25f;
    [SerializeField] private LayerMask obstacleLayers = 1;
    [SerializeField] private bool allowDiagonal = true;
    [SerializeField, Min(100)] private int maxExpandedNodes = 12000;

    private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
    private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);
    private readonly Dictionary<int, bool> walkable = new Dictionary<int, bool>();
    private readonly Dictionary<int, SearchNode> nodes = new Dictionary<int, SearchNode>();
    private readonly List<HeapEntry> heap = new List<HeapEntry>();
    private readonly List<Vector2> reversePath = new List<Vector2>();
    private static readonly Vector2Int[] Neighbors = {
        new Vector2Int(1,0), new Vector2Int(-1,0), new Vector2Int(0,1), new Vector2Int(0,-1),
        new Vector2Int(1,1), new Vector2Int(1,-1), new Vector2Int(-1,1), new Vector2Int(-1,-1)
    };

    private struct SearchNode { public float g; public int parent; public bool closed; }
    private struct HeapEntry { public int id; public float f; public float g; }
    private float Cell => Mathf.Max(0.1f, cellSize);
    private Vector2 Size => new Vector2(Mathf.Max(Cell, worldSize.x), Mathf.Max(Cell, worldSize.y));
    private Vector2 Min => (Vector2)transform.position - Size * 0.5f;
    private int Width => Mathf.Max(1, Mathf.FloorToInt(Size.x / Cell));
    private int Height => Mathf.Max(1, Mathf.FloorToInt(Size.y / Cell));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { Instance = null; }
    private void OnEnable()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogError("[NavigationGrid2D] Only one active grid is supported.", this);
            enabled = false;
            return;
        }
        Instance = this;
    }
    private void OnDisable() { if (Instance == this) Instance = null; }

    private ContactFilter2D Filter(LayerMask motorMask)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask((LayerMask)(obstacleLayers.value | motorMask.value));
        filter.useTriggers = false;
        return filter;
    }

    private bool Inside(Vector2 p, float radius)
    {
        Vector2 min = Min;
        Vector2 max = min + Size;
        return p.x >= min.x + radius && p.x <= max.x - radius &&
               p.y >= min.y + radius && p.y <= max.y - radius;
    }

    private bool IsFree(Vector2 p, float radius, ContactFilter2D filter)
    {
        if (!Inside(p, radius)) return false;
        overlaps.Clear();
        return Physics2D.OverlapCircle(p, radius, filter, overlaps) == 0;
    }

    private bool SegmentFree(Vector2 from, Vector2 to, float radius, ContactFilter2D filter)
    {
        if (!IsFree(from, radius, filter) || !IsFree(to, radius, filter)) return false;
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.0001f) return true;
        hits.Clear();
        return Physics2D.CircleCast(from, radius, delta / distance, filter, hits, distance) == 0;
    }

    public bool IsSegmentClear(Vector2 from, Vector2 to, float radius, LayerMask motorMask)
    {
        return SegmentFree(from, to, Mathf.Max(0.01f, radius), Filter(motorMask));
    }

    // Stop inside the requested arrival radius rather than walking into the target.
    private static Vector2 Approach(Vector2 from, Vector2 target, float tolerance)
    {
        Vector2 delta = target - from;
        float distance = delta.magnitude;
        if (distance <= tolerance) return from;
        return target - delta / distance * (tolerance * 0.8f);
    }

    private Vector2 Center(int id)
    {
        return Min + new Vector2((id % Width + 0.5f) * Cell, (id / Width + 0.5f) * Cell);
    }
    private bool Valid(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    private bool Walkable(int id, float radius, ContactFilter2D filter)
    {
        if (!walkable.TryGetValue(id, out bool value))
        {
            value = IsFree(Center(id), radius, filter);
            walkable[id] = value;
        }
        return value;
    }
    private static float Heuristic(Vector2 p, Vector2 target, float tolerance)
    {
        return Mathf.Max(0f, Vector2.Distance(p, target) - tolerance);
    }

    /// <summary>Returns a safe route or false. Does not return a misleading partial path.</summary>
    public bool TryFindPath(Vector2 start, Vector2 target, float tolerance, float radius,
                            LayerMask motorMask, List<Vector2> result)
    {
        result.Clear();
        tolerance = Mathf.Max(0.05f, tolerance);
        radius = Mathf.Max(0.01f, radius);
        ContactFilter2D filter = Filter(motorMask);
        if (!IsFree(start, radius, filter)) return false;
        if (Vector2.Distance(start, target) <= tolerance) return true;

        Vector2 direct = Approach(start, target, tolerance);
        if (SegmentFree(start, direct, radius, filter))
        {
            result.Add(direct);
            return true;
        }

        walkable.Clear(); nodes.Clear(); heap.Clear(); reversePath.Clear();
        Vector2 local = (start - Min) / Cell;
        int sx = Mathf.FloorToInt(local.x), sy = Mathf.FloorToInt(local.y);
        // Connect the exact world position to nearby reachable cell centers.
        for (int y = sy - 1; y <= sy + 1; y++)
        for (int x = sx - 1; x <= sx + 1; x++)
        {
            if (!Valid(x,y)) continue;
            int id = y * Width + x;
            Vector2 p = Center(id);
            if (!Walkable(id,radius,filter) || !SegmentFree(start,p,radius,filter)) continue;
            float g = Vector2.Distance(start,p);
            nodes[id] = new SearchNode { g = g, parent = -1 };
            Push(new HeapEntry { id = id, g = g, f = g + Heuristic(p,target,tolerance) });
        }

        int expanded = 0;
        while (heap.Count > 0 && expanded < maxExpandedNodes)
        {
            HeapEntry entry = Pop();
            SearchNode current = nodes[entry.id];
            if (current.closed || entry.g > current.g + 0.00001f) continue;
            current.closed = true; nodes[entry.id] = current; expanded++;
            Vector2 p = Center(entry.id);
            Vector2 end = Approach(p,target,tolerance);
            // Connect a nearby grid node to an exact approach point.
            if (Vector2.Distance(p,target) <= tolerance + Cell * 2f &&
                SegmentFree(p,end,radius,filter))
            {
                BuildPath(entry.id, start, end, radius, filter, result);
                return true;
            }
            int cx = entry.id % Width, cy = entry.id / Width;
            int count = allowDiagonal ? 8 : 4;
            for (int i = 0; i < count; i++)
            {
                Vector2Int step = Neighbors[i];
                int nx = cx + step.x, ny = cy + step.y;
                if (!Valid(nx,ny)) continue;
                int next = ny * Width + nx;
                if (!Walkable(next,radius,filter)) continue;
                if (i >= 4 && (!Walkable(cy * Width + nx,radius,filter) ||
                               !Walkable(ny * Width + cx,radius,filter))) continue;
                float g = current.g + Cell * (i >= 4 ? 1.41421356f : 1f);
                if (nodes.TryGetValue(next,out SearchNode old) && g >= old.g - 0.00001f) continue;
                if (!SegmentFree(p,Center(next),radius,filter)) continue;
                nodes[next] = new SearchNode { g = g, parent = entry.id };
                Push(new HeapEntry { id = next, g = g, f = g + Heuristic(Center(next),target,tolerance) });
            }
        }
        return false;
    }

    private void BuildPath(int id, Vector2 start, Vector2 end, float radius,
                           ContactFilter2D filter, List<Vector2> result)
    {
        reversePath.Clear();
        reversePath.Add(end);
        while (id >= 0) { reversePath.Add(Center(id)); id = nodes[id].parent; }
        reversePath.Reverse();
        // Shortcut only when a swept circle actually fits.
        Vector2 anchor = start;
        int index = 0;
        while (index < reversePath.Count)
        {
            int far = index;
            for (int j = reversePath.Count - 1; j > index; j--)
                if (SegmentFree(anchor,reversePath[j],radius,filter)) { far = j; break; }
            Vector2 next = reversePath[far];
            if ((next-anchor).sqrMagnitude > 0.000001f) result.Add(next);
            anchor = next;
            index = far + 1;
        }
    }

    private void Push(HeapEntry e)
    {
        int i = heap.Count; heap.Add(e);
        while (i > 0)
        {
            int p = (i-1)/2;
            if (heap[p].f <= e.f) break;
            heap[i] = heap[p]; i = p;
        }
        heap[i] = e;
    }
    private HeapEntry Pop()
    {
        HeapEntry first = heap[0];
        int lastIndex = heap.Count-1;
        HeapEntry last = heap[lastIndex]; heap.RemoveAt(lastIndex);
        if (heap.Count == 0) return first;
        int i = 0;
        while (true)
        {
            int child = i*2+1;
            if (child >= heap.Count) break;
            if (child+1 < heap.Count && heap[child+1].f < heap[child].f) child++;
            if (heap[child].f >= last.f) break;
            heap[i] = heap[child]; i = child;
        }
        heap[i] = last;
        return first;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position, new Vector3(Size.x, Size.y, 0f));
    }
#endif
}
