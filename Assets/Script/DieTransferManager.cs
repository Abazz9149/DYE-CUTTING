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
        OldDieOnTable,
        DyeComponentOnCrane,
        DyeComponentCleaning,
        DyeComponentInspection,
        DyeComponentOnSocket,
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

    [Header("UI")]
    public GameObject inspectionUI;

    [Header("Animation")]
    public float rotateDuration = 1f;

    private bool isBusy = false;

    // Follow system
    private XRSocketInteractor _oldDieFollowSocket;
    private bool _oldDieFollowing = false;
    private Vector3 _oldDieOffset = Vector3.zero;

    [Header("Handle")]
    public XRGrabInteractable trolleyHandle;
    public XRSocketInteractor handleSocket; // Hole 1

    private bool _waitingForHandle = false;
    private System.Action _onHandleGrabbed;

    // ─────────────────────────────────────────────
    // INIT
    // ─────────────────────────────────────────────

    private void Start()
    {
        FreezeDie(oldDie);
        trolleyHandle.selectEntered.AddListener(OnHandleGrabbed);
        handleSocket.selectEntered.AddListener(OnHandleSnapped);

        // Dye-Component — kinematic rakho, physics nahi chalegi
        // DyeComponentSocket mein snap raha
        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
        {
            rbDye.linearVelocity = Vector3.zero;
            rbDye.angularVelocity = Vector3.zero;
            rbDye.isKinematic = true; // Physics band
            rbDye.useGravity = false;
        }

        _oldDieFollowing = false;

        if (inspectionUI != null)
            inspectionUI.SetActive(false);

        // Crane socket layer set karo
        SetSocketLayer(craneSocket, "DYE-COMPONENT");

        // DyeComponentSocket layer mat badlo — rehne do DYE-COMPONENT pe
        // Dye-Component wahan snap raha hai already

        Debug.Log($"oldDie start position: {oldDie.position}");
        Debug.Log($"dyeComponent start position: {dyeComponent.position}");
    }

    private void LateUpdate()
    {
        if (_oldDieFollowing && _oldDieFollowSocket != null)
        {
            oldDie.position = _oldDieFollowSocket.attachTransform.position + _oldDieOffset;
            oldDie.rotation = _oldDieFollowSocket.attachTransform.rotation;
        }
    }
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
            // STEP 2: Trolley at tile 6 → old die to trolley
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

            case DieProcessState.OldDieOnTrolley:
                if (trolleyMover.CurrentTileIndex == 0)
                {
                    _waitingForHandle = true;
                    _onHandleGrabbed = () => StartCoroutine(OldDie_TrolleyToTable());
                    Debug.Log("Waiting for handle grab — OldDie_TrolleyToTable");
                }
                else
                    Debug.LogWarning($"Trolley must be at tile 0. Currently: {trolleyMover.CurrentTileIndex}");
                break;

            case DieProcessState.DyeComponentOnSocket:
                if (trolleyMover.CurrentTileIndex == 0)
                {
                    _waitingForHandle = true;
                    _onHandleGrabbed = () => StartCoroutine(OldDie_TableToTrolley());
                    Debug.Log("Waiting for handle grab — OldDie_TableToTrolley");
                }
                else
                    Debug.LogWarning($"Trolley must be at tile 0. Currently: {trolleyMover.CurrentTileIndex}");
                break;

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
        }
    }

    public void LiftDown()
    {
        if (isBusy) return;
        Debug.Log($"Lift Down — state: {currentState}");
    }

    // ─────────────────────────────────────────────
    // COROUTINES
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

        yield return Rotate90Y(oldDie);

        AttachDieToSocket(oldDie, trolleySocket);

        currentState = DieProcessState.OldDieOnTrolley;
        Debug.Log("State → OldDieOnTrolley. Press Down → move trolley to tile 0.");

        isBusy = false;
    }

    // STEP 4: Trolley → Table (tile 0)
    private IEnumerator OldDie_TrolleyToTable()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(trolleySocket);

        yield return null;

        SetSocketLayer(tableSocket, "OLD-DYE");

        yield return Rotate90Y(oldDie);

        AttachDieToSocket(oldDie, tableSocket);

        currentState = DieProcessState.DyeComponentOnCrane;
        Debug.Log("State → DyeComponentOnCrane. Move crane near Dye-Component.");

        isBusy = false;
    }

    // STEP 8: Table → Trolley after inspection (tile 0)
    private IEnumerator OldDie_TableToTrolley()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(tableSocket);

        yield return null;

        SetSocketLayer(trolleySocket, "OLD-DYE");

        yield return Rotate90Y(oldDie);

        AttachDieToSocket(oldDie, trolleySocket);

        currentState = DieProcessState.OldDieBackOnTrolley;
        Debug.Log("State → OldDieBackOnTrolley. Press Down → move trolley to tile 6.");

        isBusy = false;
    }

    // STEP 10: Trolley → Machine (tile 6)
    private IEnumerator OldDie_TrolleyToMachine()
    {
        isBusy = true;

        _oldDieFollowing = false;
        _oldDieFollowSocket = null;

        ForceReleaseSocket(trolleySocket);

        yield return null;

        SetSocketLayer(machineSocket, "OLD-DYE");

        yield return Rotate90Y(oldDie);

        AttachDieToSocket(oldDie, machineSocket);

        currentState = DieProcessState.OldDieInMachineAgain;
        Debug.Log("State → OldDieInMachineAgain. Process complete!");

        isBusy = false;
    }

    // ─────────────────────────────────────────────
    // CALLED BY CRANE SOCKET OnHoverEntered
    // ─────────────────────────────────────────────
    public void OnCraneHoverDyeComponent()
    {
        // Sirf DyeComponentOnCrane state mein kaam karo
        if (currentState != DieProcessState.DyeComponentOnCrane)
        {
            Debug.Log($"Crane hover ignored — state is {currentState}");
            return;
        }

        Debug.Log("Crane hovering — releasing DyeComponentSocket and enabling physics.");

        // Pehle Rigidbody kinematic false karo taaki crane snap kar sake
        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
        {
            rbDye.isKinematic = false;
            Debug.Log("DyeComponent physics enabled.");
        }

        // DyeComponentSocket se release karo
        if (dyeComponentSocket != null && dyeComponentSocket.hasSelection)
        {
            var interactable = dyeComponentSocket.firstInteractableSelected;
            dyeComponentSocket.interactionManager.SelectExit(dyeComponentSocket, interactable);
            Debug.Log("DyeComponentSocket released.");
        }

        // DyeComponentSocket band karo taaki dobara snap na kare
        SetSocketLayer(dyeComponentSocket, "Locked");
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
    // CALLED BY CRANE SOCKET OnSelectEntered
    // ─────────────────────────────────────────────

    public void OnDyeComponentAttachedToCrane()
    {
        if (currentState != DieProcessState.DyeComponentOnCrane)
        {
            Debug.LogWarning("Crane attach called but state is not DyeComponentOnCrane.");
            return;
        }

        currentState = DieProcessState.DyeComponentCleaning;
        Debug.Log("State → DyeComponentCleaning. Use air gun to clean.");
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

        if (inspectionUI != null)
            inspectionUI.SetActive(false);

        // Rigidbody wapas kinematic karo
        Rigidbody rbDye = dyeComponent.GetComponent<Rigidbody>();
        if (rbDye != null)
        {
            rbDye.isKinematic = false;
            rbDye.useGravity = false;
        }

        // DyeComponentSocket layer wapas enable karo
        SetSocketLayer(dyeComponentSocket, "DYE-COMPONENT");

        currentState = DieProcessState.DyeComponentOnSocket;
        Debug.Log("State → DyeComponentOnSocket. Attach dye component then press LiftUp.");
    }

    // CALLED BY DyeComponentSocket OnHoverEntered event
    public void OnDyeComponentSocketHover()
    {
        // Sirf DyeComponentOnSocket state mein kaam karo
        if (currentState != DieProcessState.DyeComponentOnSocket)
        {
            Debug.Log($"DyeComponentSocket hover ignored — state is {currentState}");
            return;
        }

        Debug.Log("DyeComponentSocket hovering — releasing Strips socket.");

        // Strips socket se release karo
        if (craneSocket != null && craneSocket.hasSelection)
        {
            var interactable = craneSocket.firstInteractableSelected;
            craneSocket.interactionManager.SelectExit(craneSocket, interactable);
            Debug.Log("Strips socket released.");
        }

        // Strips socket band karo taaki dobara snap na kare
        SetSocketLayer(craneSocket, "Locked");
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