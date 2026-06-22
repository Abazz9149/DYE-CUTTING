using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class CableSegment : MonoBehaviour
{
    private LineRenderer lr;
    private Transform startPoint;
    private Transform endPoint;

    public void Setup(Vector3 start, Vector3 end, Transform startAnchor, Transform endAnchor, float slack, float width)
    {
        lr = GetComponent<LineRenderer>();
        
        // Setup LineRenderer visually
        lr.positionCount = 2;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.generateLightingData = true;

        // Save the anchors so the line stays connected even if they move
        startPoint = startAnchor;
        endPoint = endAnchor;

        UpdatePositions();
    }

    void LateUpdate()
    {
        UpdatePositions();
    }

    private void UpdatePositions()
    {
        if (startPoint != null && endPoint != null)
        {
            lr.SetPosition(0, startPoint.position);
            lr.SetPosition(1, endPoint.position);
        }
    }
}