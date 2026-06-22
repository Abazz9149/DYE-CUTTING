using UnityEngine;

using System.Collections.Generic;

/// <summary>
/// Attach this to the Dye Cutting Component root GameObject.
/// Tracks all bolts and enables the component's grab once every bolt is removed.
/// </summary>
public class DyeCuttingComponent : MonoBehaviour
{
    [Header("Bolt Sockets")]
    [Tooltip("Drag all BoltSocket components in the machine here.")]
    public List<BoltSocket> boltSockets = new List<BoltSocket>();

    [Header("Component Grab")]
    [Tooltip("The XRGrabInteractable on this component — will be disabled until all bolts are removed.")]
    public UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable componentGrabInteractable;

    [Header("Visual Feedback (optional)")]
    [Tooltip("A highlight/outline effect that activates when the component becomes grabbable.")]
    public GameObject grabbableHighlight;

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip componentUnlockedSound;

    // ── State ──────────────────────────────────────────────────────────────
    private int _extractedCount = 0;
    private bool _componentUnlocked = false;

    // ──────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        // Disable component grab at start
        if (componentGrabInteractable != null)
        {
            componentGrabInteractable.enabled = false;
            Debug.Log("[DyeCuttingComponent] Component grab DISABLED — waiting for all bolts to be removed.");
        }
        else
        {
            Debug.LogWarning("[DyeCuttingComponent] No XRGrabInteractable assigned. Grab enable won't work.");
        }

        // Hide highlight until unlocked
        if (grabbableHighlight != null)
            grabbableHighlight.SetActive(false);

        // Subscribe to each bolt's extraction event
        foreach (var socket in boltSockets)
        {
            if (socket != null)
                socket.OnBoltExtracted += HandleBoltExtracted;
        }
    }

    private void OnDestroy()
    {
        foreach (var socket in boltSockets)
        {
            if (socket != null)
                socket.OnBoltExtracted -= HandleBoltExtracted;
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    private void HandleBoltExtracted(BoltSocket extractedBolt)
    {
        _extractedCount++;

        int remaining = boltSockets.Count - _extractedCount;
        Debug.Log($"[DyeCuttingComponent] Bolt removed. {remaining} bolt(s) remaining.");

        if (_extractedCount >= boltSockets.Count)
        {
            UnlockComponent();
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    private void UnlockComponent()
    {
        if (_componentUnlocked) return;
        _componentUnlocked = true;

        Debug.Log("[DyeCuttingComponent] All bolts removed! Component grab ENABLED.");

        // Re-enable grab
        if (componentGrabInteractable != null)
            componentGrabInteractable.enabled = true;

        // Show highlight
        if (grabbableHighlight != null)
            grabbableHighlight.SetActive(true);

        // Play unlock sound
        if (audioSource != null && componentUnlockedSound != null)
            audioSource.PlayOneShot(componentUnlockedSound);
    }

    // ── Editor helper: auto-populate bolt list ─────────────────────────────
    [ContextMenu("Auto-Find Bolt Sockets in Children")]
    private void AutoFindBolts()
    {
        boltSockets = new List<BoltSocket>(GetComponentsInChildren<BoltSocket>());
        Debug.Log($"[DyeCuttingComponent] Found {boltSockets.Count} BoltSocket(s).");
    }
}
