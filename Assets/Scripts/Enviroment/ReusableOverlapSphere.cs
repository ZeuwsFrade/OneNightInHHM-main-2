using System;
using UnityEngine;

internal sealed class ReusableOverlapSphere
{
    public Collider[] Hits { get; private set; } = new Collider[16];

    public int Query(Vector3 center, float radius, int layerMask = Physics.AllLayers)
    {
        int count = Physics.OverlapSphereNonAlloc(center, radius, Hits, layerMask);
        while (count == Hits.Length)
        {
            // A full buffer can mean that PhysX discarded hits.
            Hits = new Collider[Hits.Length * 2];
            count = Physics.OverlapSphereNonAlloc(center, radius, Hits, layerMask);
        }

        return count;
    }

    public void Clear(int count)
    {
        Array.Clear(Hits, 0, count);
    }
}
