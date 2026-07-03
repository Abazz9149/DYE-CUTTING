// using UnityEngine;
// using System.Collections;
// using System.Collections.Generic;

// public class XRTrolleyTileMover : MonoBehaviour
// {
//     [Header("Path Settings")]
//     [SerializeField] private Transform pathParent;
//     [SerializeField] private float moveSpeed = 2f;
//     [SerializeField] private float rotationSpeed = 8f;

//     private List<Transform> pathTiles = new List<Transform>();
//     private int currentTileIndex = 0;
//     private bool isMoving = false;

//     private void Awake()
//     {
//         foreach (Transform tile in pathParent)
//         {
//             pathTiles.Add(tile);
//         }
//     }

//     private void Start()
//     {
//         transform.position = pathTiles[0].position;
//         currentTileIndex = 0;
//     }

//     // ─────────────────────────────
//     // ONE TILE MOVE
//     public void MoveOneTile()
//     {
//         if (isMoving) return;

//         if (currentTileIndex < pathTiles.Count - 1)
//         {
//             currentTileIndex++;
//             StartCoroutine(MoveToTile(currentTileIndex));
//         }
//     }

//     // FULL PATH MOVE
//     public void MoveAlongFullPath()
//     {
//         if (isMoving) return;
//         StartCoroutine(MoveThroughPath());
//     }

//     // ─────────────────────────────

//     private IEnumerator MoveThroughPath()
//     {
//         isMoving = true;

//         while (currentTileIndex < pathTiles.Count - 1)
//         {
//             currentTileIndex++;
//             yield return MoveToTile(currentTileIndex);
//         }

//         isMoving = false;
//     }

//     private IEnumerator MoveToTile(int tileIndex)
//     {
//         Vector3 targetPos = pathTiles[tileIndex].position;
//         Vector3 startPos = transform.position;

//         // Direction to next tile
//         Vector3 moveDir = (targetPos - startPos).normalized;
//         Quaternion targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);

//         while (Vector3.Distance(transform.position, targetPos) > 0.01f)
//         {
//             // Move
//             transform.position = Vector3.MoveTowards(
//                 transform.position,
//                 targetPos,
//                 moveSpeed * Time.deltaTime
//             );

//             // Snap-rotate smoothly towards path direction
//             transform.rotation = Quaternion.Slerp(
//                 transform.rotation,
//                 targetRotation,
//                 rotationSpeed * Time.deltaTime
//             );

//             yield return null;
//         }

//         // Final snap
//         transform.position = targetPos;
//         transform.rotation = targetRotation;
//     }
// }



// new script



// // XRTrolleyTileMover.cs
// using UnityEngine;
// using System.Collections;
// using System.Collections.Generic;

// public class XRTrolleyTileMover : MonoBehaviour
// {
//     [Header("Path")]
//     public Transform pathParent;

//     [Header("Movement")]
//     public float moveSpeed             = 2f;
//     public float rotationSpeed         = 5f;
//     public float returnSpeedMultiplier = 1.5f;

//     private List<Transform> pathTiles = new List<Transform>();
//     private int  currentTileIndex     = 0;
//     private bool isMoving             = false;
//     private bool isReturning          = false;

//     public int  CurrentTileIndex => currentTileIndex;
//     public bool IsMoving         => isMoving;

//     private void Awake()
//     {
//         foreach (Transform tile in pathParent)
//             pathTiles.Add(tile);
//     }

//     private void Start()
//     {
//         if (pathTiles.Count > 0)
//             transform.position = pathTiles[0].position;
//     }

//     public void MoveTrolley()
//     {
//         if (isMoving) return;

//         if (!isReturning)
//             StartCoroutine(MoveForward());
//         else
//             StartCoroutine(MoveBackward());
//     }

//     private IEnumerator MoveForward()
//     {
//         isMoving = true;

//         while (currentTileIndex < 6)
//         {
//             currentTileIndex++;
//             yield return MoveToTile(currentTileIndex, moveSpeed);
//         }

//         isReturning = true;
//         isMoving    = false;
//         Debug.Log("Trolley reached tile 6.");
//     }

//     private IEnumerator MoveBackward()
//     {
//         isMoving = true;

//         float speed = moveSpeed * returnSpeedMultiplier;

//         while (currentTileIndex > 0)
//         {
//             currentTileIndex--;
//             yield return MoveToTile(currentTileIndex, speed);
//         }

//         isReturning = false;
//         isMoving    = false;
//         Debug.Log("Trolley reached tile 0.");
//     }

//     private IEnumerator MoveToTile(int index, float speed)
//     {
//         Vector3 targetPos = pathTiles[index].position;

//         while ((transform.position - targetPos).sqrMagnitude > 0.0001f)
//         {
//             Vector3 dir = (targetPos - transform.position).normalized;

//             if (dir != Vector3.zero)
//                 transform.rotation = Quaternion.Slerp(
//                     transform.rotation,
//                     Quaternion.LookRotation(dir),
//                     rotationSpeed * Time.deltaTime
//                 );

//             transform.position = Vector3.MoveTowards(
//                 transform.position,
//                 targetPos,
//                 speed * Time.deltaTime
//             );

//             yield return null;
//         }

//         transform.position = targetPos;
//     }
// }



// mustafa script

// XRTrolleyTileMover.cs
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class XRTrolleyTileMover : MonoBehaviour
{
    [Header("Path")]
    public Transform pathParent;

    [Header("Movement")]
    public float moveSpeed             = 2f;
    public float rotationSpeed         = 5f;
    public float returnSpeedMultiplier = 1.5f;

    [Header("Return Rotation")]
    public Vector3 returnRotationEuler = new Vector3(0f, 180f, 0f); // dye ki fixed rotation jab trolley return ho raha ho

    private List<Transform> pathTiles = new List<Transform>();
    private int  currentTileIndex     = 0;
    private bool isMoving             = false;
    private bool isReturning          = false;

    public int  CurrentTileIndex => currentTileIndex;
    public bool IsMoving         => isMoving;

    private void Awake()
    {
        foreach (Transform tile in pathParent)
            pathTiles.Add(tile);
    }

    private void Start()
    {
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
            // forward trip: rotation movement direction ke hisab se dynamically calculate hogi
            yield return MoveToTile(currentTileIndex, moveSpeed, useFixedRotation: false);
        }

        isReturning = true;
        isMoving    = false;
        Debug.Log("Trolley reached tile 6.");
    }

    private IEnumerator MoveBackward()
    {
        isMoving = true;

        float speed = moveSpeed * returnSpeedMultiplier;

        while (currentTileIndex > 0)
        {
            currentTileIndex--;
            // return trip: rotation fixed (0,180,0) rahegi, movement direction se koi matlab nahi
            yield return MoveToTile(currentTileIndex, speed, useFixedRotation: true);
        }

        isReturning = false;
        isMoving    = false;
        Debug.Log("Trolley reached tile 0.");
    }

    private IEnumerator MoveToTile(int index, float speed, bool useFixedRotation)
    {
        Vector3 targetPos = pathTiles[index].position;
        Quaternion fixedTargetRot = Quaternion.Euler(returnRotationEuler);

        while ((transform.position - targetPos).sqrMagnitude > 0.0001f)
        {
            if (useFixedRotation)
            {
                // fixed rotation (0,180,0) ki taraf smoothly slerp karo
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
            transform.rotation = fixedTargetRot; // exact final rotation pe snap kar do
    }
}