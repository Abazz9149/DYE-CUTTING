using UnityEngine;
using System.Collections;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit;

public class DieTransferManager : MonoBehaviour
{
    public enum DieProcessState
    {
        Idle,
        OldDieInMachine,
        OldDieOnTrolley,
        OldDieOnTrolleyWaitingCrane,
        OldDieOnCrane,
        OldDieOnTable,
        DyeComponentOnCrane,
        DyeComponentCleaning,
        DyeComponentInspection,
        DyeComponentOnSocket,
        OldDieBackOnCrane,
        OldDieBackOnTrolley,
        OldDieInMachineAgain
    }

    [Header("Current State")]
    public DieProcessState currentState = DieProcessState.OldDieInMachine;

    [Header("Die References")]
    public Transform oldDie;
    public Transform dyeComponent;

    [Header("Sockets")]
    public XRSocketInteractor machineSocket;
    public XRSocketInteractor trolleySocket;
    public XRSocketInteractor tableSocket;
    public XRSocketInteractor craneSocket;
    public XRSocketInteractor dyeComponentSocket;

    [Header("Trolley")]
    public XRTrolleyTileMover trolleyMover;

    [Header("Handle")]
    public XRGrabInteractable trolleyHandle;
    public XRSocketInteractor handleSocket;

    [Header("UI")]
    public GameObject inspectionUI;

    [Header("Animation")]
    public float rotateDuration = 1f;
    public float moveDistance = 0.3f;

    [Header("Crane Proximity")]
    public float craneAttachDistance = 2.6f;

    [Header("Crane Attach Points")]
    public Transform attachPointForDye;
    public Transform attachPointForDyeComponent;

    private bool isBusy = false;

    private XRSocketInteractor _oldDieFollowSocket;
    private bool _oldDieFollowing = false;
    private Vector3 _oldDieOffset = Vector3.zero;

    private bool _waitingForHandle = false;
    private System.Action _onHandleGrabbed;

    // ─────────────────────────────────────────────
    // INIT
    // ─────────────────────────────────────────────

    private void Start()
    {
        var interactionManager = FindFirstObjectByType<XRInteractionManager>();

        if (craneSocket != null && craneSocket.interactionManager == null)
            craneSocket.interactionManager = interactionManager;

        var oldDieGrab = oldDie.GetComponent<XRGrabInteractable>();
        if (oldDieGrab != null && oldDieGrab.interactionManager == null)
            oldDieGrab.interactionManager = interactionManager;

        var dyeComponentGrab = dyeComponent.GetComponent<XRGrabInteractable>();
        if (dyeComponentGrab != null && dyeComponentGrab.interactionManager == null)
            dyeComponentGrab.interactionManager = interactionManager;

        if (machineSocket != null && machineSocket.interactionManager == null)
            machineSocket.interactionManager = interactionManager;

        if (trolleySocket != null && trolleySocket.interactionManager == null)
            trolleySocket.interactionManager = interactionManager;

        if (tableSocket != null && tableSocket.interactionManager == null)
            tableSocket.interactionManager = interactionManager;

        if (dyeComponentSocket != null && dyeComponentSocket.interactionManager == null)
            dyeComponentSocket.interactionManager = interactionManager;

        FreezeDie(oldDie);

        // DyeComponent — kinematic at start, physics disabled
        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
        {
            rbDye.linearVelocity = Vector3.zero;
            rbDye.angularVelocity = Vector3.zero;
            rbDye.isKinematic = true;
            rbDye.useGravity = false;
        }

        _oldDieFollowing = false;

        if (inspectionUI != null)
            inspectionUI.SetActive(false);

        // Crane socket locked at start
        SetSocketLayer(craneSocket, "Locked");

        // Handle events
        if (trolleyHandle != null)
            trolleyHandle.selectEntered.AddListener(OnHandleGrabbed);

        if (handleSocket != null)
            handleSocket.selectEntered.AddListener(OnHandleSnapped);

        // Crane socket event
        if (craneSocket != null)
            craneSocket.selectEntered.AddListener(OnCraneSocketAttached);

        // DyeComponentSocket hover event
        if (dyeComponentSocket != null)
            dyeComponentSocket.hoverEntered.AddListener(OnDyeComponentSocketHover);

        Debug.Log($"oldDie start position: {oldDie.position}");
        Debug.Log($"dyeComponent start position: {dyeComponent.position}");
    }

    private void Update()
    {
        // Step 4: Crane picks up Die from trolley (auto — no button press)
        // Step 4: Crane picks up Die from trolley
        if (currentState == DieProcessState.OldDieOnTrolleyWaitingCrane)
        {
            float dist = Vector3.Distance(craneSocket.attachTransform.position, oldDie.position);

            if (dist <= craneAttachDistance && !craneSocket.hasSelection)
            {
                Debug.Log($"Crane threshold reached ({dist}) — attaching Dye from trolley.");

                // State pehle change karo
                currentState = DieProcessState.OldDieOnCrane;

                ForceReleaseSocket(trolleySocket);
                craneSocket.attachTransform = attachPointForDye;
                ForceAttachToCrane(oldDie);

                // Table socket enable karo
                SetSocketLayer(tableSocket, "OLD-DYE");
            }
        }

        // Step 6: Crane picks up DyeComponent from table (auto — no button press)
        if (currentState == DieProcessState.DyeComponentOnCrane)
        {
            float dist = Vector3.Distance(craneSocket.attachTransform.position, dyeComponent.position);

            if (dist <= craneAttachDistance && !craneSocket.hasSelection)
            {
                Debug.Log($"Crane threshold reached ({dist}) — attaching DyeComponent.");
                craneSocket.attachTransform = attachPointForDyeComponent;
                ForceAttachToCrane(dyeComponent);
            }
        }

        // Step 10: Crane picks up Die from table
        if (currentState == DieProcessState.DyeComponentOnSocket)
        {
            float dist = Vector3.Distance(craneSocket.attachTransform.position, oldDie.position);

            if (dist <= craneAttachDistance && !craneSocket.hasSelection)
            {
                Debug.Log($"Crane threshold reached ({dist}) — attaching Dye from table.");

                currentState = DieProcessState.OldDieBackOnCrane;

                ForceReleaseSocket(tableSocket);
                craneSocket.attachTransform = attachPointForDye;

                // Freeze oldDie grab enable karo
                var grab = oldDie.GetComponent<XRGrabInteractable>();
                if (grab != null)
                {
                    grab.enabled = true;
                    Debug.Log($"oldDie grab enabled: {grab.enabled}");
                }

                Rigidbody rb = oldDie.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = false;
                    Debug.Log($"oldDie isKinematic: {rb.isKinematic}");
                }

                ForceAttachToCrane(oldDie);

                SetSocketLayer(trolleySocket, "OLD-DYE");
            }
        }
    }

    private void LateUpdate()
    {
        if (_oldDieFollowing && _oldDieFollowSocket != null)
        {
            oldDie.position = _oldDieFollowSocket.attachTransform.position + _oldDieOffset;
            oldDie.rotation = _oldDieFollowSocket.attachTransform.rotation;
        }
    }

    // ─────────────────────────────────────────────
    // HANDLE EVENTS
    // ─────────────────────────────────────────────

    private void OnHandleGrabbed(SelectEnterEventArgs args)
    {
        if (!_waitingForHandle) return;

        Debug.Log("Handle grabbed — executing action.");
        _onHandleGrabbed?.Invoke();
        _waitingForHandle = false;
    }

    private void OnHandleSnapped(SelectEnterEventArgs args)
    {
        Debug.Log("Handle snapped back to socket.");
    }

    // ─────────────────────────────────────────────
    // BUTTON CALLS
    // ─────────────────────────────────────────────

    public void LiftUp()
    {
        Debug.Log($"LiftUp — isBusy: {isBusy} | State: {currentState} | Tile: {trolleyMover.CurrentTileIndex}");

        if (isBusy) return;

        switch (currentState)
        {
            // STEP 2: Machine → Trolley (handle-driven)
            case DieProcessState.OldDieInMachine:
                if (trolleyMover.CurrentTileIndex == 6)
                {
                    _waitingForHandle = true;
                    _onHandleGrabbed = () => StartCoroutine(OldDie_MachineToTrolley());
                    Debug.Log("Waiting for handle grab — OldDie_MachineToTrolley");
                }
                else
                    Debug.LogWarning($"Trolley must be at tile 6. Currently: {trolleyMover.CurrentTileIndex}");
                break;

            // STEP 12: Trolley → Machine (handle-driven)
            case DieProcessState.OldDieBackOnTrolley:
                if (trolleyMover.CurrentTileIndex == 6)
                {
                    _waitingForHandle = true;
                    _onHandleGrabbed = () => StartCoroutine(OldDie_TrolleyToMachine());
                    Debug.Log("Waiting for handle grab — OldDie_TrolleyToMachine");
                }
                else
                    Debug.LogWarning($"Trolley must be at tile 6. Currently: {trolleyMover.CurrentTileIndex}");
                break;

            default:
                Debug.LogWarning($"LiftUp not valid in state: {currentState}");
                break;
        }
    }

    public void LiftDown()
    {
        if (isBusy) return;
        Debug.Log($"Lift Down — state: {currentState}");
    }

    // ─────────────────────────────────────────────
    // CALLED BY XRTrolleyTileMover
    // ─────────────────────────────────────────────

    // Called when trolley reaches tile 0
    public void OnTrolleyReachedTile0()
    {
        if (currentState != DieProcessState.OldDieOnTrolley) return;

        Debug.Log("Trolley reached tile 0 — enabling crane pickup automatically.");

        currentState = DieProcessState.OldDieOnTrolleyWaitingCrane;

        // Enable oldDie grab so crane can pick it up
        var grab = oldDie.GetComponent<XRGrabInteractable>();
        if (grab != null)
            grab.enabled = true;

        Rigidbody rb = oldDie.GetComponent<Rigidbody>();
        if (rb != null)
            rb.isKinematic = false;

        SetSocketLayer(craneSocket, "OLD-DYE");

        Debug.Log("Crane ready — bring crane near Dye to auto-attach.");
    }

    // ─────────────────────────────────────────────
    // COROUTINES (Handle-driven)
    // ─────────────────────────────────────────────

    // STEP 2: Machine → Trolley (tile 6)
    private IEnumerator OldDie_MachineToTrolley()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(machineSocket);

        yield return null;

        SetSocketLayer(trolleySocket, "OLD-DYE");

        // yield return Rotate90Y(oldDie);
        yield return MoveAlongZ(oldDie);

        AttachDieToSocket(oldDie, trolleySocket);

        currentState = DieProcessState.OldDieOnTrolley;
        Debug.Log("State → OldDieOnTrolley. Press Down → move trolley to tile 0.");

        isBusy = false;
    }

    // STEP 12: Trolley → Machine (tile 6)
    private IEnumerator OldDie_TrolleyToMachine()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(trolleySocket);

        yield return null;

        SetSocketLayer(machineSocket, "OLD-DYE");

        // yield return Rotate90Y(oldDie);
        yield return MoveAlongZ(oldDie);

        AttachDieToSocket(oldDie, machineSocket);

        currentState = DieProcessState.OldDieInMachineAgain;
        Debug.Log("State → OldDieInMachineAgain. Process complete!");

        isBusy = false;
    }

    // ─────────────────────────────────────────────
    // CRANE SOCKET EVENTS
    // ─────────────────────────────────────────────
    private void OnCraneSocketAttached(SelectEnterEventArgs args)
    {
        GameObject attachedObj = args.interactableObject.transform.gameObject;

        Debug.Log($"[OnCraneSocketAttached] FIRED! Object: {attachedObj.name} | State: {currentState}");

        // CASE C: dyeComponent attached to crane (Step 6)
        if (attachedObj.transform == dyeComponent &&
            currentState == DieProcessState.DyeComponentOnCrane)
        {
            Debug.Log("Crane picked up dyeComponent.");
            craneSocket.attachTransform = attachPointForDyeComponent;
            currentState = DieProcessState.DyeComponentCleaning;
        }
    }

    // Called when oldDie touches tableSocket (Step 5)
    public void OnOldDieTouchedTable(HoverEnterEventArgs args)
    {
        Debug.Log($"[OnOldDieTouchedTable] FIRED! State: {currentState}");

        if (currentState != DieProcessState.OldDieOnCrane) return;

        Debug.Log("OldDie touched table — releasing from crane, attaching to table.");

        ForceReleaseSocket(craneSocket);

        AttachDieToSocket(oldDie, tableSocket);

        currentState = DieProcessState.DyeComponentOnCrane;

        // Enable DyeComponent physics so crane can pick it up
        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
            rbDye.isKinematic = false;

        SetSocketLayer(dyeComponentSocket, "Locked");
        SetSocketLayer(craneSocket, "DYE-COMPONENT");

        Debug.Log("State → DyeComponentOnCrane. Crane will auto-pick DyeComponent.");
    }

    // Called when oldDie touches trolleySocket (Step 10)
    public void OnOldDieTouchedTrolley(HoverEnterEventArgs args)
    {
        Debug.Log($"[OnOldDieTouchedTrolley] FIRED! State: {currentState}");

        if (currentState != DieProcessState.OldDieBackOnCrane) return;

        Debug.Log("OldDie touched trolley — releasing from crane, attaching to trolley.");

        ForceReleaseSocket(craneSocket);

        AttachDieToSocket(oldDie, trolleySocket);

        currentState = DieProcessState.OldDieBackOnTrolley;

        SetSocketLayer(craneSocket, "Locked");

        Debug.Log("State → OldDieBackOnTrolley. Press Down → move trolley to tile 6.");
    }

    // ─────────────────────────────────────────────
    // CALLED BY AIR GUN SCRIPT
    // ─────────────────────────────────────────────

    public void OnAirGunCleaningComplete()
    {
        if (currentState != DieProcessState.DyeComponentCleaning)
        {
            Debug.LogWarning("Air gun called but state is not DyeComponentCleaning.");
            return;
        }

        Debug.Log("Cleaning complete — showing inspection UI.");

        currentState = DieProcessState.DyeComponentInspection;

        if (inspectionUI != null)
            inspectionUI.SetActive(true);
    }

    // ─────────────────────────────────────────────
    // CALLED BY UI YES BUTTON
    // ─────────────────────────────────────────────

    public void OnInspectionYes()
    {
        if (currentState != DieProcessState.DyeComponentInspection)
        {
            Debug.LogWarning("Inspection Yes called but state is not DyeComponentInspection.");
            return;
        }

        Debug.Log("Inspection passed.");

        if (inspectionUI != null)
            inspectionUI.SetActive(false);

        SetSocketLayer(dyeComponentSocket, "DYE-COMPONENT");

        currentState = DieProcessState.DyeComponentOnSocket;
        Debug.Log("State → DyeComponentOnSocket. Place dyeComponent on its socket via crane.");
    }

    // ─────────────────────────────────────────────
    // DyeComponentSocket hover → release crane
    // ─────────────────────────────────────────────

    private void OnDyeComponentSocketHover(HoverEnterEventArgs args)
    {
        if (currentState != DieProcessState.DyeComponentOnSocket) return;

        Debug.Log("DyeComponentSocket hover — releasing crane so component can snap.");

        ForceReleaseSocket(craneSocket);

        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
            rbDye.isKinematic = false;

        SetSocketLayer(craneSocket, "OLD-DYE");

        Debug.Log("Crane ready — bring oldDie from table to trolley.");
    }

    // ─────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────

    private void ForceReleaseSocket(XRSocketInteractor socket)
    {
        if (socket == null) return;
        if (socket.hasSelection)
        {
            var interactable = socket.firstInteractableSelected;
            socket.interactionManager.SelectExit(socket, interactable);
            Debug.Log($"Force released from {socket.name}");
        }
    }

    private void FreezeDie(Transform obj)
    {
        if (obj == null) return;

        var grab = obj.GetComponent<XRGrabInteractable>();
        if (grab != null)
            grab.enabled = false;

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    private void AttachDieToSocket(Transform obj, XRSocketInteractor socket)
    {
        FreezeDie(obj);
        obj.SetParent(null, true);

        obj.position = socket.attachTransform.position;
        obj.rotation = socket.attachTransform.rotation;

        if (obj == oldDie)
        {
            _oldDieFollowSocket = socket;
            _oldDieOffset = Vector3.zero;
            _oldDieFollowing = true;
        }

        Debug.Log($"[AttachDieToSocket] {obj.name} → {socket.name} | pos: {obj.position}");
    }

    private void SetSocketLayer(XRSocketInteractor socket, string layerName)
    {
        if (socket == null) return;
        socket.interactionLayers = InteractionLayerMask.GetMask(layerName);
    }

    private void ForceAttachToCrane(Transform obj)
    {
        var grab = obj.GetComponent<XRGrabInteractable>();
        if (grab == null)
        {
            Debug.LogWarning($"{obj.name} has no XRGrabInteractable.");
            return;
        }

        var interactionManager = craneSocket.interactionManager;
        if (interactionManager == null)
        {
            Debug.LogWarning("craneSocket has no interactionManager.");
            return;
        }

        interactionManager.SelectEnter(craneSocket, (IXRSelectInteractable)grab);

        Debug.Log($"Force attached {obj.name} to craneSocket.");
    }

    private IEnumerator Rotate90Y(Transform target)
    {
        if (target == oldDie) _oldDieFollowing = false;

        Quaternion startRot = target.rotation;
        Quaternion endRot = startRot * Quaternion.Euler(0f, 90f, 0f);

        float elapsed = 0f;

        while (elapsed < rotateDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / rotateDuration);
            target.rotation = Quaternion.Slerp(startRot, endRot, t);
            yield return null;
        }

        target.rotation = endRot;
    }

   private IEnumerator MoveAlongZ(Transform target)
{
    if (target == oldDie) _oldDieFollowing = false;

    Vector3 startPos = target.position;
    Vector3 endPos = startPos + target.forward * moveDistance;

    float elapsed = 0f;

    while (elapsed < rotateDuration)
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / rotateDuration);
        float smoothT = Mathf.SmoothStep(0f, 1f, t); // ease-in-out
        target.position = Vector3.Lerp(startPos, endPos, smoothT);
        yield return null;
    }

    target.position = endPos;
}

}




// using UnityEngine;
// using System.Collections;
// using UnityEngine.XR.Interaction.Toolkit.Interactors;
// using UnityEngine.XR.Interaction.Toolkit.Interactables;
// using UnityEngine.XR.Interaction.Toolkit;

// public class DieTransferManager : MonoBehaviour
// {
//     public enum DieProcessState
//     {
//         Idle,
//         OldDieInMachine,
//         OldDieOnTrolley,
//         OldDieOnTrolleyWaitingCrane,
//         OldDieOnCrane,
//         OldDieOnTable,
//         DyeComponentOnCrane,
//         DyeComponentCleaning,
//         DyeComponentInspection,
//         DyeComponentOnSocket,
//         OldDieBackOnCrane,
//         OldDieBackOnTrolley,
//         OldDieInMachineAgain
//     }

//     [Header("Current State")]
//     public DieProcessState currentState = DieProcessState.OldDieInMachine;

//     [Header("Die References")]
//     public Transform oldDie;
//     public Transform dyeComponent;

//     [Header("Sockets")]
//     public XRSocketInteractor machineSocket;
//     public XRSocketInteractor trolleySocket;
//     public XRSocketInteractor tableSocket;
//     public XRSocketInteractor craneSocket;
//     public XRSocketInteractor dyeComponentSocket;

//     [Header("Trolley")]
//     public XRTrolleyTileMover trolleyMover;

//     [Header("Handle")]
//     public XRGrabInteractable trolleyHandle;
//     public XRSocketInteractor handleSocket;

//     [Header("UI")]
//     public GameObject inspectionUI;

//     [Header("Crane Proximity")]
//     public float craneAttachDistance = 2.6f;

//     [Header("Crane Attach Points")]
//     public Transform attachPointForDye;
//     public Transform attachPointForDyeComponent;

//     private bool isBusy = false;

//     private XRSocketInteractor _oldDieFollowSocket;
//     private bool _oldDieFollowing = false;
//     private Vector3 _oldDieOffset = Vector3.zero;

//     private bool _waitingForHandle = false;
//     private System.Action _onHandleGrabbed;

//     // ─────────────────────────────────────────────
//     // INIT
//     // ─────────────────────────────────────────────

//     private void Start()
//     {
//         var interactionManager = FindFirstObjectByType<XRInteractionManager>();

//         if (craneSocket != null && craneSocket.interactionManager == null)
//             craneSocket.interactionManager = interactionManager;

//         var oldDieGrab = oldDie.GetComponent<XRGrabInteractable>();
//         if (oldDieGrab != null && oldDieGrab.interactionManager == null)
//             oldDieGrab.interactionManager = interactionManager;

//         var dyeComponentGrab = dyeComponent.GetComponent<XRGrabInteractable>();
//         if (dyeComponentGrab != null && dyeComponentGrab.interactionManager == null)
//             dyeComponentGrab.interactionManager = interactionManager;

//         if (machineSocket != null && machineSocket.interactionManager == null)
//             machineSocket.interactionManager = interactionManager;

//         if (trolleySocket != null && trolleySocket.interactionManager == null)
//             trolleySocket.interactionManager = interactionManager;

//         if (tableSocket != null && tableSocket.interactionManager == null)
//             tableSocket.interactionManager = interactionManager;

//         if (dyeComponentSocket != null && dyeComponentSocket.interactionManager == null)
//             dyeComponentSocket.interactionManager = interactionManager;

//         FreezeDie(oldDie);

//         // DyeComponent — kinematic at start, physics disabled
//         Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
//         if (rbDye != null)
//         {
//             rbDye.linearVelocity = Vector3.zero;
//             rbDye.angularVelocity = Vector3.zero;
//             rbDye.isKinematic = true;
//             rbDye.useGravity = false;
//         }

//         _oldDieFollowing = false;

//         if (inspectionUI != null)
//             inspectionUI.SetActive(false);

//         // Crane socket locked at start
//         SetSocketLayer(craneSocket, "Locked");

//         // Handle events
//         if (trolleyHandle != null)
//             trolleyHandle.selectEntered.AddListener(OnHandleGrabbed);

//         if (handleSocket != null)
//             handleSocket.selectEntered.AddListener(OnHandleSnapped);

//         // Crane socket event
//         if (craneSocket != null)
//             craneSocket.selectEntered.AddListener(OnCraneSocketAttached);

//         // DyeComponentSocket hover event
//         if (dyeComponentSocket != null)
//             dyeComponentSocket.hoverEntered.AddListener(OnDyeComponentSocketHover);

//         Debug.Log($"oldDie start position: {oldDie.position}");
//         Debug.Log($"dyeComponent start position: {dyeComponent.position}");
//     }

//     private void Update()
//     {
//         // Step 4: Crane picks up Die from trolley (auto — no button press)
//         // Step 4: Crane picks up Die from trolley
//         if (currentState == DieProcessState.OldDieOnTrolleyWaitingCrane)
//         {
//             float dist = Vector3.Distance(craneSocket.attachTransform.position, oldDie.position);

//             if (dist <= craneAttachDistance && !craneSocket.hasSelection)
//             {
//                 Debug.Log($"Crane threshold reached ({dist}) — attaching Dye from trolley.");

//                 // State pehle change karo
//                 currentState = DieProcessState.OldDieOnCrane;

//                 ForceReleaseSocket(trolleySocket);
//                 craneSocket.attachTransform = attachPointForDye;
//                 ForceAttachToCrane(oldDie);

//                 // Table socket enable karo
//                 SetSocketLayer(tableSocket, "OLD-DYE");
//             }
//         }

//         // Step 6: Crane picks up DyeComponent from table (auto — no button press)
//         if (currentState == DieProcessState.DyeComponentOnCrane)
//         {
//             float dist = Vector3.Distance(craneSocket.attachTransform.position, dyeComponent.position);

//             if (dist <= craneAttachDistance && !craneSocket.hasSelection)
//             {
//                 Debug.Log($"Crane threshold reached ({dist}) — attaching DyeComponent.");
//                 craneSocket.attachTransform = attachPointForDyeComponent;
//                 ForceAttachToCrane(dyeComponent);
//             }
//         }

//         // Step 10: Crane picks up Die from table
//         if (currentState == DieProcessState.DyeComponentOnSocket)
//         {
//             float dist = Vector3.Distance(craneSocket.attachTransform.position, oldDie.position);

//             if (dist <= craneAttachDistance && !craneSocket.hasSelection)
//             {
//                 Debug.Log($"Crane threshold reached ({dist}) — attaching Dye from table.");

//                 currentState = DieProcessState.OldDieBackOnCrane;

//                 ForceReleaseSocket(tableSocket);
//                 craneSocket.attachTransform = attachPointForDye;

//                 // Freeze oldDie grab enable karo
//                 var grab = oldDie.GetComponent<XRGrabInteractable>();
//                 if (grab != null)
//                 {
//                     grab.enabled = true;
//                     Debug.Log($"oldDie grab enabled: {grab.enabled}");
//                 }

//                 Rigidbody rb = oldDie.GetComponent<Rigidbody>();
//                 if (rb != null)
//                 {
//                     rb.isKinematic = false;
//                     Debug.Log($"oldDie isKinematic: {rb.isKinematic}");
//                 }

//                 ForceAttachToCrane(oldDie);

//                 SetSocketLayer(trolleySocket, "OLD-DYE");
//             }
//         }
//     }

//     private void LateUpdate()
//     {
//         if (_oldDieFollowing && _oldDieFollowSocket != null)
//         {
//             oldDie.position = _oldDieFollowSocket.attachTransform.position + _oldDieOffset;
//             oldDie.rotation = _oldDieFollowSocket.attachTransform.rotation;
//         }
//     }

//     // ─────────────────────────────────────────────
//     // HANDLE EVENTS
//     // ─────────────────────────────────────────────

//     private void OnHandleGrabbed(SelectEnterEventArgs args)
//     {
//         if (!_waitingForHandle) return;

//         Debug.Log("Handle grabbed — executing action.");
//         _onHandleGrabbed?.Invoke();
//         _waitingForHandle = false;
//     }

//     private void OnHandleSnapped(SelectEnterEventArgs args)
//     {
//         Debug.Log("Handle snapped back to socket.");
//     }

//     // ─────────────────────────────────────────────
//     // BUTTON CALLS
//     // ─────────────────────────────────────────────

//     public void LiftUp()
//     {
//         Debug.Log($"LiftUp — isBusy: {isBusy} | State: {currentState} | Tile: {trolleyMover.CurrentTileIndex}");

//         if (isBusy) return;

//         switch (currentState)
//         {
//             // STEP 2: Machine → Trolley (handle-driven)
//             case DieProcessState.OldDieInMachine:
//                 if (trolleyMover.CurrentTileIndex == 6)
//                 {
//                     _waitingForHandle = true;
//                     _onHandleGrabbed = () => StartCoroutine(OldDie_MachineToTrolley());
//                     Debug.Log("Waiting for handle grab — OldDie_MachineToTrolley");
//                 }
//                 else
//                     Debug.LogWarning($"Trolley must be at tile 6. Currently: {trolleyMover.CurrentTileIndex}");
//                 break;

//             // STEP 12: Trolley → Machine (handle-driven)
//             case DieProcessState.OldDieBackOnTrolley:
//                 if (trolleyMover.CurrentTileIndex == 6)
//                 {
//                     _waitingForHandle = true;
//                     _onHandleGrabbed = () => StartCoroutine(OldDie_TrolleyToMachine());
//                     Debug.Log("Waiting for handle grab — OldDie_TrolleyToMachine");
//                 }
//                 else
//                     Debug.LogWarning($"Trolley must be at tile 6. Currently: {trolleyMover.CurrentTileIndex}");
//                 break;

//             default:
//                 Debug.LogWarning($"LiftUp not valid in state: {currentState}");
//                 break;
//         }
//     }

//     public void LiftDown()
//     {
//         if (isBusy) return;
//         Debug.Log($"Lift Down — state: {currentState}");
//     }

//     // ─────────────────────────────────────────────
//     // CALLED BY XRTrolleyTileMover
//     // ─────────────────────────────────────────────

//     // Called when trolley reaches tile 0
//     public void OnTrolleyReachedTile0()
//     {
//         if (currentState != DieProcessState.OldDieOnTrolley) return;

//         Debug.Log("Trolley reached tile 0 — enabling crane pickup automatically.");

//         currentState = DieProcessState.OldDieOnTrolleyWaitingCrane;

//         // Enable oldDie grab so crane can pick it up
//         var grab = oldDie.GetComponent<XRGrabInteractable>();
//         if (grab != null)
//             grab.enabled = true;

//         Rigidbody rb = oldDie.GetComponent<Rigidbody>();
//         if (rb != null)
//             rb.isKinematic = false;

//         SetSocketLayer(craneSocket, "OLD-DYE");

//         Debug.Log("Crane ready — bring crane near Dye to auto-attach.");
//     }

//     // ─────────────────────────────────────────────
//     // COROUTINES (Handle-driven)
//     // ─────────────────────────────────────────────

//     // STEP 2: Machine → Trolley (tile 6)
//     private IEnumerator OldDie_MachineToTrolley()
//     {
//         isBusy = true;

//         _oldDieFollowing = false;
//         _oldDieFollowSocket = null;

//         ForceReleaseSocket(machineSocket);

//         yield return null;

//         SetSocketLayer(trolleySocket, "OLD-DYE");

//         AttachDieToSocket(oldDie, trolleySocket);

//         currentState = DieProcessState.OldDieOnTrolley;
//         Debug.Log("State → OldDieOnTrolley. Press Down → move trolley to tile 0.");

//         isBusy = false;
//     }

//     // STEP 12: Trolley → Machine (tile 6)
//     private IEnumerator OldDie_TrolleyToMachine()
//     {
//         isBusy = true;

//         _oldDieFollowing = false;
//         _oldDieFollowSocket = null;

//         ForceReleaseSocket(trolleySocket);

//         yield return null;

//         SetSocketLayer(machineSocket, "OLD-DYE");

//         AttachDieToSocket(oldDie, machineSocket);

//         currentState = DieProcessState.OldDieInMachineAgain;
//         Debug.Log("State → OldDieInMachineAgain. Process complete!");

//         isBusy = false;
//     }

//     // ─────────────────────────────────────────────
//     // CRANE SOCKET EVENTS
//     // ─────────────────────────────────────────────
//     private void OnCraneSocketAttached(SelectEnterEventArgs args)
//     {
//         GameObject attachedObj = args.interactableObject.transform.gameObject;

//         Debug.Log($"[OnCraneSocketAttached] FIRED! Object: {attachedObj.name} | State: {currentState}");

//         // CASE C: dyeComponent attached to crane (Step 6)
//         if (attachedObj.transform == dyeComponent &&
//             currentState == DieProcessState.DyeComponentOnCrane)
//         {
//             Debug.Log("Crane picked up dyeComponent.");
//             craneSocket.attachTransform = attachPointForDyeComponent;
//             currentState = DieProcessState.DyeComponentCleaning;
//         }
//     }

//     // Called when oldDie touches tableSocket (Step 5)
//     public void OnOldDieTouchedTable(HoverEnterEventArgs args)
//     {
//         Debug.Log($"[OnOldDieTouchedTable] FIRED! State: {currentState}");

//         if (currentState != DieProcessState.OldDieOnCrane) return;

//         Debug.Log("OldDie touched table — releasing from crane, attaching to table.");

//         ForceReleaseSocket(craneSocket);

//         AttachDieToSocket(oldDie, tableSocket);

//         currentState = DieProcessState.DyeComponentOnCrane;

//         // Enable DyeComponent physics so crane can pick it up
//         Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
//         if (rbDye != null)
//             rbDye.isKinematic = false;

//         SetSocketLayer(dyeComponentSocket, "Locked");
//         SetSocketLayer(craneSocket, "DYE-COMPONENT");

//         Debug.Log("State → DyeComponentOnCrane. Crane will auto-pick DyeComponent.");
//     }

//     // Called when oldDie touches trolleySocket (Step 10)
//     public void OnOldDieTouchedTrolley(HoverEnterEventArgs args)
//     {
//         Debug.Log($"[OnOldDieTouchedTrolley] FIRED! State: {currentState}");

//         if (currentState != DieProcessState.OldDieBackOnCrane) return;

//         Debug.Log("OldDie touched trolley — releasing from crane, attaching to trolley.");

//         ForceReleaseSocket(craneSocket);

//         AttachDieToSocket(oldDie, trolleySocket);

//         currentState = DieProcessState.OldDieBackOnTrolley;

//         SetSocketLayer(craneSocket, "Locked");

//         Debug.Log("State → OldDieBackOnTrolley. Press Down → move trolley to tile 6.");
//     }

//     // ─────────────────────────────────────────────
//     // CALLED BY AIR GUN SCRIPT
//     // ─────────────────────────────────────────────

//     public void OnAirGunCleaningComplete()
//     {
//         if (currentState != DieProcessState.DyeComponentCleaning)
//         {
//             Debug.LogWarning("Air gun called but state is not DyeComponentCleaning.");
//             return;
//         }

//         Debug.Log("Cleaning complete — showing inspection UI.");

//         currentState = DieProcessState.DyeComponentInspection;

//         if (inspectionUI != null)
//             inspectionUI.SetActive(true);
//     }

//     // ─────────────────────────────────────────────
//     // CALLED BY UI YES BUTTON
//     // ─────────────────────────────────────────────

//     public void OnInspectionYes()
//     {
//         if (currentState != DieProcessState.DyeComponentInspection)
//         {
//             Debug.LogWarning("Inspection Yes called but state is not DyeComponentInspection.");
//             return;
//         }

//         Debug.Log("Inspection passed.");

//         if (inspectionUI != null)
//             inspectionUI.SetActive(false);

//         SetSocketLayer(dyeComponentSocket, "DYE-COMPONENT");

//         currentState = DieProcessState.DyeComponentOnSocket;
//         Debug.Log("State → DyeComponentOnSocket. Place dyeComponent on its socket via crane.");
//     }

//     // ─────────────────────────────────────────────
//     // DyeComponentSocket hover → release crane
//     // ─────────────────────────────────────────────

//     private void OnDyeComponentSocketHover(HoverEnterEventArgs args)
//     {
//         if (currentState != DieProcessState.DyeComponentOnSocket) return;

//         Debug.Log("DyeComponentSocket hover — releasing crane so component can snap.");

//         ForceReleaseSocket(craneSocket);

//         Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
//         if (rbDye != null)
//             rbDye.isKinematic = false;

//         SetSocketLayer(craneSocket, "OLD-DYE");

//         Debug.Log("Crane ready — bring oldDie from table to trolley.");
//     }

//     // ─────────────────────────────────────────────
//     // HELPERS
//     // ─────────────────────────────────────────────

//     private void ForceReleaseSocket(XRSocketInteractor socket)
//     {
//         if (socket == null) return;
//         if (socket.hasSelection)
//         {
//             var interactable = socket.firstInteractableSelected;
//             socket.interactionManager.SelectExit(socket, interactable);
//             Debug.Log($"Force released from {socket.name}");
//         }
//     }

//     private void FreezeDie(Transform obj)
//     {
//         if (obj == null) return;

//         var grab = obj.GetComponent<XRGrabInteractable>();
//         if (grab != null)
//             grab.enabled = false;

//         Rigidbody rb = obj.GetComponent<Rigidbody>();
//         if (rb != null)
//         {
//             rb.linearVelocity = Vector3.zero;
//             rb.angularVelocity = Vector3.zero;
//             rb.isKinematic = true;
//             rb.useGravity = false;
//         }
//     }

//     private void AttachDieToSocket(Transform obj, XRSocketInteractor socket)
//     {
//         FreezeDie(obj);
//         obj.SetParent(null, true);

//         obj.position = socket.attachTransform.position;
//         obj.rotation = socket.attachTransform.rotation;

//         if (obj == oldDie)
//         {
//             _oldDieFollowSocket = socket;
//             _oldDieOffset = Vector3.zero;
//             _oldDieFollowing = true;
//         }

//         Debug.Log($"[AttachDieToSocket] {obj.name} → {socket.name} | pos: {obj.position}");
//     }

//     private void SetSocketLayer(XRSocketInteractor socket, string layerName)
//     {
//         if (socket == null) return;
//         socket.interactionLayers = InteractionLayerMask.GetMask(layerName);
//     }

//     private void ForceAttachToCrane(Transform obj)
//     {
//         var grab = obj.GetComponent<XRGrabInteractable>();
//         if (grab == null)
//         {
//             Debug.LogWarning($"{obj.name} has no XRGrabInteractable.");
//             return;
//         }

//         var interactionManager = craneSocket.interactionManager;
//         if (interactionManager == null)
//         {
//             Debug.LogWarning("craneSocket has no interactionManager.");
//             return;
//         }

//         interactionManager.SelectEnter(craneSocket, (IXRSelectInteractable)grab);

//         Debug.Log($"Force attached {obj.name} to craneSocket.");
//     }
// }