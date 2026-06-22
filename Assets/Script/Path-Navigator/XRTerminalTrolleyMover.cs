using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class XRTerminalTrolleyMover : MonoBehaviour
{
    [Header("Path Settings")]
    [SerializeField] private Transform pathParent;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float rotationSpeed = 8f;
    [SerializeField] private float modelForwardOffsetY = -90f;


    private List<Transform> pathNodes = new List<Transform>();
    private int currentIndex = 0;
    private bool isMoving = false;
    private bool waitingAtStop = false;

    private void Awake()
    {
        foreach (Transform node in pathParent)
        {
            pathNodes.Add(node);
        }
    }

    private void Start()
    {
        transform.position = pathNodes[0].position;
        currentIndex = 0;
    }

    // ─────────────────────────────
    // TILE BY TILE (NO STOPS)
    public void MoveOneTile()
    {
        if (isMoving) return;

        if (currentIndex < pathNodes.Count - 1)
        {
            currentIndex++;
            StartCoroutine(MoveToNode(currentIndex));
        }
    }

    // ─────────────────────────────
    // FULL PATH (STOP-AWARE)
    public void MoveAlongFullPath()
    {
        if (isMoving) return;

        // If stopped at stop point → continue
        if (waitingAtStop)
        {
            waitingAtStop = false;
            StartCoroutine(MoveUntilNextStop());
        }
        else
        {
            StartCoroutine(MoveUntilNextStop());
        }
    }

    // ─────────────────────────────

    private IEnumerator MoveUntilNextStop()
    {
        isMoving = true;

        while (currentIndex < pathNodes.Count - 1)
        {
            currentIndex++;
            yield return MoveToNode(currentIndex);

            if (pathNodes[currentIndex].CompareTag("StopPoint"))
            {
                waitingAtStop = true;
                isMoving = false;
                yield break; // STOP HERE
            }
        }

        // End reached
        isMoving = false;
    }

    private IEnumerator MoveToNode(int index)
    {
        Vector3 targetPos = pathNodes[index].position;
        Vector3 startPos = transform.position;

        Vector3 dir = (targetPos - startPos).normalized;
        // Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
        Quaternion targetRot =
    Quaternion.LookRotation(dir, Vector3.up) *
    Quaternion.Euler(0, modelForwardOffsetY, 0);


        while (Vector3.Distance(transform.position, targetPos) > 0.01f)
        {

            transform.SetPositionAndRotation(Vector3.MoveTowards(
                transform.position,
                targetPos,
                moveSpeed * Time.deltaTime
            ), Quaternion.Slerp(
                transform.rotation,
                targetRot,
                rotationSpeed * Time.deltaTime
            ));
            yield return null;
        }

        transform.position = targetPos;
        transform.rotation = targetRot;
    }
}
