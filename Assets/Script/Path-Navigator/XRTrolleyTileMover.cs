// XRTrolleyTileMover.cs
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class XRTrolleyTileMover : MonoBehaviour
{
    [Header("Path")]
    public Transform pathParent;
    public AudioSource audioSource;
    public GameObject sirenLight;

    [Header("Movement")]
    public float moveSpeed             = 2f;
    public float rotationSpeed         = 5f;
    public float returnSpeedMultiplier = 1.5f;

    [Header("Return Rotation")]
    public Vector3 returnRotationEuler = new Vector3(0f, 180f, 0f);

    [Header("Die Transfer")]
    public DieTransferManager dieTransferManager;

    private List<Transform> pathTiles = new List<Transform>();
    private int  currentTileIndex     = 0;
    private bool isMoving             = false;
    private bool isReturning          = false;

    public int  CurrentTileIndex => currentTileIndex;
    public bool IsMoving         => isMoving;

    private Coroutine sirenCoroutine;

    private void Awake()
    {
        foreach (Transform tile in pathParent)
            pathTiles.Add(tile);
    }

    private void Start()
    {
        sirenLight.SetActive(false);
        
        if (pathTiles.Count > 0)
            transform.position = pathTiles[0].position;
    }

    public void MoveTrolley()
    {
        if (isMoving) return;

        if (!isReturning)
            StartCoroutine(MoveForward());
        else
            StartCoroutine(MoveBackward());
    }

    private IEnumerator MoveForward()
    {
        isMoving = true;

        while (currentTileIndex < 6)
        {
            currentTileIndex++;
            yield return MoveToTile(currentTileIndex, moveSpeed, useFixedRotation: false);
        }

        isReturning = true;
        isMoving    = false;
        Debug.Log("Trolley reached tile 6.");
        // blink siren light on/off until trolley returns to tile 0
        // sirenLight.SetActive(true);
        sirenCoroutine = StartCoroutine(BlinkSiren());
        audioSource.Play();
        
    }

    private IEnumerator BlinkSiren()
{
    while (currentTileIndex != 0) // Replace with your trolley tile variable
    {
        sirenLight.SetActive(true);
        yield return new WaitForSeconds(0.5f);

        sirenLight.SetActive(false);
        yield return new WaitForSeconds(0.5f);
    }

    // Ensure the siren is off when the trolley reaches tile 0
    sirenLight.SetActive(false);
}

    private IEnumerator MoveBackward()
    {
        isMoving = true;

        float speed = moveSpeed * returnSpeedMultiplier;

        while (currentTileIndex > 0)
        {
            currentTileIndex--;
            yield return MoveToTile(currentTileIndex, speed, useFixedRotation: true);
        }

        isReturning = false;
        isMoving    = false;
        Debug.Log("Trolley reached tile 0.");
        sirenLight.SetActive(false);
        StopCoroutine(sirenCoroutine);
        // Notify DieTransferManager — trolley tile 0 pe pohonchi
        if (dieTransferManager != null)
            dieTransferManager.OnTrolleyReachedTile0();
    }

    private IEnumerator MoveToTile(int index, float speed, bool useFixedRotation)
    {
        Vector3 targetPos = pathTiles[index].position;
        Quaternion fixedTargetRot = Quaternion.Euler(returnRotationEuler);

        while ((transform.position - targetPos).sqrMagnitude > 0.0001f)
        {
            if (useFixedRotation)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    fixedTargetRot,
                    rotationSpeed * Time.deltaTime
                );
            }
            else
            {
                Vector3 dir = (targetPos - transform.position).normalized;

                if (dir != Vector3.zero)
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(dir),
                        rotationSpeed * Time.deltaTime
                    );
            }

            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPos,
                speed * Time.deltaTime
            );

            yield return null;
        }

        transform.position = targetPos;

        if (useFixedRotation)
            transform.rotation = fixedTargetRot;
    }
}