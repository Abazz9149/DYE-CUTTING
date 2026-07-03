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

    public GameObject DyeMesh;
    [Header("UI")]
    public GameObject inspectionUI;

    [Header("Animation")]
    public float rotateDuration = 1f;


    [Header("Crane Proximity")]
    public float craneAttachDistance = 2.6f;

    private bool isBusy = false;

    private XRSocketInteractor _oldDieFollowSocket;
    private bool _oldDieFollowing = false;
    private Vector3 _oldDieOffset = Vector3.zero;

    private bool _waitingForHandle = false;
    private System.Action _onHandleGrabbed;

    [Header("Crane Attach Points")]
    public Transform attachPointForDye;
    public Transform attachPointForDyeComponent;

    // ─────────────────────────────────────────────
    // INIT
    // ─────────────────────────────────────────────

    private void Start()
    {
        var interactionManager = FindFirstObjectByType<XRInteractionManager>();

        if (craneSocket != null && craneSocket.interactionManager == null)
        {
            craneSocket.interactionManager = interactionManager;
            Debug.Log("craneSocket interactionManager auto-assigned.");
        }

        var oldDieGrab = oldDie.GetComponent<XRGrabInteractable>();
        if (oldDieGrab != null && oldDieGrab.interactionManager == null)
        {
            oldDieGrab.interactionManager = interactionManager;
            Debug.Log("oldDie XRGrabInteractable interactionManager auto-assigned.");
        }

        var dyeComponentGrab = dyeComponent.GetComponent<XRGrabInteractable>();
        if (dyeComponentGrab != null && dyeComponentGrab.interactionManager == null)
        {
            dyeComponentGrab.interactionManager = interactionManager;
            Debug.Log("dyeComponent XRGrabInteractable interactionManager auto-assigned.");
        }

        if (machineSocket != null && machineSocket.interactionManager == null)
            machineSocket.interactionManager = interactionManager;

        if (trolleySocket != null && trolleySocket.interactionManager == null)
            trolleySocket.interactionManager = interactionManager;

        if (tableSocket != null && tableSocket.interactionManager == null)
            tableSocket.interactionManager = interactionManager;

        if (dyeComponentSocket != null && dyeComponentSocket.interactionManager == null)
            dyeComponentSocket.interactionManager = interactionManager;

        FreezeDie(oldDie);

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

        SetSocketLayer(craneSocket, "Locked");

        if (trolleyHandle != null)
            trolleyHandle.selectEntered.AddListener(OnHandleGrabbed);

        if (handleSocket != null)
            handleSocket.selectEntered.AddListener(OnHandleSnapped);

        if (craneSocket != null)
            craneSocket.selectEntered.AddListener(OnCraneSocketAttached);

        if (dyeComponentSocket != null)
            dyeComponentSocket.hoverEntered.AddListener(OnDyeComponentSocketAttached);

        Debug.Log($"oldDie start position: {oldDie.position}");
        Debug.Log($"dyeComponent start position: {dyeComponent.position}");
    }

    private void Update()
    {
        if (currentState == DieProcessState.OldDieOnTrolleyWaitingCrane)
        {
            float dist = Vector3.Distance(craneSocket.attachTransform.position, oldDie.position);

            if (dist <= craneAttachDistance && !craneSocket.hasSelection)
            {
                Debug.Log($"Crane reached threshold distance ({dist}) — force attaching Dye.");

                // Release oldDie from trolley FIRST
                ForceReleaseSocket(trolleySocket);

                ForceAttachToCraneSocket(oldDie);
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

            // STEP 4: Trolley at tile 0 → enable crane pickup
            case DieProcessState.OldDieOnTrolley:
                if (trolleyMover.CurrentTileIndex == 0)
                {
                    Debug.Log("Die sits on trolley. Bring crane to pick it up.");
                    currentState = DieProcessState.OldDieOnTrolleyWaitingCrane;

                    var grab = oldDie.GetComponent<XRGrabInteractable>();
                    if (grab != null)
                        grab.enabled = true;

                    Rigidbody rb = oldDie.GetComponent<Rigidbody>();
                    if (rb != null)
                        rb.isKinematic = false;

                    SetSocketLayer(craneSocket, "OLD-DYE");
                }
                else
                    Debug.LogWarning($"Trolley must be at tile 0. Currently: {trolleyMover.CurrentTileIndex}");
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
    // COROUTINES (Handle-driven)
    // ─────────────────────────────────────────────

    private IEnumerator OldDie_MachineToTrolley()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(machineSocket);

        yield return null;

        SetSocketLayer(trolleySocket, "OLD-DYE");

        yield return Rotate90Y(oldDie);

        AttachDieToSocket(oldDie, trolleySocket);

        currentState = DieProcessState.OldDieOnTrolley;
        Debug.Log("State → OldDieOnTrolley. Press Down → move trolley to tile 0.");

        isBusy = false;
    }

    private IEnumerator OldDie_TrolleyToMachine()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(trolleySocket);

        yield return null;

        SetSocketLayer(machineSocket, "OLD-DYE");

        yield return Rotate90Y(oldDie);
        trolleySocket.gameObject.SetActive(false);
        AttachDieToSocket(oldDie, machineSocket);

        currentState = DieProcessState.OldDieInMachineAgain;
        Debug.Log("State → OldDieInMachineAgain. Process complete!");

        isBusy = false;
    }

    // ─────────────────────────────────────────────
    // CRANE SOCKET EVENTS (Strips) — oldDie AND dyeComponent
    // ─────────────────────────────────────────────

    private void OnCraneSocketAttached(SelectEnterEventArgs args)
    {
        GameObject attachedObj = args.interactableObject.transform.gameObject;

        Debug.Log($"[OnCraneSocketAttached] FIRED! Object: {attachedObj.name} | State: {currentState}");

        // CASE A: oldDie attached to crane from trolley (Step 5)
        if (attachedObj.transform == oldDie && currentState == DieProcessState.OldDieOnTrolleyWaitingCrane)
        {
            Debug.Log("Crane picked up oldDie from trolley.");

            // Switch attach point to Dye's point
            craneSocket.attachTransform = attachPointForDye;

            _oldDieFollowing = false;
            _oldDieFollowSocket = null;

            ForceReleaseSocket(trolleySocket);

            currentState = DieProcessState.OldDieOnCrane;

            SetSocketLayer(tableSocket, "OLD-DYE");
        }
        // CASE B: oldDie attached to crane from table (Step 9)
        else if (attachedObj.transform == oldDie && currentState == DieProcessState.DyeComponentOnSocket)
        {
            Debug.Log("Crane picked up oldDie from table.");

            // Switch attach point to Dye's point
            craneSocket.attachTransform = attachPointForDye;

            _oldDieFollowing = false;
            _oldDieFollowSocket = null;

            ForceReleaseSocket(tableSocket);

            currentState = DieProcessState.OldDieBackOnCrane;

            SetSocketLayer(trolleySocket, "OLD-DYE");
        }
        // CASE C: dyeComponent attached to crane (Step 5, after die touches table)
        else if (attachedObj.transform == dyeComponent && currentState == DieProcessState.DyeComponentOnCrane)
        {
            Debug.Log("Crane picked up dyeComponent.");

            // Switch attach point to Dye-Component's point
            craneSocket.attachTransform = attachPointForDyeComponent;

            currentState = DieProcessState.DyeComponentCleaning;
        }
    }
    // Called when oldDie touches tableSocket while carried by crane (Step 6)
    public void OnOldDieTouchedTable(HoverEnterEventArgs args)
    {
        Debug.Log($"[OnOldDieTouchedTable] FIRED! State: {currentState}");

        if (currentState != DieProcessState.OldDieOnCrane) return;

        Debug.Log("OldDie touched table — releasing from crane, attaching to table.");

        ForceReleaseSocket(craneSocket);

        AttachDieToSocket(oldDie, tableSocket);

        currentState = DieProcessState.DyeComponentOnCrane;

        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
            rbDye.isKinematic = false;

        SetSocketLayer(dyeComponentSocket, "Locked");
        SetSocketLayer(craneSocket, "DYE-COMPONENT");

        Debug.Log("State → DyeComponentOnCrane. Crane will auto-pick dyeComponent.");
    }

    // Called when oldDie touches trolleySocket while carried by crane (Step 10)
    public void OnOldDieTouchedTrolley(HoverEnterEventArgs args)
    {
        if (currentState != DieProcessState.OldDieBackOnCrane) return;

        Debug.Log("OldDie touched trolley — releasing from crane, attaching to trolley.");

        ForceReleaseSocket(craneSocket);
        // craneSocket.gameObject.SetActive(false);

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

        Debug.Log("Inspection passed — bring dyeComponent to DyeComponentSocket via crane.");

        if (inspectionUI != null)
            inspectionUI.SetActive(false);

        SetSocketLayer(dyeComponentSocket, "DYE-COMPONENT");

        currentState = DieProcessState.DyeComponentOnSocket;
        Debug.Log("State → DyeComponentOnSocket. Place dyeComponent on its socket via crane.");
    }

    // ─────────────────────────────────────────────
    // DyeComponentSocket attach → enables oldDie pickup by crane (Step 9)
    // ─────────────────────────────────────────────

    private void OnDyeComponentSocketAttached(HoverEnterEventArgs args)
    {

        if (currentState != DieProcessState.DyeComponentOnSocket) return;

        Debug.Log("dyeComponent attached to DyeComponentSocket — releasing crane, enabling oldDie pickup.");

        ForceReleaseSocket(craneSocket);

        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
            rbDye.isKinematic = true;

        SetSocketLayer(craneSocket, "OLD-DYE");
        DyeMesh.gameObject.SetActive(true);
        dyeComponent.gameObject.SetActive(false);
        tableSocket.gameObject.SetActive(false);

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
        // FreezeDie(obj);
        // obj.SetParent(null, true);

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

    private void ForceAttachToCraneSocket(Transform obj)
    {
        var grab = obj.GetComponent<XRGrabInteractable>();
        if (grab == null)
        {
            Debug.LogWarning($"{obj.name} has no XRGrabInteractable — cannot force attach.");
            return;
        }

        Debug.Log($"grab.interactionManager: {grab.interactionManager}");
        Debug.Log($"craneSocket.interactionManager: {craneSocket.interactionManager}");
        Debug.Log($"Same manager: {grab.interactionManager == craneSocket.interactionManager}");

        var interactionManager = craneSocket.interactionManager;
        if (interactionManager == null)
        {
            Debug.LogWarning("craneSocket has no interactionManager assigned.");
            return;
        }

        interactionManager.SelectEnter(craneSocket, (IXRSelectInteractable)grab);

        Debug.Log($"After SelectEnter — craneSocket.hasSelection: {craneSocket.hasSelection}");
        Debug.Log($"After SelectEnter — grab.isSelected: {grab.isSelected}");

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
}