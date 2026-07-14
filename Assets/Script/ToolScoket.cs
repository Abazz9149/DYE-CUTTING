using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Attach this to each Bolt's socket attachment point.
/// Handles tool attachment detection, rotation animation, and bolt extraction.
/// </summary>
public class ToolSocket : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The bolt GameObject that will rotate and move out.")]
    public Transform bolt;

    [Tooltip("The tool tag or XRGrabInteractable name used to identify the wrench/tool.")]
    public string toolTag = "WrenchTool";

    [Header("Rotation Settings")]
    [Tooltip("Degrees per second the bolt rotates when being unscrewed.")]
    public float rotationSpeed = 180f;

    [Tooltip("Total degrees the bolt must rotate before it starts moving out.")]
    public float totalRotationNeeded = 720f; // 2 full turns

    [Header("Extraction Settings")]
    [Tooltip("Local direction the bolt moves out after rotating enough (usually Vector3.up or Vector3.forward).")]
    public Vector3 extractionDirection = Vector3.up;

    [Tooltip("Distance the bolt travels to be considered fully out.")]
    public float extractionDistance = 0.05f;

    [Tooltip("Speed the bolt moves outward in metres per second.")]
    public float extractionSpeed = 0.02f;

    [Header("Reusability")]
    [Tooltip("Agar true hai, tool re-attach karne par bolt reset hoke phir se use ho sakta hai.")]
    public bool allowReuse = true;

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip screwingSound;
    public AudioClip boltRemovedSound;

    // ── State ──────────────────────────────────────────────────────────────
    private float _rotationDone = 0f;
    private float _extractionDone = 0f;
    private bool _toolAttached = false;
    private bool _fullyExtracted = false;

    private UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor _socketInteractor;
    private Vector3 _startLocalPos;
    private Quaternion _startLocalRot; // reset ke liye original rotation bhi store karni padegi

    // Raised when this bolt is fully removed
    public System.Action<ToolSocket> OnBoltExtracted;

    // ──────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        _socketInteractor = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>();

        if (_socketInteractor == null)
        {
            Debug.LogError($"[ToolSocket] No XRSocketInteractor found on {gameObject.name}. Please add one.");
            return;
        }

        _socketInteractor.selectEntered.AddListener(OnToolAttached);
        _socketInteractor.selectExited.AddListener(OnToolDetached);

        if (bolt != null)
        {
            _startLocalPos = bolt.localPosition;
            _startLocalRot = bolt.localRotation;
        }
    }

    private void OnDestroy()
    {
        if (_socketInteractor != null)
        {
            _socketInteractor.selectEntered.RemoveListener(OnToolAttached);
            _socketInteractor.selectExited.RemoveListener(OnToolDetached);
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    private void OnToolAttached(SelectEnterEventArgs args)
    {
        // Verify the grabbed object is actually the wrench tool
        if (args.interactableObject.transform.CompareTag(toolTag))
        {
            // Agar bolt pehle se fully extracted hai aur reuse allowed hai,
            // toh phir se use karne se pehle bolt ko reset kar do
            if (_fullyExtracted && allowReuse)
            {
                ResetBolt();
            }

            // Agar reuse allowed nahi hai aur already extracted ho chuka hai, toh kuch mat karo
            if (_fullyExtracted && !allowReuse)
                return;

            _toolAttached = true;
            PlayLoopSound(screwingSound);
        }
    }

    private void OnToolDetached(SelectExitEventArgs args)
    {
        _toolAttached = false;
        StopLoopSound();
    }

    // ──────────────────────────────────────────────────────────────────────
    private void Update()
    {
        if (_fullyExtracted || !_toolAttached || bolt == null)
            return;

        float dt = Time.deltaTime;

        // ── Phase 1: Rotate ───────────────────────────────────────────────
        if (_rotationDone < totalRotationNeeded)
        {
            float step = rotationSpeed * dt;
            bolt.Rotate(Vector3.forward, step, Space.Self);
            _rotationDone += step;
            // return; // wait until rotation is done before moving
        }

        // ── Phase 2: Extract ──────────────────────────────────────────────
        if (_extractionDone < extractionDistance)
        {
            float moveStep = extractionSpeed * dt;
            bolt.localPosition += extractionDirection.normalized * moveStep;
            _extractionDone += moveStep;
            return;
        }

        // ── Phase 3: Fully removed ────────────────────────────────────────
        FinalizeBoltRemoval();
    }

    // ──────────────────────────────────────────────────────────────────────
    private void FinalizeBoltRemoval()
    {
        _fullyExtracted = true;
        _toolAttached = false;

        StopLoopSound();
        if (audioSource != null && boltRemovedSound != null)
            audioSource.PlayOneShot(boltRemovedSound);

        // Disable socket so tool can't re-attach
        // if (_socketInteractor != null)
        //     _socketInteractor.enabled = false;

        Debug.Log($"[ToolSocket] Bolt '{bolt.name}' fully extracted.");
        OnBoltExtracted?.Invoke(this);
    }

    // ──────────────────────────────────────────────────────────────────────
    // Bolt ko wapas original position/rotation pe le jaake state reset karta hai,
    // taaki poora unscrew-extract process phir se ho sake.
    public void ResetBolt()
    {
        if (bolt == null) return;

        bolt.localPosition = _startLocalPos;
        bolt.localRotation = _startLocalRot;

        _rotationDone = 0f;
        _extractionDone = 0f;
        _fullyExtracted = false;

        Debug.Log($"[ToolSocket] Bolt '{bolt.name}' reset — ready to use again.");
    }

    // ──────────────────────────────────────────────────────────────────────
    private void PlayLoopSound(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.Play();
    }

    private void StopLoopSound()
    {
        if (audioSource == null) return;
        audioSource.loop = false;
        audioSource.Stop();
    }

    // ── Public helpers ─────────────────────────────────────────────────────
    public bool IsExtracted => _fullyExtracted;
}