using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Waiting spots for customers: instead of a straight line, they stand in a loose group
/// inside an invisible circle near the front spot. Each customer takes the free spot closest
/// to where it is, and keeps it until it is its turn (then it walks to the front spot).
/// Used by CustomerLine (counters) and CashDesk.
/// </summary>
[Serializable]
public class CrowdSpots
{
    [Tooltip("ON: waiting customers stand in a loose group inside a circle. OFF: the old straight line.")]
    public bool enabled = true;

    [Tooltip("Center of the circle, measured from the Queue Front point (yellow circle in the Scene view).")]
    public Vector2 centerOffset = new Vector2(0f, -1.1f);

    [Tooltip("Size of the waiting area.")]
    [Min(0.3f)] public float radius = 0.9f;

    [Tooltip("Smallest distance between two waiting customers.")]
    [Min(0.1f)] public float spacing = 0.35f;

    [Tooltip("Random shift of each spot, so the group does not look like a grid.")]
    [Range(0f, 0.5f)] public float jitter = 0.15f;

    [NonSerialized] private List<Vector3> spots;
    [NonSerialized] private Vector4 builtFor;
    [NonSerialized] private Vector4 builtSettings;
    [NonSerialized] private Dictionary<Customer, int> taken;

    public bool Has(Customer customer) => taken != null && customer != null && taken.ContainsKey(customer);

    /// <summary>Gives the customer the free spot closest to "from". Keeps its spot if it already has one.</summary>
    public Vector3 Take(Customer customer, Vector3 from, Vector3 front)
    {
        Prepare(front);

        if (taken.TryGetValue(customer, out int current))
            return spots[current];

        int best = -1;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < spots.Count; i++)
        {
            if (taken.ContainsValue(i))
                continue;

            float distance = (spots[i] - from).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        if (best < 0)
        {
            // Every spot is used: stand somewhere in the circle anyway.
            Vector2 random = UnityEngine.Random.insideUnitCircle * radius;
            return Center(front) + new Vector3(random.x, random.y, 0f);
        }

        taken[customer] = best;
        return spots[best];
    }

    public void Release(Customer customer)
    {
        if (taken != null && customer != null)
            taken.Remove(customer);
    }

    /// <summary>Forgets customers that no longer exist.</summary>
    public void CleanUp()
    {
        if (taken == null)
            return;

        List<Customer> gone = null;

        foreach (Customer customer in taken.Keys)
        {
            if (customer == null)
                (gone ??= new List<Customer>()).Add(customer);
        }

        if (gone != null)
        {
            foreach (Customer customer in gone)
                taken.Remove(customer);
        }
    }

    private Vector3 Center(Vector3 front) => front + (Vector3)centerOffset;

    private void Prepare(Vector3 front)
    {
        taken ??= new Dictionary<Customer, int>();

        // Rebuild when the front point or a setting changed (settings can change in the Inspector).
        Vector4 place = new Vector4(front.x, front.y, centerOffset.x, centerOffset.y);
        Vector4 settings = new Vector4(radius, spacing, jitter, 0f);

        if (spots != null && place == builtFor && settings == builtSettings)
            return;

        builtFor = place;
        builtSettings = settings;
        spots = new List<Vector3>();
        taken.Clear();

        // Hexagonal pattern inside the circle, with a fixed random shift (same every time).
        System.Random random = new System.Random(12345);
        Vector3 center = Center(front);
        float rowHeight = spacing * 0.866f;
        int rows = Mathf.CeilToInt(radius / rowHeight);
        int columns = Mathf.CeilToInt(radius / spacing) + 1;

        for (int row = -rows; row <= rows; row++)
        {
            float shift = (row & 1) == 0 ? 0f : spacing * 0.5f;

            for (int column = -columns; column <= columns; column++)
            {
                Vector2 offset = new Vector2(column * spacing + shift, row * rowHeight);
                offset += new Vector2((float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1)) * jitter;

                if (offset.magnitude > radius)
                    continue;

                Vector3 spot = center + (Vector3)offset;

                // Keep the front spot itself free.
                if ((spot - front).sqrMagnitude < spacing * spacing)
                    continue;

                spots.Add(spot);
            }
        }
    }

#if UNITY_EDITOR
    public void DrawGizmos(Vector3 front)
    {
        if (!enabled)
            return;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 1f);
        UnityEditor.Handles.color = Gizmos.color;
        UnityEditor.Handles.DrawWireDisc(Center(front), Vector3.forward, radius);

        Prepare(front);
        foreach (Vector3 spot in spots)
            Gizmos.DrawWireSphere(spot, 0.08f);
    }
#endif
}
