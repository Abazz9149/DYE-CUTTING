// ─────────────────────────────────────────────────────────────────
// BoltNutSocket.cs
// Attach this to each NUT's XRSocketInteractor GameObject
// ─────────────────────────────────────────────────────────────────
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class BoltNutSocket : MonoBehaviour
{
    [Header("Tightening Animation")]
    [Tooltip("How far the bolt travels into the nut")]
    public float travelDistance  = 0.03f;
    [Tooltip("Total rotations while screwing in")]
    public float totalRotations  = 3f;
    [Tooltip("Seconds the screw-in animation takes")]
    public float tightenDuration = 0.6f;

    [Header("Bolt Axis Settings")]
    [Tooltip("Local axis the bolt travels along (into the nut). E.g. (0,-1,0) = down, (0,0,1) = forward")]
    public Vector3 travelAxis   = Vector3.down;
    [Tooltip("Local axis the bolt spins around while screwing in. Usually same as travel axis.")]
    public Vector3 rotationAxis = Vector3.up;

    [Header("References (auto-found if blank)")]
    public XRSocketInteractor socket;

    // ── events ─────────────────────────────────────────────────────
    public System.Action<BoltNutSocket> OnBoltTightened;

    // ── internals ──────────────────────────────────────────────────
    private bool _tightened = false;

    // ──────────────────────────────────────────────────────────────
    void Awake()
    {
        socket = socket != null ? socket : GetComponent<XRSocketInteractor>();

        if (socket == null)
        {
            Debug.LogError($"[BoltNutSocket] No XRSocketInteractor found on '{gameObject.name}'!");
            enabled = false;
            return;
        }

        socket.selectEntered.AddListener(OnBoltInserted);
    }

    void OnDestroy()
    {
        if (socket != null)
            socket.selectEntered.RemoveListener(OnBoltInserted);
    }

    // ── XRI callback ───────────────────────────────────────────────
    private void OnBoltInserted(SelectEnterEventArgs args)
    {
        if (_tightened) return;

        GameObject bolt = args.interactableObject.transform.gameObject;
        StartCoroutine(TightenBolt(bolt));
    }

    // ── Core animation ─────────────────────────────────────────────
    private IEnumerator TightenBolt(GameObject bolt)
    {
        _tightened = true;

        // ── 1. Disable XRGrabInteractable so hand releases bolt ────
        var grabInteractable = bolt.GetComponent<XRGrabInteractable>();
        if (grabInteractable != null)
            grabInteractable.enabled = false;

        // ── 2. Parent bolt to this nut socket for local-space math ─
        bolt.transform.SetParent(transform, worldPositionStays: true);

        // ── 3. Disable bolt colliders ──────────────────────────────
        foreach (var col in bolt.GetComponentsInChildren<Collider>())
            col.enabled = false;

        // ── 4. Freeze rigidbody if present ────────────────────────
        var rb = bolt.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity  = false;
        }

        // ── 5. Record start transform (local space) ────────────────
        Vector3    startLocalPos = bolt.transform.localPosition;
        Quaternion startLocalRot = bolt.transform.localRotation;

        // Target position = socket centre (local origin), then offset along travel axis
        Vector3    targetLocalPos = Vector3.zero;
        Vector3    finalLocalPos  = targetLocalPos + travelAxis.normalized * travelDistance;
        float      totalAngle     = totalRotations * 360f;

        // ── 6. Screw-in animation loop ─────────────────────────────
        float elapsed = 0f;

        while (elapsed < tightenDuration)
        {
            float t      = elapsed / tightenDuration;
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            // Move along travel axis
            bolt.transform.localPosition = Vector3.Lerp(
                startLocalPos,
                finalLocalPos,
                smooth
            );

            // Spin around rotation axis
            float angle = Mathf.Lerp(0f, totalAngle, smooth);
            bolt.transform.localRotation = startLocalRot
                * Quaternion.AngleAxis(angle, rotationAxis.normalized);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // ── 7. Snap to exact final transform ──────────────────────
        bolt.transform.localPosition = finalLocalPos;
        bolt.transform.localRotation = Quaternion.AngleAxis(totalAngle, rotationAxis.normalized);

        // ── 8. Disable socket so nothing else inserts ──────────────
        socket.enabled = false;

        Debug.Log($"[BoltNutSocket] Bolt tightened into '{gameObject.name}'");

        // ── 9. Notify parent controller ───────────────────────────
        OnBoltTightened?.Invoke(this);
    }

    // ── Public helpers ─────────────────────────────────────────────
    public bool IsTightened => _tightened;

    /// <summary>Reset this nut so a bolt can be inserted again.</summary>
    public void ResetNut()
    {
        _tightened     = false;
        socket.enabled = true;
    }
}