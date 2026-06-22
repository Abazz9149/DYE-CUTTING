using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// DyePressController — Dye Press Machine (XRI)
///
/// FULL FLOW:
/// ┌──────────────────────────────────────────────────────────────────────┐
/// │ CYCLE 1                                                              │
/// │  Both buttons pressed  →  IsPushOn=true,  IsDyeOn=true              │
/// │  Animation plays...                                                  │
/// │  Single button pressed →  IsPushOn=false                            │
/// │  Player grabs old dye out of socket manually                        │
/// │  Player places new dye into socket manually                         │
/// │  Socket event → only updates dyeAnimator ref (IsDyeOn untouched)    │
/// │  New dye already has IsDyeOn=true baked into its default state      │
/// │                                                                      │
/// │ CYCLE 2                                                              │
/// │  Both buttons pressed  →  IsDyeOn=false,  IsPushOn=true             │
/// │  Animation plays...                                                  │
/// │  Single button pressed →  IsPushOn=false, IsDyeOn=false → RESET     │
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
///  5. New Dye prefab Animator: IsDyeOn = true in its DEFAULT state.
///     Socket event does NOT change IsDyeOn — only Both-buttons press does.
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

    [Tooltip("Animator on the currently socketed Dye. Auto-updated when a new dye is socketed.")]
    public Animator dyeAnimator;

    [Header("Buttons (always visible)")]
    public XRSimpleInteractable dualButtonA;
    public XRSimpleInteractable dualButtonB;
    public XRSimpleInteractable singleButton;

    [Header("Dye Socket")]
    [Tooltip("XRSocketInteractor where player places dye objects.")]
    public XRSocketInteractor dyeSocket;

    [Header("UI")]
    public TextMeshProUGUI statusText; // Optional: display current state for debugging

    [Header("Timing")]
    [Range(0.1f, 1.0f)]
    [Tooltip("Window in seconds for both buttons to count as simultaneous.")]
    public float simultaneousWindow = 0.3f;

    [Tooltip("Animation cycle duration in seconds. Match your clip length.")]
    public float animationDuration = 2.0f;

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
        WaitingForNewDye,   // Pusher retracted — player swaps dye manually
        DyeReplaced,        // New dye socketed (IsDyeOn=true already) — ready for Cycle 2
        AnimatingSecond,    // Cycle 2 animation running
        WaitingForReset     // Cycle 2 done — single button full-resets
    }

    private MachineState _state = MachineState.Idle;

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
            // Old dye: IsDyeOn=true, Pusher: IsPushOn=true
            Debug.Log("[DyePress] CYCLE 1 — IsDyeOn=true, IsPushOn=true");
            _state = MachineState.Animating;
            statusText.text = "180";

            SetDyeOn(true);
            SetPushOn(true);

            StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForRemove));
        }
        else if (_state == MachineState.DyeReplaced)
        {
            // ── CYCLE 2 ──
            // New dye IsDyeOn stays true — only IsPushOn=true here
            // IsDyeOn=false happens later when player presses single button
            Debug.Log("[DyePress] CYCLE 2 — IsPushOn=true (IsDyeOn stays true)");
            _state = MachineState.AnimatingSecond;

            SetPushOn(true);

            StartCoroutine(WaitForAnimationComplete(MachineState.WaitingForReset));
        }
    }

    public void OnSingleButtonPressed()
    {
        if (_state == MachineState.WaitingForRemove)
        {
            // Retract pusher — player manually swaps the dye
            Debug.Log("[DyePress] SINGLE — IsPushOn=false. Player may now swap dye.");
            _state = MachineState.WaitingForNewDye;
            SetPushOn(false);
        }
        else if (_state == MachineState.WaitingForReset)
        {
            // Full reset
            Debug.Log("[DyePress] SINGLE — RESET. IsPushOn=false + IsDyeOn=false simultaneously.");
            _state = MachineState.Idle;
            // Set both in the same frame — no one-frame delay between them
            pusherAnimator.SetBool(PARAM_IS_PUSH_ON, false);
            dyeAnimator.SetBool(PARAM_IS_DYE_ON, false);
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
    /// Fired by XRSocketInteractor.selectEntered when a dye object is placed.
    /// ONLY updates the dyeAnimator reference — does NOT touch IsDyeOn.
    /// New dye's IsDyeOn=true is already set in its Animator default state.
    /// Both-buttons press in Cycle 2 will set IsDyeOn=false when needed.
    /// </summary>
    public void OnDyeSocketed(SelectEnterEventArgs args)
    {
        UpdateDyeAnimatorFromSocket(args);

        if (_state == MachineState.WaitingForNewDye)
        {
            // Just advance state — do NOT change IsDyeOn
            Debug.Log("[DyePress] New dye socketed. IsDyeOn untouched (true by default). Press both buttons for Cycle 2.");
            _state = MachineState.DyeReplaced;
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
        statusText.text = "160";
        if (pusherAnimator == null) Debug.LogError("[DyePress] Missing: pusherAnimator");
        if (dyeAnimator == null) Debug.LogWarning("[DyePress] dyeAnimator not set at Start — OK if first dye is placed via socket at runtime.");
        if (dualButtonA == null) Debug.LogError("[DyePress] Missing: dualButtonA");
        if (dualButtonB == null) Debug.LogError("[DyePress] Missing: dualButtonB");
        if (singleButton == null) Debug.LogError("[DyePress] Missing: singleButton");
        if (dyeSocket == null) Debug.LogError("[DyePress] Missing: dyeSocket!");
    }
}