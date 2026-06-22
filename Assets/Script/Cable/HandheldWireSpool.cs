using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(LineRenderer))]
public class HandheldWireSpool : MonoBehaviour
{
    [Header("Connections")]
    [Tooltip("The fixed starting point on the machine/wall.")]
    public Transform currentAnchor; 

    [Header("Settings")]
    public float cableWidth = 0.015f;
    public float slack = 1.1f; // 1.1 = slightly loose
    public float minDistanceToSnap = 0.2f; // Prevents double-snapping

    [Header("Physics Settings")]
    public Material cableMaterial; // Assign your rubber/wire material here

    private LineRenderer previewLine;
    private List<Transform> visitedClips = new List<Transform>();
    private List<GameObject> generatedCables = new List<GameObject>();
    private Transform initialAnchor;


    void Start()
    {
        // Setup the "Preview" line (the one connected to your hand)
        previewLine = GetComponent<LineRenderer>();
        previewLine.startWidth = cableWidth;
        previewLine.endWidth = cableWidth;
        previewLine.positionCount = 2;
        previewLine.material = cableMaterial;

        initialAnchor = currentAnchor;

        // Register the starting point
        if (currentAnchor != null)
        {
            visitedClips.Add(currentAnchor);
        }
    }

    void LateUpdate()
    {
        // Draw the line from the Last Anchor -> Your Hand
        if (currentAnchor != null)
        {
            previewLine.SetPosition(0, currentAnchor.position);
            previewLine.SetPosition(1, this.transform.position);
        }
    }

    // --- SNAP LOGIC ---

    void OnTriggerEnter(Collider other)
    {
        // 1. Check if we hit a Clip
        WireClip clip = other.GetComponent<WireClip>();
        if (clip != null)
        {
            Transform hitPoint = clip.transform;

            // 2. Validation: Don't snap to the same point twice or points too close
            if (visitedClips.Contains(hitPoint)) return;
            if (Vector3.Distance(transform.position, currentAnchor.position) < minDistanceToSnap) return;

            // 3. Create the permanent cable segment
            CreatePermanentCable(currentAnchor.position, hitPoint.position, currentAnchor, hitPoint);

            // 4. Update the state
            currentAnchor = hitPoint;
            visitedClips.Add(hitPoint);
            
            // Optional: Haptic Feedback here
        }
    }

    // --- PHYSICS GENERATION (The Heavy Lifting) ---

    void CreatePermanentCable(Vector3 startPos, Vector3 endPos, Transform startObj, Transform endObj)
    {
        // Create a container for this cable section
        GameObject cableSection = new GameObject($"Cable_{startObj.name}_to_{endObj.name}");
        
        // Add LineRenderer for visuals
        LineRenderer lr = cableSection.AddComponent<LineRenderer>();
        lr.startWidth = cableWidth;
        lr.endWidth = cableWidth;
        lr.material = cableMaterial;
        
        // Add the Physics/Visual logic script
        CableSegment segment = cableSection.AddComponent<CableSegment>();
        segment.Setup(startPos, endPos, startObj, endObj, slack, cableWidth);

        generatedCables.Add(cableSection);
    }

    public void DetachAndDestroyCables()
    {
        // 1. Destroy every cable GameObject we generated
        foreach (GameObject cable in generatedCables)
        {
            if (cable != null)
            {
                Destroy(cable);
            }
        }

        // 2. Clear our tracking lists
        generatedCables.Clear();
        visitedClips.Clear();

        // 3. Reset the tool back to the original starting anchor
        currentAnchor = initialAnchor;
        if (currentAnchor != null)
        {
            visitedClips.Add(currentAnchor);
        }
    }
}