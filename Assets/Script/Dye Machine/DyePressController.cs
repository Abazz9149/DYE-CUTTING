// using System.Collections;
// using TMPro;
// using UnityEngine;
// using UnityEngine.XR.Interaction.Toolkit;
// using UnityEngine.XR.Interaction.Toolkit.Interactables;
// using UnityEngine.XR.Interaction.Toolkit.Interactors;

// /// <summary>
// /// DyePressController — Dye Press Machine (XRI)
// ///
// /// SAME-DYE REUSE FLOW (only one physical dye object exists):
// /// ┌──────────────────────────────────────────────────────────────────────┐
// /// │ CYCLE 1                                                              │
// /// │  Both buttons pressed  →  IsDyeOn=true,  IsPushOn=true               │
// /// │  Animation plays...                                                  │
// /// │  Single button pressed →  IsPushOn=false (pusher retracts)          │
// /// │  Player manually removes the SAME dye from the socket                │
// /// │  Player re-inserts the SAME dye back into the socket                 │
// /// │  Socket event → forces IsDyeOn=true again (fresh cycle start)       │
// /// │                                                                      │
// /// │ CYCLE 2                                                              │
// /// │  Both buttons pressed  →  IsPushOn=true (IsDyeOn already true)      │
// /// │  Animation plays...                                                  │
// /// │  Single button pressed →  IsPushOn=false, IsDyeOn=false → full RESET│
// /// │  (Idle again — ready for another re-socket + Cycle 1)               │
// /// └──────────────────────────────────────────────────────────────────────┘
// ///
// /// INSPECTOR SETUP:
// ///  1. Attach this script to an empty GameObject (e.g. "DyePressController").
// ///  2. Assign all references in the Inspector.
// ///  3. Pusher Animator param: "IsPushOn" (bool)
// ///     Dye Animator param:    "IsDyeOn"  (bool)
// ///  4. Wire events via Inspector:
// ///     Dual Button A  → XRSimpleInteractable → Select Entered → OnDualButtonAPressed()
// ///     Dual Button B  → XRSimpleInteractable → Select Entered → OnDualButtonBPressed()
// ///     Single Button  → XRSimpleInteractable → Select Entered → OnSingleButtonPressed()
// ///     Dye Socket     → XRSocketInteractor   → Select Entered → OnDyeSocketed()
// ///  5. Only ONE dye object exists — it gets removed and re-socketed by the
// ///     player between cycles. OnDyeSocketed() always force-sets IsDyeOn=true
// ///     on select-enter, regardless of which/whose dye object it is.
// ///  6. Buttons and objects are NEVER hidden.
// /// </summary>
// public class DyePressController : MonoBehaviour
// {
//     // ──────────────────────────────────────────────
//     // Inspector References
//     // ──────────────────────────────────────────────

//     [Header("Animators")]
//     [Tooltip("Animator on the Pusher object.")]
//     public Animator pusherAnimator;

//     [Tooltip("Animator on the currently socketed Dye. Auto-updated when socketed.")]
//     public Animator dyeAnimator;

//     [Header("Buttons (always visible)")]
//     public XRSimpleInteractable dualButtonA;
//     public XRSimpleInteractable dualButtonB;
//     public XRSimpleInteractable singleButton;

//     [Header("Dye Socket")]
//     [Tooltip("XRSocketInteractor where player places the dye object.")]
//     public XRSocketInteractor dyeSocket;

//     [Header("UI")]
//     public TextMeshProUGUI statusText; // Optional: display current state for debugging

//     [Header("Timing")]
//     [Range(0.1f, 1.0f)]
//     [Tooltip("Window in seconds for both buttons to count as simultaneous.")]
//     public float simultaneousWindow = 0.3f;

//     [Tooltip("Animation cycle duration in seconds. Match your clip length.")]
//     public float animationDuration = 2.0f;

//     [Header("Same-Dye Reattach Detection")]
//     [Tooltip("Some external scripts (e.g. DieTransferManager) place the dye back onto the socket by directly setting transform.position instead of doing a real XRI Select — so selectEntered never fires. As a fallback, we poll the distance between the dye and the socket's attachTransform each frame while waiting, and treat it as 're-socketed' once it's within this distance.")]
//     public float reattachDetectionDistance = 0.05f;

//     [Header("Cleanup After Reattach")]
//     [Tooltip("Once the dye is confirmed back in the machine socket, DieTransferManager's job is done. Its LateUpdate() keeps forcibly snapping the dye's position/rotation back to the socket every frame (via _oldDieFollowing), which fights against any animation this controller drives. Assign DieTransferManager (and any other obstacle scripts/colliders) here — they get disabled automatically once re-socketing is detected. No need to edit those scripts.")]
//     public Behaviour[] obstaclesToDisableAfterReattach;

//     // ──────────────────────────────────────────────
//     // Animator Param Names
//     // ──────────────────────────────────────────────

//     private const string PARAM_IS_PUSH_ON = "IsPushOn";
//     private const string PARAM_IS_DYE_ON = "IsDyeOn";

//     // ──────────────────────────────────────────────
//     // State Machine
//     // ──────────────────────────────────────────────

//     private enum MachineState
//     {
//         Idle,               // Ready for Cycle 1
//         Animating,          // Cycle 1 animation running
//         WaitingForRemove,   // Cycle 1 done — single button retracts pusher
//         WaitingForNewDye,   // Pusher retracted — player removes & re-inserts same dye
//         DyeReplaced,        // Dye re-socketed (IsDyeOn=true again) — ready for Cycle 2
//         AnimatingSecond,    // Cycle 2 animation running
//         WaitingForReset     // Cycle 2 done — single button full-resets
//     }

//     private MachineState _state = MachineState.Idle;

//     // ──────────────────────────────────────────────
//     // Simultaneous Button Tracking
//     // ──────────────────────────────────────────────

//     private bool _buttonAPressed = false;
//     private bool _buttonBPressed = false;
//     private Coroutine _simultaneousCoroutine;

//     // ──────────────────────────────────────────────
//     // Lifecycle
//     // ──────────────────────────────────────────────

//     private void Start()
//     {
//         ValidateSetup();

//         if (dualButtonA != null) dualButtonA.selectEntered.AddListener(_ => OnDualButtonAPressed());
//         if (dualButtonB != null) dualButtonB.selectEntered.AddListener(_ => OnDualButtonBPressed());
//         if (singleButton != null) singleButton.selectEntered.AddListener(_ => OnSingleButtonPressed());
//         if (dyeSocket != null) dyeSocket.selectEntered.AddListener(OnDyeSocketed);
//     }

//     private void OnDestroy()
//     {
//         if (dualButtonA != null) dualButtonA.selectEntered.RemoveAllListeners();
//         if (dualButtonB != null) dualButtonB.selectEntered.RemoveAllListeners();
//         if (singleButton != null) singleButton.selectEntered.RemoveAllListeners();
//         if (dyeSocket != null) dyeSocket.selectEntered.RemoveAllListeners();
//     }

//     private void Update()
//     {
//         // FALLBACK: some external flows (e.g. DieTransferManager.AttachDieToSocket)
//         // re-place the dye onto the socket by directly writing transform.position,
//         // never going through interactionManager.SelectEnter — so dyeSocket's
//         // selectEntered event never fires and we'd get stuck in WaitingForNewDye
//         // forever. Poll distance instead, same pattern DieTransferManager itself
//         // uses for its crane pickup checks.
//         if (_state == MachineState.WaitingForNewDye && dyeAnimator != null && dyeSocket != null && dyeSocket.attachTransform != null)
//         {
//             float dist = Vector3.Distance(dyeAnimator.transform.position, dyeSocket.attachTransform.position);
//             if (dist <= reattachDetectionDistance)
//             {
//                 Debug.Log($"[DyePress] Dye detected back at socket via position check (dist: {dist:F3}).");
//                 ProcessDyeResocketed();
//             }
//         }
//     }

//     // ──────────────────────────────────────────────
//     // Dual Button Logic
//     // ──────────────────────────────────────────────

//     public void OnDualButtonAPressed()
//     {
//         if (_state != MachineState.Idle && _state != MachineState.DyeReplaced)
//         {
//             Debug.Log($"[DyePress] Dual A ignored — state: {_state}");
//             return;
//         }
//         _buttonAPressed = true;
//         TryStartSimultaneousCheck();
//     }

//     public void OnDualButtonBPressed()
//     {
//         if (_state != MachineState.Idle && _state != MachineState.DyeReplaced)
//         {
//             Debug.Log($"[DyePress] Dual B ignored — state: {_state}");
//             return;
//         }
//         _buttonBPressed = true;
//         TryStartSimultaneousCheck();
//     }

//     private void TryStartSimultaneousCheck()
//     {
//         if (_simultaneousCoroutine == null)
//             _simultaneousCoroutine = StartCoroutine(SimultaneousCheckCoroutine());
//     }

//     private IEnumerator SimultaneousCheckCoroutine()
//     {
//         yield return new WaitForSeconds(simultaneousWindow);

//         if (_buttonAPressed && _buttonBPressed)
//         {
//             OnBothButtonsPressed();
//             _buttonAPressed = false;
//             _buttonBPressed = false;
//         }
//         else
//             Debug.Log("[DyePress] Not simultaneous — ignoring.");

//         // _buttonAPressed = false;
//         // _buttonBPressed = false;
//         _simultaneousCoroutine = null;
//     }

//     // ──────────────────────────────────────────────
//     // Core State Transitions
//     // ──────────────────────────────────────────────

//     private void OnBothButtonsPressed()
//     {
//         if (_state == MachineState.Idle)
//         {
//             // ── CYCLE 1 ──
//             Debug.Log("[DyePress] CYCLE 1 — IsDyeOn=true, IsPushOn=true");
//             _state = MachineState.Animating;
//             if (statusText != null) statusText.text = "Cycle 1 running";

//             SetDyeOn(true);
//             SetPushOn(true);

//             StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForRemove));
//         }
//         else if (_state == MachineState.DyeReplaced)
//         {
//             // ── CYCLE 2 ──
//             // Dye was just re-socketed and forced IsDyeOn=true — only push it now.
//             Debug.Log("[DyePress] CYCLE 2 — IsPushOn=true (IsDyeOn stays true)");
//             _state = MachineState.AnimatingSecond;
//             if (statusText != null) statusText.text = "Cycle 2 running";

//             SetPushOn(true);

//             StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForReset));
//         }
//     }

//     public void OnSingleButtonPressed()
//     {
//         if (_state == MachineState.WaitingForRemove)
//         {
//             // Retract pusher — player manually removes the dye to re-socket it.
//             Debug.Log("[DyePress] SINGLE — IsPushOn=false. Player may now remove & re-insert the dye.");
//             _state = MachineState.WaitingForNewDye;
//             SetPushOn(false);
//         }
//         else if (_state == MachineState.WaitingForReset)
//         {
//             // Full reset — same dye stays socketed but goes back to "off"
//             // until it is removed and re-socketed for the next Cycle 1.
//             Debug.Log("[DyePress] SINGLE — RESET. IsPushOn=false + IsDyeOn=false.");
//             _state = MachineState.Idle;
//             if (statusText != null) statusText.text = "Idle";

//             // Use the null-safe helpers instead of calling Animator directly,
//             // in case dyeAnimator was ever left unassigned (e.g. socket exited
//             // without re-entering yet).
//             SetPushOn(false);
//             SetDyeOn(false);
//         }
//         else
//         {
//             Debug.Log($"[DyePress] Single button ignored — state: {_state}");
//         }
//     }

//     // ──────────────────────────────────────────────
//     // Socket Event
//     // ──────────────────────────────────────────────

//     /// <summary>
//     /// Fired by XRSocketInteractor.selectEntered when the dye object is
//     /// (re)placed. Always force-sets IsDyeOn=true — this is what lets the
//     /// SAME physical dye be reused cycle after cycle, since we never rely
//     /// on any prefab's default Animator state.
//     /// </summary>
//     public void OnDyeSocketed(SelectEnterEventArgs args)
//     {
//         UpdateDyeAnimatorFromSocket(args);
//         ProcessDyeResocketed();
//     }

//     /// <summary>
//     /// Shared logic for "the dye is back in the socket, ready for Cycle 2".
//     /// Called both from the real XRI selectEntered event (OnDyeSocketed) and
//     /// from the Update() position-poll fallback, since some external attach
//     /// flows never trigger a real XRI select.
//     /// </summary>
//     private void ProcessDyeResocketed()
//     {
//         if (dyeAnimator != null)
//             dyeAnimator.SetBool(PARAM_IS_DYE_ON, true);
//         else
//             Debug.LogError("[DyePress] dyeAnimator missing — cannot force IsDyeOn!");

//         if (_state == MachineState.WaitingForNewDye)
//         {
//             Debug.Log("[DyePress] Dye re-socketed — IsDyeOn forced true. Ready for Cycle 2.");
//             _state = MachineState.DyeReplaced;
//             if (statusText != null) statusText.text = "Dye re-socketed";

//             DisableObstacles();
//         }
//     }

//     /// <summary>
//     /// Disables any assigned obstacle scripts/components (e.g. DieTransferManager)
//     /// once the die-transfer process is confirmed complete and the dye is back in
//     /// the machine. Prevents things like a lingering LateUpdate() that keeps
//     /// snapping the dye's transform back to the socket, which would otherwise
//     /// fight against this controller's own animations.
//     /// </summary>
//     private void DisableObstacles()
//     {
//         if (obstaclesToDisableAfterReattach == null) return;

//         foreach (var obstacle in obstaclesToDisableAfterReattach)
//         {
//             if (obstacle == null) continue;
//             obstacle.enabled = false;
//             Debug.Log($"[DyePress] Disabled obstacle: {obstacle.GetType().Name} on {obstacle.gameObject.name}");
//         }
//     }

//     private void UpdateDyeAnimatorFromSocket(SelectEnterEventArgs args)
//     {
//         if (args.interactableObject is MonoBehaviour mb)
//         {
//             Animator found = mb.GetComponent<Animator>();
//             if (found != null)
//             {
//                 dyeAnimator = found;
//                 Debug.Log($"[DyePress] dyeAnimator → {mb.gameObject.name}");
//             }
//             else
//             {
//                 Debug.LogWarning("[DyePress] Socketed object has no Animator!");
//             }
//         }
//     }

//     // ──────────────────────────────────────────────
//     // Animation Timer
//     // ──────────────────────────────────────────────

//     private IEnumerator WaitForAnimationComplete(MachineState nextState)
//     {
//         yield return new WaitForSeconds(animationDuration);
//         _state = nextState;
//         Debug.Log($"[DyePress] Animation complete — State: {nextState}. Press single button.");
//     }

//     // ──────────────────────────────────────────────
//     // Animator Helpers
//     // ──────────────────────────────────────────────

//     private void SetPushOn(bool value)
//     {
//         if (pusherAnimator != null)
//             pusherAnimator.SetBool(PARAM_IS_PUSH_ON, value);
//         else
//             Debug.LogError("[DyePress] pusherAnimator not assigned!");
//     }

//     private void SetDyeOn(bool value)
//     {
//         if (dyeAnimator != null)
//             dyeAnimator.SetBool(PARAM_IS_DYE_ON, value);
//         else
//             Debug.LogError("[DyePress] dyeAnimator not assigned!");
//     }

//     // ──────────────────────────────────────────────
//     // Validation
//     // ──────────────────────────────────────────────

//     private void ValidateSetup()
//     {
//         if (statusText != null) statusText.text = "Idle";
//         if (pusherAnimator == null) Debug.LogError("[DyePress] Missing: pusherAnimator");
//         if (dyeAnimator == null) Debug.LogWarning("[DyePress] dyeAnimator not set at Start — OK if the dye is placed via socket at runtime.");
//         if (dualButtonA == null) Debug.LogError("[DyePress] Missing: dualButtonA");
//         if (dualButtonB == null) Debug.LogError("[DyePress] Missing: dualButtonB");
//         if (singleButton == null) Debug.LogError("[DyePress] Missing: singleButton");
//         if (dyeSocket == null) Debug.LogError("[DyePress] Missing: dyeSocket!");
//     }
// }




using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// DyePressController — Dye Press Machine (XRI)
///
/// SAME-DYE REUSE FLOW (only one physical dye object exists):
/// ┌──────────────────────────────────────────────────────────────────────┐
/// │ CYCLE 1                                                              │
/// │  Both buttons pressed  →  IsDyeOn=true,  IsPushOn=true               │
/// │  Animation plays...                                                  │
/// │  Single button pressed →  IsPushOn=false (pusher retracts)          │
/// │  Player manually removes the SAME dye from the socket                │
/// │  Player re-inserts the SAME dye back into the socket                 │
/// │  Socket event → forces IsDyeOn=true again (fresh cycle start)       │
/// │                                                                      │
/// │ CYCLE 2                                                              │
/// │  Both buttons pressed  →  IsPushOn=true (IsDyeOn already true)      │
/// │  Animation plays...                                                  │
/// │  Single button pressed →  IsPushOn=false, IsDyeOn=false → full RESET│
/// │  (Idle again — ready for another re-socket + Cycle 1)               │
/// └──────────────────────────────────────────────────────────────────────┘
///
/// INSPECTOR SETUP:
///  1. Attach this script to an empty GameObject (e.g. "DyePressController").
///  2. Assign all references in the Inspector.
///  3. Pusher Animator param: "IsPushOn" (bool)
///     Dye Animator param:    "IsDyeOn"  (bool)
///  4. Wire events via Inspector:
///     Dual Button A  → XRSimpleInteractable → Select Entered → OnDualButtonAPressed()
///     Dual Button B  → XRSimpleInteractable → Select Entered → OnDualButtonBPressed()
///     Single Button  → XRSimpleInteractable → Select Entered → OnSingleButtonPressed()
///     Dye Socket     → XRSocketInteractor   → Select Entered → OnDyeSocketed()
///  5. Only ONE dye object exists — it gets removed and re-socketed by the
///     player between cycles. OnDyeSocketed() always force-sets IsDyeOn=true
///     on select-enter, regardless of which/whose dye object it is.
///  6. Buttons and objects are NEVER hidden.
/// </summary>
public class DyePressController : MonoBehaviour
{
    // ──────────────────────────────────────────────
    // Inspector References
    // ──────────────────────────────────────────────

    [Header("Animators")]
    [Tooltip("Animator on the Pusher object.")]
    public Animator pusherAnimator;

    [Tooltip("Animator on the currently socketed Dye. Auto-updated when socketed.")]
    public Animator dyeAnimator;

    [Header("Buttons (always visible)")]
    public XRSimpleInteractable dualButtonA;
    public XRSimpleInteractable dualButtonB;
    public XRSimpleInteractable singleButton;

    [Header("Dye Socket")]
    [Tooltip("XRSocketInteractor where player places the dye object.")]
    public XRSocketInteractor dyeSocket;

    [Header("UI")]
    public TextMeshProUGUI statusText; // Optional: display current state for debugging

    [Header("Timing")]
    [Range(0.1f, 1.0f)]
    [Tooltip("Window in seconds for both buttons to count as simultaneous.")]
    public float simultaneousWindow = 0.3f;

    [Tooltip("Animation cycle duration in seconds. Match your clip length.")]
    public float animationDuration = 2.0f;

    [Header("Same-Dye Reattach Detection")]
    [Tooltip("Some external scripts (e.g. DieTransferManager) place the dye back onto the socket by directly setting transform.position instead of doing a real XRI Select — so selectEntered never fires. As a fallback, we poll the distance between the dye and the socket's attachTransform each frame while waiting, and treat it as 're-socketed' once it's within this distance.")]
    public float reattachDetectionDistance = 0.05f;

    [Header("Cleanup After Reattach")]
    [Tooltip("Once the dye is confirmed back in the machine socket, DieTransferManager's job is done. Its LateUpdate() keeps forcibly snapping the dye's position/rotation back to the socket every frame (via _oldDieFollowing), which fights against any animation this controller drives. Assign DieTransferManager (and any other obstacle scripts/colliders) here — they get disabled automatically once re-socketing is detected. No need to edit those scripts.")]
    public Behaviour[] obstaclesToDisableAfterReattach;

    // ──────────────────────────────────────────────
    // Animator Param Names
    // ──────────────────────────────────────────────

    private const string PARAM_IS_PUSH_ON = "IsPushOn";
    private const string PARAM_IS_DYE_ON = "IsDyeOn";

    // ──────────────────────────────────────────────
    // State Machine
    // ──────────────────────────────────────────────

    private enum MachineState
    {
        Idle,               // Ready for Cycle 1
        Animating,          // Cycle 1 animation running
        WaitingForRemove,   // Cycle 1 done — single button retracts pusher
        WaitingForNewDye,   // Pusher retracted — player removes & re-inserts same dye
        DyeReplaced,        // Dye re-socketed (IsDyeOn=true again) — ready for Cycle 2
        AnimatingSecond,    // Cycle 2 animation running
        WaitingForReset     // Cycle 2 done — single button full-resets
    }

    private MachineState _state = MachineState.Idle;

    // True once the player has physically removed & re-inserted the dye one
    // time. After that, every future cycle skips WaitingForNewDye entirely —
    // the same dye just keeps getting reused automatically.
    private bool _initialReattachDone = false;

    // ──────────────────────────────────────────────
    // Simultaneous Button Tracking
    // ──────────────────────────────────────────────

    private bool _buttonAPressed = false;
    private bool _buttonBPressed = false;
    private Coroutine _simultaneousCoroutine;

    // ──────────────────────────────────────────────
    // Lifecycle
    // ──────────────────────────────────────────────

    private void Start()
    {
        ValidateSetup();

        if (dualButtonA != null) dualButtonA.selectEntered.AddListener(_ => OnDualButtonAPressed());
        if (dualButtonB != null) dualButtonB.selectEntered.AddListener(_ => OnDualButtonBPressed());
        if (singleButton != null) singleButton.selectEntered.AddListener(_ => OnSingleButtonPressed());
        if (dyeSocket != null) dyeSocket.selectEntered.AddListener(OnDyeSocketed);
    }

    private void OnDestroy()
    {
        if (dualButtonA != null) dualButtonA.selectEntered.RemoveAllListeners();
        if (dualButtonB != null) dualButtonB.selectEntered.RemoveAllListeners();
        if (singleButton != null) singleButton.selectEntered.RemoveAllListeners();
        if (dyeSocket != null) dyeSocket.selectEntered.RemoveAllListeners();
    }

    private float _lastReattachDebugLogTime = -999f;

    private void Update()
    {
        // FALLBACK: some external flows (e.g. DieTransferManager.AttachDieToSocket)
        // re-place the dye onto the socket by directly writing transform.position,
        // never going through interactionManager.SelectEnter — so dyeSocket's
        // selectEntered event never fires and we'd get stuck in WaitingForNewDye
        // forever. Poll distance instead, same pattern DieTransferManager itself
        // uses for its crane pickup checks.
        if (_state == MachineState.WaitingForNewDye && dyeAnimator != null && dyeSocket != null)
        {
            // If this socket's own "Attach Transform" field was never assigned in
            // the Inspector, XRSocketInteractor.attachTransform can be null — fall
            // back to the socket's own transform so detection still works.
            Transform socketAttach = dyeSocket.attachTransform != null ? dyeSocket.attachTransform : dyeSocket.transform;

            float dist = Vector3.Distance(dyeAnimator.transform.position, socketAttach.position);

            // Throttled debug log so we can see live distance values without spam.
            if (Time.time - _lastReattachDebugLogTime > 1f)
            {
                Debug.Log($"[DyePress] Waiting for re-socket… dist to '{socketAttach.name}': {dist:F3} (threshold {reattachDetectionDistance:F3})");
                _lastReattachDebugLogTime = Time.time;
            }

            if (dist <= reattachDetectionDistance)
            {
                Debug.Log($"[DyePress] Dye detected back at socket via position check (dist: {dist:F3}).");
                ProcessDyeResocketed();
            }
        }
    }

    // ──────────────────────────────────────────────
    // Dual Button Logic
    // ──────────────────────────────────────────────

    public void OnDualButtonAPressed()
    {
        if (_state != MachineState.Idle && _state != MachineState.DyeReplaced)
        {
            Debug.Log($"[DyePress] Dual A ignored — state: {_state}");
            return;
        }
        _buttonAPressed = true;
        TryStartSimultaneousCheck();
    }

    public void OnDualButtonBPressed()
    {
        if (_state != MachineState.Idle && _state != MachineState.DyeReplaced)
        {
            Debug.Log($"[DyePress] Dual B ignored — state: {_state}");
            return;
        }
        _buttonBPressed = true;
        TryStartSimultaneousCheck();
    }

    private void TryStartSimultaneousCheck()
    {
        if (_simultaneousCoroutine == null)
            _simultaneousCoroutine = StartCoroutine(SimultaneousCheckCoroutine());
    }

    private IEnumerator SimultaneousCheckCoroutine()
    {
        yield return new WaitForSeconds(simultaneousWindow);

        if (_buttonAPressed && _buttonBPressed)
        {
            OnBothButtonsPressed();
            _buttonAPressed = false;
            _buttonBPressed = false;
        }
        else
            Debug.Log("[DyePress] Not simultaneous — ignoring.");

        // _buttonAPressed = false;
        // _buttonBPressed = false;
        _simultaneousCoroutine = null;
    }

    // ──────────────────────────────────────────────
    // Core State Transitions
    // ──────────────────────────────────────────────

    private void OnBothButtonsPressed()
    {
        if (_state == MachineState.Idle)
        {
            // ── CYCLE 1 ──
            Debug.Log("[DyePress] CYCLE 1 — IsDyeOn=true, IsPushOn=true");
            _state = MachineState.Animating;
            if (statusText != null) statusText.text = "Cycle 1 running";

            SetDyeOn(true);
            SetPushOn(true);

            StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForRemove));
        }
        else if (_state == MachineState.DyeReplaced)
        {
            // ── CYCLE 2 ──
            // Dye was just re-socketed and forced IsDyeOn=true — only push it now.
            Debug.Log("[DyePress] CYCLE 2 — IsPushOn=true (IsDyeOn stays true)");
            _state = MachineState.AnimatingSecond;
            if (statusText != null) statusText.text = "Cycle 2 running";

            SetPushOn(true);

            StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForReset));
        }
    }

    public void OnSingleButtonPressed()
    {
        if (_state == MachineState.WaitingForRemove)
        {
            SetPushOn(false);

            if (!_initialReattachDone)
            {
                // FIRST TIME ONLY — wait for the player to physically remove
                // and re-insert the same dye before Cycle 2 can start.
                Debug.Log("[DyePress] SINGLE — IsPushOn=false. Player may now remove & re-insert the dye.");
                _state = MachineState.WaitingForNewDye;
            }
            else
            {
                // ALREADY DONE ONCE — skip the physical re-socket step from
                // now on. Same dye stays put; just turn it back on and go
                // straight to Cycle 2 ready state.
                Debug.Log("[DyePress] SINGLE — IsPushOn=false. Initial reattach already done — skipping re-socket wait, going straight to Cycle 2 ready.");
                SetDyeOn(true);
                _state = MachineState.DyeReplaced;
                if (statusText != null) statusText.text = "Ready for Cycle 2";
            }
        }
        else if (_state == MachineState.WaitingForReset)
        {
            // Full reset — same dye stays socketed but goes back to "off"
            // until it is removed and re-socketed for the next Cycle 1.
            Debug.Log("[DyePress] SINGLE — RESET. IsPushOn=false + IsDyeOn=false.");
            _state = MachineState.Idle;
            if (statusText != null) statusText.text = "Idle";

            // Use the null-safe helpers instead of calling Animator directly,
            // in case dyeAnimator was ever left unassigned (e.g. socket exited
            // without re-entering yet).
            SetPushOn(false);
            SetDyeOn(false);
        }
        else
        {
            Debug.Log($"[DyePress] Single button ignored — state: {_state}");
        }
    }

    // ──────────────────────────────────────────────
    // Socket Event
    // ──────────────────────────────────────────────

    /// <summary>
    /// Fired by XRSocketInteractor.selectEntered when the dye object is
    /// (re)placed. Always force-sets IsDyeOn=true — this is what lets the
    /// SAME physical dye be reused cycle after cycle, since we never rely
    /// on any prefab's default Animator state.
    /// </summary>
    public void OnDyeSocketed(SelectEnterEventArgs args)
    {
        UpdateDyeAnimatorFromSocket(args);
        ProcessDyeResocketed();
    }

    /// <summary>
    /// Shared logic for "the dye is back in the socket, ready for Cycle 2".
    /// Called both from the real XRI selectEntered event (OnDyeSocketed) and
    /// from the Update() position-poll fallback, since some external attach
    /// flows never trigger a real XRI select.
    /// </summary>
    private void ProcessDyeResocketed()
    {
        if (dyeAnimator != null)
            dyeAnimator.SetBool(PARAM_IS_DYE_ON, true);
        else
            Debug.LogError("[DyePress] dyeAnimator missing — cannot force IsDyeOn!");

        if (_state == MachineState.WaitingForNewDye)
        {
            Debug.Log("[DyePress] Dye re-socketed — IsDyeOn forced true. Ready for Cycle 2.");
            _state = MachineState.DyeReplaced;
            _initialReattachDone = true;
            if (statusText != null) statusText.text = "Dye re-socketed";

            DisableObstacles();
        }
    }

    /// <summary>
    /// Disables any assigned obstacle scripts/components (e.g. DieTransferManager)
    /// once the die-transfer process is confirmed complete and the dye is back in
    /// the machine. Prevents things like a lingering LateUpdate() that keeps
    /// snapping the dye's transform back to the socket, which would otherwise
    /// fight against this controller's own animations.
    /// </summary>
    private void DisableObstacles()
    {
        if (obstaclesToDisableAfterReattach == null) return;

        foreach (var obstacle in obstaclesToDisableAfterReattach)
        {
            if (obstacle == null) continue;
            obstacle.enabled = false;
            Debug.Log($"[DyePress] Disabled obstacle: {obstacle.GetType().Name} on {obstacle.gameObject.name}");
        }
    }

    private void UpdateDyeAnimatorFromSocket(SelectEnterEventArgs args)
    {
        if (args.interactableObject is MonoBehaviour mb)
        {
            Animator found = mb.GetComponent<Animator>();
            if (found != null)
            {
                dyeAnimator = found;
                Debug.Log($"[DyePress] dyeAnimator → {mb.gameObject.name}");
            }
            else
            {
                Debug.LogWarning("[DyePress] Socketed object has no Animator!");
            }
        }
    }

    // ──────────────────────────────────────────────
    // Animation Timer
    // ──────────────────────────────────────────────

    private IEnumerator WaitForAnimationComplete(MachineState nextState)
    {
        yield return new WaitForSeconds(animationDuration);
        _state = nextState;
        Debug.Log($"[DyePress] Animation complete — State: {nextState}. Press single button.");
    }

    // ──────────────────────────────────────────────
    // Animator Helpers
    // ──────────────────────────────────────────────

    private void SetPushOn(bool value)
    {
        if (pusherAnimator != null)
            pusherAnimator.SetBool(PARAM_IS_PUSH_ON, value);
        else
            Debug.LogError("[DyePress] pusherAnimator not assigned!");
    }

    private void SetDyeOn(bool value)
    {
        if (dyeAnimator != null)
            dyeAnimator.SetBool(PARAM_IS_DYE_ON, value);
        else
            Debug.LogError("[DyePress] dyeAnimator not assigned!");
    }

    // ──────────────────────────────────────────────
    // Validation
    // ──────────────────────────────────────────────

    private void ValidateSetup()
    {
        if (statusText != null) statusText.text = "Idle";
        if (pusherAnimator == null) Debug.LogError("[DyePress] Missing: pusherAnimator");
        if (dyeAnimator == null) Debug.LogWarning("[DyePress] dyeAnimator not set at Start — OK if the dye is placed via socket at runtime.");
        if (dualButtonA == null) Debug.LogError("[DyePress] Missing: dualButtonA");
        if (dualButtonB == null) Debug.LogError("[DyePress] Missing: dualButtonB");
        if (singleButton == null) Debug.LogError("[DyePress] Missing: singleButton");
        if (dyeSocket == null) Debug.LogError("[DyePress] Missing: dyeSocket!");
    }
}