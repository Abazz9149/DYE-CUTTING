// ─────────────────────────────────────────────────────────────────
// ProgressiveSocketUnlocker.cs  (upgraded — replaces previous ver.)
// Attach to the PARENT grabbable component
// ─────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class ProgressiveSocketUnlocker : MonoBehaviour
{
    [Header("Unlock Settings")]
    public int requiredAttachCount = 2;

    [Header("Child Nut Sockets (auto-collected if empty)")]
    public List<BoltNutSocket> nutSockets = new();

    // ── internals ──────────────────────────────────────────────────
    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grab;
    private UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor _lastSocket;
    private int  _attachCount;
    private bool _nutsUnlocked;
    private int  _tightenedCount;

    // ──────────────────────────────────────────────────────────────
    void Awake()
    {
        _grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (_grab == null)
        {
            Debug.LogError($"[ProgressiveSocketUnlocker] No XRGrabInteractable on {gameObject.name}!");
            enabled = false;
            return;
        }

        // Auto-collect BoltNutSocket children if not assigned
        if (nutSockets.Count == 0)
            nutSockets.AddRange(GetComponentsInChildren<BoltNutSocket>(includeInactive: true));

        // Disable all nut sockets at start
        SetNutSocketsActive(false);

        _grab.selectEntered.AddListener(OnSocketed);
        _grab.selectExited.AddListener(OnUnsocketed);
    }

    void OnDestroy()
    {
        if (_grab == null) return;
        _grab.selectEntered.RemoveListener(OnSocketed);
        _grab.selectExited.RemoveListener(OnUnsocketed);
    }

    // ── XRI parent socket callbacks ────────────────────────────────
    private void OnSocketed(SelectEnterEventArgs args)
    {
        if (_nutsUnlocked) return;
        if (args.interactorObject is not UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor socket) return;

        if (_lastSocket == null || _lastSocket != (UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)socket)
        {
            _lastSocket  = socket;
            _attachCount = 1;
        }
        else
        {
            _attachCount++;
        }

        Debug.Log($"[ProgressiveSocketUnlocker] Attach #{_attachCount}/{requiredAttachCount}");

        if (_attachCount >= requiredAttachCount)
            UnlockNuts();
    }

    private void OnUnsocketed(SelectExitEventArgs args) { }

    // ── Unlock nut sockets ─────────────────────────────────────────
    private void UnlockNuts()
    {
        _nutsUnlocked = true;
        SetNutSocketsActive(true);

        // Subscribe to each nut's tightened event
        foreach (var nut in nutSockets)
            nut.OnBoltTightened += HandleBoltTightened;

        Debug.Log("[ProgressiveSocketUnlocker] Nut sockets UNLOCKED — insert bolts!");
        OnNutsUnlocked();
    }

    // ── Called each time a bolt fully tightens ────────────────────
    private void HandleBoltTightened(BoltNutSocket nut)
    {
        _tightenedCount++;
        Debug.Log($"[ProgressiveSocketUnlocker] Bolts tightened: {_tightenedCount}/{nutSockets.Count}");

        if (_tightenedCount >= nutSockets.Count)
            DisableParentGrabbable();
    }

    // ── All bolts done — lock the parent component ────────────────
    private void DisableParentGrabbable()
    {
        _grab.enabled = false;

        // Also disable the parent's own colliders so it can't be grabbed physically
        foreach (var col in GetComponents<Collider>())
            col.enabled = false;

        Debug.Log($"[ProgressiveSocketUnlocker] All bolts tightened — '{gameObject.name}' is now LOCKED IN PLACE.");
        OnAllBoltsTightened();
    }

    // ── Virtuals for subclass extension ───────────────────────────
    protected virtual void OnNutsUnlocked() { }
    protected virtual void OnAllBoltsTightened() { }

    // ── Helpers ───────────────────────────────────────────────────
    private void SetNutSocketsActive(bool active)
    {
        foreach (var nut in nutSockets)
            if (nut != null) nut.gameObject.SetActive(active);
    }

    // ── Public API ────────────────────────────────────────────────
    public void ResetProgress()
    {
        _attachCount    = 0;
        _tightenedCount = 0;
        _lastSocket     = null;
        _nutsUnlocked   = false;
        _grab.enabled   = true;

        foreach (var nut in nutSockets)
        {
            nut.OnBoltTightened -= HandleBoltTightened;
            nut.gameObject.SetActive(false);
        }
    }

    public void ForceUnlockNuts() => UnlockNuts();
}