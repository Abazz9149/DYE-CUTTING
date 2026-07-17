using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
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
/// │  Animation plays / jogs down then back up (see MACHINE MODE below)  │
/// │  Player manually removes the SAME dye from the socket                │
/// │  Player re-inserts the SAME dye back into the socket                 │
/// │  Socket event → forces IsDyeOn=true again (fresh cycle start)       │
/// │                                                                      │
/// │ CYCLE 2                                                              │
/// │  Both buttons pressed  →  IsPushOn=true (IsDyeOn already true)      │
/// │  Animation plays / jogs down then back up again                     │
/// │  Full RESET (single button) → IsPushOn=false, IsDyeOn=false         │
/// │  (Idle again — ready for another re-socket + Cycle 1)               │
/// └──────────────────────────────────────────────────────────────────────┘
///
/// MACHINE MODE (default: SINGLE):
///  Player can flip between two operating modes with a physical switch
///  (modeToggleButton). If that switch has its own flip animation, assign
///  modeSwitchAnimator too — its bool param "IsSingleMode" is kept in sync
///  automatically (true = Single position, false = Inch position).
///
///   • INCH   — Continuous WHILE HELD. The angle only advances while both
///              dual buttons are actively held down — a quick tap moves it
///              a little ("one by one press"), holding keeps it moving
///              continuously (0°→180°→360°). Releasing simply PAUSES the
///              machine exactly where it is (no reverse) — press/hold again
///              to keep going from there. Once past 184° on the way up, the
///              rest of the stroke finishes automatically even without
///              holding (mirrors a real point-of-no-return, just for the
///              up-stroke).
///
///   • SINGLE — One press, full auto-play. A single dual-button press
///              triggers the ENTIRE stroke (0°→180°→360°) automatically —
///              no need to keep holding, just press once and let go.
///
///  Both modes correctly repeat for Cycle 2 and beyond — once a stroke
///  finishes (angle wraps back to 0) the machine is ready for another
///  identical press-to-run, same as the very first cycle.
///
/// MACHINE / DYE ANGLE:
///  A single float (0–360, "_dyeAngle") represents one full press stroke,
///  mirroring a real crank/eccentric press:
///    0            → fully up / idle (init value)
///    0   → 180     → pusher travelling down (dye angle counts up 0,1,2…180)
///    180           → fully down (bottom of stroke)
///    180 → 360     → pusher travelling back up (angle keeps counting 181…360)
///    360           → back to fully up → wraps back to 0, ready for next cycle
///
///  The live angle is shown on angleDisplayText (assign the panel's digital
///  readout here), drives circularFillImage.fillAmount directly (0-1), and
///  broadcasts via onAngleChanged / onAngleChanged01 (0–360 and 0–1
///  respectively) for anything else that wants to bind to it.
///
/// INSPECTOR SETUP:
///  1. Attach this script to an empty GameObject (e.g. "DyePressController").
///  2. Assign all references in the Inspector.
///  3. Pusher Animator param: "IsPushOn" (bool)
///     Dye Animator param:    "IsDyeOn"  (bool)
///  4. Events are wired automatically in code (Start()) for:
///     Dual Button A / B  → Select Entered + Select Exited
///     Single Button      → Select Entered
///     Dye Socket         → Select Entered
///     Mode Toggle Button → Select Entered
///     No manual Inspector event wiring is required for these.
///  5. Only ONE dye object exists — it gets removed and re-socketed by the
///     player between cycles. OnDyeSocketed() always force-sets IsDyeOn=true
///     on select-enter, regardless of which/whose dye object it is.
///  6. Buttons and objects are NEVER hidden.
///
/// PRECISE ANGLE ↔ ANIMATION SYNC (IMPORTANT):
///  Earlier versions drove the pusher purely through the "IsPushOn" bool and
///  just paused/unpaused Animator.speed to jog it — but Unity's own
///  transition blending (cross-fade duration, exit-time gates, etc.) made
///  the ACTUAL visual motion drift away from the numeric _dyeAngle (e.g.
///  motion starting late, stopping short of 180°/360°). To fix this, the
///  pusher (and dye, if configured) is now driven directly via
///  Animator.Play(stateName, 0, normalizedTime) every frame, completely
///  bypassing the Animator Controller's own transition system:
///    angle 0→180   → Play(pusherDownStateName, 0, angle/180)
///    angle 180→360 → Play(pusherUpStateName,   0, (angle-180)/180)
///  followed by animator.speed = 0f so it holds exactly on that frame until
///  the next update. This guarantees the visible pusher position always
///  matches _dyeAngle exactly — 0°/180°/360° always correspond to the exact
///  start/bottom/end poses, with zero drift.
///
///  REQUIRED: set pusherDownStateName / pusherUpStateName (below) to the
///  EXACT state names (not the bool param, the actual nodes in the Pusher
///  Animator window) for your down-stroke and up-stroke states. The
///  defaults ("Down" / "Up") are placeholders — check your Animator
///  Controller and rename these fields to match. Same for the dye's
///  optional dyeDownStateName / dyeUpStateName if the dye object itself
///  visually moves — leave those two blank if it doesn't, and the dye will
///  keep working exactly as before (a plain on/off bool via SetDyeOn()).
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

    [Header("Machine Mode")]
    [Tooltip("Physical switch/button the player interacts with to flip between INCH and SINGLE mode.")]
    public XRSimpleInteractable modeToggleButton;

    [Tooltip("Optional Animator on the mode toggle switch object itself, if it has its own bool-driven flip animation (e.g. a lever moving between INCH/SINGLE positions). Bool param: 'IsSingleMode' (true = Single position, false = Inch position).")]
    public Animator modeSwitchAnimator;

    [Tooltip("Starting/current machine mode. Matches the panel's INCH / SINGLE labels. Defaults to Single.")]
    public MachineMode currentMode = MachineMode.Single;

    [Tooltip("Digital panel text that shows the current mode name (e.g. 'INCH' or 'SINGLE'). Optional.")]
    public TextMeshProUGUI modeDisplayText;

    [Tooltip("Digital panel text that shows the live dye/pusher angle (0-360) while the machine runs. Optional.")]
    public TextMeshProUGUI angleDisplayText;

    [Tooltip("Optional circular/radial UI Image (Image Type = Filled) whose fillAmount is driven directly by the angle, mapped 0-360 → 0-1.")]
    public Image circularFillImage;

    // NOTE: INCH mode speed is the same as SINGLE's (180° / animationDuration
    // deg/sec, see "Timing" below) — it just runs while both buttons are
    // held rather than to completion on its own.

    [Header("Animator State Names (precise scrubbing — fixes angle drift)")]
    [Tooltip("EXACT state name (not the bool param) in the Pusher Animator Controller for the DOWN stroke. normalizedTime 0 = fully up, 1 = fully down (180°). Check your Animator window and update this if it doesn't match.")]
    public string pusherDownStateName = "Down";

    [Tooltip("EXACT state name in the Pusher Animator Controller for the UP / return stroke. normalizedTime 0 = fully down (180°), 1 = fully up (360°/0°).")]
    public string pusherUpStateName = "Up";

    [Tooltip("EXACT state name in the Dye Animator Controller for its own DOWN motion, ONLY if the dye visually moves with the pusher. Leave blank to keep the dye as a plain on/off bool (SetDyeOn) like before.")]
    public string dyeDownStateName = "";

    [Tooltip("EXACT state name in the Dye Animator Controller for its own UP motion. Leave blank to keep the dye as a plain on/off bool.")]
    public string dyeUpStateName = "";

    [Header("Dye Socket")]
    [Tooltip("XRSocketInteractor where player places the dye object.")]
    public XRSocketInteractor dyeSocket;

    [Header("UI")]
    public TextMeshProUGUI statusText; // Optional: display current state for debugging

    [Header("Timing")]
    [Range(0.1f, 1.0f)]
    [Tooltip("Window in seconds for both buttons to count as simultaneous.")]
    public float simultaneousWindow = 0.3f;

    [Tooltip("Duration in seconds for ONE full 180° travel (down or up) in SINGLE mode. Also used to compute the INCH per-step distance.")]
    public float animationDuration = 2.0f;

    [Header("Same-Dye Reattach Detection")]
    [Tooltip("Some external scripts (e.g. DieTransferManager) place the dye back onto the socket by directly setting transform.position instead of doing a real XRI Select — so selectEntered never fires. As a fallback, we poll the distance between the dye and the socket's attachTransform each frame while waiting, and treat it as 're-socketed' once it's within this distance.")]
    public float reattachDetectionDistance = 0.05f;

    [Header("Cleanup After Reattach")]
    [Tooltip("Once the dye is confirmed back in the machine socket, DieTransferManager's job is done. Its LateUpdate() keeps forcibly snapping the dye's position/rotation back to the socket every frame (via _oldDieFollowing), which fights against any animation this controller drives. Assign DieTransferManager (and any other obstacle scripts/colliders) here — they get disabled automatically once re-socketing is detected. No need to edit those scripts.")]
    public Behaviour[] obstaclesToDisableAfterReattach;

    [Header("Events")]
    [Tooltip("Fires every frame the angle changes, raw value 0-360.")]
    public FloatEvent onAngleChanged;

    [Tooltip("Fires every frame the angle changes, normalized 0-1 (angle/360) — bind directly to a radial Image.fillAmount.")]
    public FloatEvent onAngleChanged01;

    [System.Serializable]
    public class FloatEvent : UnityEvent<float> { }

    public enum MachineMode { Inch, Single }

    // ──────────────────────────────────────────────
    // Animator Param Names
    // ──────────────────────────────────────────────

    private const string PARAM_IS_PUSH_ON = "IsPushOn";
    private const string PARAM_IS_DYE_ON = "IsDyeOn";
    private const string PARAM_IS_SINGLE_MODE = "IsSingleMode";

    // ──────────────────────────────────────────────
    // Dye / Machine Angle Constants
    // ──────────────────────────────────────────────

    private const float ANGLE_INIT = 0f;
    private const float ANGLE_BOTTOM = 180f;      // fully down
    private const float ANGLE_FULL_CYCLE = 360f;  // fully back up
    private const float INCH_UP_AUTO_CONTINUE_ANGLE = 184f; // INCH: past this, the up-stroke finishes on its own, no more presses needed

    private float _dyeAngle = ANGLE_INIT;
    public float CurrentDyeAngle => _dyeAngle;

    // ──────────────────────────────────────────────
    // State Machine
    // ──────────────────────────────────────────────

    private enum MachineState
    {
        Idle,               // Ready for Cycle 1
        Animating,          // Cycle 1 running (INCH jog in progress OR SINGLE hold in progress)
        WaitingForNewDye,   // Pusher fully back up — player removes & re-inserts same dye
        DyeReplaced,        // Dye re-socketed (IsDyeOn=true again) — ready for Cycle 2
        AnimatingSecond,    // Cycle 2 running
        WaitingForReset     // Cycle 2 done — single button does the final full reset
    }

    private MachineState _state = MachineState.Idle;

    // True once the player has physically removed & re-inserted the dye one
    // time. After that, every future cycle skips WaitingForNewDye entirely —
    // the same dye just keeps getting reused automatically.
    private bool _initialReattachDone = false;

    // ──────────────────────────────────────────────
    // Simultaneous Button Tracking
    // ──────────────────────────────────────────────

    // Timestamp-based check (no artificial wait) — when one button is
    // pressed, if the other was pressed within simultaneousWindow seconds,
    // it counts as a simultaneous dual-button press and reacts immediately.
    private float _buttonAPressTime = -999f;
    private float _buttonBPressTime = -999f;

    // Continuous hold-tracking — both INCH (continuous jog while held,
    // pauses on release) and SINGLE (trigger once, auto-plays) read this.
    private bool _buttonAHeld = false;
    private bool _buttonBHeld = false;

    // INCH jog tracking
    private bool _inchDescending = true;   // true = still heading toward 180°, false = heading toward 360°

    // ──────────────────────────────────────────────
    // Lifecycle
    // ──────────────────────────────────────────────

    private void Start()
    {
        Debug.Log("Mode: " + currentMode);
        ValidateSetup();

        if (dualButtonA != null)
        {
            dualButtonA.selectEntered.AddListener(_ => OnDualButtonAPressed());
            dualButtonA.selectExited.AddListener(_ => OnDualButtonAReleased());
        }
        if (dualButtonB != null)
        {
            dualButtonB.selectEntered.AddListener(_ => OnDualButtonBPressed());
            dualButtonB.selectExited.AddListener(_ => OnDualButtonBReleased());
        }
        if (singleButton != null) singleButton.selectEntered.AddListener(_ => OnSingleButtonPressed());
        if (dyeSocket != null) dyeSocket.selectEntered.AddListener(OnDyeSocketed);
        if (modeToggleButton != null) modeToggleButton.selectEntered.AddListener(_ => OnModeTogglePressed());

        UpdateModeDisplay();
        UpdateAngleDisplay();
    }

    private void OnDestroy()
    {
        if (dualButtonA != null)
        {
            dualButtonA.selectEntered.RemoveAllListeners();
            dualButtonA.selectExited.RemoveAllListeners();
        }
        if (dualButtonB != null)
        {
            dualButtonB.selectEntered.RemoveAllListeners();
            dualButtonB.selectExited.RemoveAllListeners();
        }
        if (singleButton != null) singleButton.selectEntered.RemoveAllListeners();
        if (dyeSocket != null) dyeSocket.selectEntered.RemoveAllListeners();
        if (modeToggleButton != null) modeToggleButton.selectEntered.RemoveAllListeners();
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
    // Machine Mode
    // ──────────────────────────────────────────────

    public void OnModeTogglePressed()
    {
        // Only allow switching mode while nothing is mid-stroke — avoids
        // yanking the animation logic out from under a running cycle.
        if (_state != MachineState.Idle && _state != MachineState.DyeReplaced)
        {
            Debug.Log($"[DyePress] Mode toggle ignored — machine busy (state: {_state}).");
            return;
        }

        currentMode = (currentMode == MachineMode.Inch) ? MachineMode.Single : MachineMode.Inch;
        Debug.Log($"[DyePress] Machine mode switched to: {currentMode}");
        UpdateModeDisplay();
    }

    private void UpdateModeDisplay()
    {
        if (modeDisplayText != null) modeDisplayText.text = currentMode.ToString().ToUpper();
        if (modeSwitchAnimator != null) modeSwitchAnimator.SetBool(PARAM_IS_SINGLE_MODE, currentMode == MachineMode.Single);
    }

    // ──────────────────────────────────────────────
    // Dye / Machine Angle Helpers
    // ──────────────────────────────────────────────

    private void UpdateAngleDisplay()
    {
        if (angleDisplayText != null) angleDisplayText.text = Mathf.RoundToInt(_dyeAngle).ToString();

        // Directly scrub both animators to match _dyeAngle exactly — no
        // dependency on Unity's own transition blending, so no drift.
        ScrubAnimatorToAngle(pusherAnimator, pusherDownStateName, pusherUpStateName, _dyeAngle);
        ScrubAnimatorToAngle(dyeAnimator, dyeDownStateName, dyeUpStateName, _dyeAngle);

        if (circularFillImage != null) circularFillImage.fillAmount = _dyeAngle / ANGLE_FULL_CYCLE;

        onAngleChanged?.Invoke(_dyeAngle);
        onAngleChanged01?.Invoke(_dyeAngle / ANGLE_FULL_CYCLE);
    }

    /// <summary>
    /// Forces "anim" to sit exactly at the frame that corresponds to "angle"
    /// (0-360), using Animator.Play + speed=0 so it holds there instead of
    /// auto-advancing. Does nothing if either state name is blank/unset —
    /// that animator just keeps using its plain bool (SetPushOn/SetDyeOn).
    /// </summary>
    private void ScrubAnimatorToAngle(Animator anim, string downState, string upState, float angle)
    {
        if (anim == null) return;
        if (string.IsNullOrEmpty(downState) || string.IsNullOrEmpty(upState)) return;

        if (angle <= ANGLE_BOTTOM)
        {
            float t = Mathf.Clamp01(angle / ANGLE_BOTTOM);
            anim.Play(downState, 0, t);
        }
        else
        {
            float t = Mathf.Clamp01((angle - ANGLE_BOTTOM) / (ANGLE_FULL_CYCLE - ANGLE_BOTTOM));
            anim.Play(upState, 0, t);
        }
        anim.speed = 0f;
    }

    /// <summary>Smoothly moves _dyeAngle from "from" to "to" over "duration" seconds, updating the UI/events every frame.</summary>
    private IEnumerator AnimateAngle(float from, float to, float duration)
    {
        _dyeAngle = from;
        UpdateAngleDisplay();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _dyeAngle = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            UpdateAngleDisplay();
            yield return null;
        }

        _dyeAngle = to;
        UpdateAngleDisplay();
    }

    // ──────────────────────────────────────────────
    // Dual Button Logic
    // ──────────────────────────────────────────────

    public void OnDualButtonAPressed()
    {
        _buttonAHeld = true;
        _buttonAPressTime = Time.time;

        // Already mid-cycle — the running coroutine reads _buttonAHeld/_buttonBHeld
        // directly every frame, so nothing else to do here.
        if (_state != MachineState.Idle && _state != MachineState.DyeReplaced) return;

        if (_buttonBHeld && (Time.time - _buttonBPressTime) <= simultaneousWindow)
            OnBothButtonsPressed();
    }

    public void OnDualButtonAReleased()
    {
        _buttonAHeld = false;
    }

    public void OnDualButtonBPressed()
    {
        _buttonBHeld = true;
        _buttonBPressTime = Time.time;

        if (_state != MachineState.Idle && _state != MachineState.DyeReplaced) return;

        if (_buttonAHeld && (Time.time - _buttonAPressTime) <= simultaneousWindow)
            OnBothButtonsPressed();
    }

    public void OnDualButtonBReleased()
    {
        _buttonBHeld = false;
    }

    // ──────────────────────────────────────────────
    // Core State Transitions
    // ──────────────────────────────────────────────

    private void OnBothButtonsPressed()
    {
        bool isCycle2 = (_state == MachineState.DyeReplaced);
        if (_state != MachineState.Idle && !isCycle2) return;

        if (currentMode == MachineMode.Inch)
            StartCoroutine(RunInchCycle(isCycle2));
        else
            StartCoroutine(RunSingleCycle(isCycle2));
    }

    // ──────────────────────────────────────────────
    // INCH MODE — continuous while held, pauses on release
    // ──────────────────────────────────────────────

    /// <summary>
    /// INCH MODE — the angle only advances WHILE both dual buttons are held.
    /// A quick tap moves it a little ("one by one press"); holding keeps it
    /// moving continuously (0°→180°→360°) until released, at which point it
    /// simply PAUSES right where it is (no reverse) until pressed again.
    /// Once past 184° on the way up, the rest of the stroke finishes
    /// automatically even without holding (matches the point-of-no-return
    /// idea, just for INCH's up-stroke).
    /// </summary>
    private IEnumerator RunInchCycle(bool isCycle2)
    {
        _state = isCycle2 ? MachineState.AnimatingSecond : MachineState.Animating;
        _inchDescending = true;
        Debug.Log(isCycle2 ? "[DyePress] INCH CYCLE 2 started." : "[DyePress] INCH CYCLE 1 started.");
        if (statusText != null) statusText.text = isCycle2 ? "Cycle 2 (INCH) — hold/press to move" : "Cycle 1 (INCH) — hold/press to move";

        if (!isCycle2) SetDyeOn(true);
        SetPushOn(true);

        float speed = ANGLE_BOTTOM / animationDuration; // deg/sec while actively moving
        bool wasMoving = true;

        while (_dyeAngle < ANGLE_FULL_CYCLE)
        {
            bool held = _buttonAHeld && _buttonBHeld;
            bool pastAutoContinue = !_inchDescending && _dyeAngle > INCH_UP_AUTO_CONTINUE_ANGLE;

            if (held || pastAutoContinue)
            {
                if (!wasMoving && statusText != null)
                    statusText.text = _inchDescending ? "Moving down…" : "Moving up…";
                wasMoving = true;

                _dyeAngle = Mathf.Min(_dyeAngle + speed * Time.deltaTime, ANGLE_FULL_CYCLE);
                UpdateAngleDisplay();

                if (_inchDescending && _dyeAngle >= ANGLE_BOTTOM)
                {
                    _inchDescending = false;
                    SetPushOn(false); // flip bool for compatibility — visuals already scrubbed to the angle
                    Debug.Log("[DyePress] INCH — bottom reached (180°). Continues up if still held (or auto-continues past 184°).");
                }
            }
            else if (wasMoving)
            {
                wasMoving = false;
                Debug.Log("[DyePress] INCH — buttons released, paused.");
                if (statusText != null) statusText.text = "Paused — hold/press both buttons to continue";
            }

            yield return null;
        }

        _dyeAngle = ANGLE_INIT;
        UpdateAngleDisplay();
        ResolveCycleComplete(isCycle2);
    }

    // ──────────────────────────────────────────────
    // SINGLE MODE — one press, full auto-play
    // ──────────────────────────────────────────────

    /// <summary>
    /// SINGLE MODE — one dual-button press triggers the ENTIRE stroke
    /// (0°→180°→360°) automatically. No need to keep holding — press once
    /// and let go, the machine finishes the whole cycle on its own.
    /// </summary>
    private IEnumerator RunSingleCycle(bool isCycle2)
    {
        _state = isCycle2 ? MachineState.AnimatingSecond : MachineState.Animating;
        Debug.Log(isCycle2 ? "[DyePress] SINGLE CYCLE 2 — auto-play, no hold needed." : "[DyePress] SINGLE CYCLE 1 — auto-play, no hold needed.");
        if (statusText != null) statusText.text = isCycle2 ? "Cycle 2 running (SINGLE)" : "Cycle 1 running (SINGLE)";

        if (!isCycle2) SetDyeOn(true);
        SetPushOn(true);

        yield return StartCoroutine(AnimateAngle(ANGLE_INIT, ANGLE_BOTTOM, animationDuration));

        SetPushOn(false); // flip bool at the bottom for compatibility — visuals already at 180° via scrubbing
        if (statusText != null) statusText.text = $"{(isCycle2 ? "Cycle 2" : "Cycle 1")} — returning";

        yield return StartCoroutine(AnimateAngle(ANGLE_BOTTOM, ANGLE_FULL_CYCLE, animationDuration));

        _dyeAngle = ANGLE_INIT;
        UpdateAngleDisplay();
        ResolveCycleComplete(isCycle2);
    }

    /// <summary>Shared "full stroke just completed" resolution — same outcome for both INCH and SINGLE.</summary>
    private void ResolveCycleComplete(bool isCycle2)
    {
        Debug.Log("[DyePress] Full stroke complete, pusher back up.");

        if (isCycle2)
        {
            _state = MachineState.WaitingForReset;
            if (statusText != null) statusText.text = "Cycle 2 complete — press SINGLE button to reset";
        }
        else if (!_initialReattachDone)
        {
            _state = MachineState.WaitingForNewDye;
            if (statusText != null) statusText.text = "Cycle 1 complete — remove & re-insert dye";
        }
        else
        {
            SetDyeOn(true);
            _state = MachineState.DyeReplaced;
            if (statusText != null) statusText.text = "Cycle 1 complete — ready for Cycle 2";
        }
    }

    // ──────────────────────────────────────────────
    // Single Button — final reset (both modes)
    // ──────────────────────────────────────────────

    /// <summary>
    /// By the time the machine reaches WaitingForReset, the pusher is
    /// already fully back up (INCH finished jogging up, or SINGLE
    /// auto-returned) — this button's only remaining job is the FINAL
    /// reset: turn the dye off too, so the same dye can be removed and a
    /// fresh Cycle 1 can begin later.
    /// </summary>
    public void OnSingleButtonPressed()
    {
        if (_state == MachineState.WaitingForReset)
        {
            Debug.Log("[DyePress] RESET — IsPushOn=false + IsDyeOn=false.");
            SetPushOn(false);
            SetDyeOn(false);
            _state = MachineState.Idle;
            if (statusText != null) statusText.text = "Idle";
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
        if (modeToggleButton == null) Debug.Log("[DyePress] modeToggleButton not assigned — mode can still be changed via code/Inspector default, just no physical switch yet.");
        if (modeDisplayText == null) Debug.Log("[DyePress] modeDisplayText not assigned — mode name won't show on the panel.");
        if (angleDisplayText == null) Debug.Log("[DyePress] angleDisplayText not assigned — angle number won't show on the panel.");

        if (string.IsNullOrEmpty(pusherDownStateName) || string.IsNullOrEmpty(pusherUpStateName))
            Debug.LogWarning("[DyePress] pusherDownStateName/pusherUpStateName blank — pusher will NOT be precisely scrubbed to the angle (falls back to plain IsPushOn bool, which can drift). Set these to your Animator's actual state names to fix angle-drift issues.");
        else
            Debug.Log($"[DyePress] Pusher will be scrubbed via Animator.Play('{pusherDownStateName}'/'{pusherUpStateName}') — verify these match your Animator window's state names exactly.");
    }
}
