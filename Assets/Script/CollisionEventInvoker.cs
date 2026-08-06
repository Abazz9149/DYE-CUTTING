using UnityEngine;
using UnityEngine.Events;

public class TriggerEventInvoker : MonoBehaviour
{
    [Header("Filter")]
    public bool filterByTag = false;
    public string requiredTag = "Player";

    [Header("Trigger Events")]
    public UnityEvent onTriggerEnter;
    public UnityEvent onTriggerStay;
    public UnityEvent onTriggerExit;

    private bool IsValid(Collider other)
    {
        if (!filterByTag)
            return true;

        return other.CompareTag(requiredTag);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsValid(other))
            onTriggerEnter?.Invoke();
    }

    private void OnTriggerStay(Collider other)
    {
        if (IsValid(other))
            onTriggerStay?.Invoke();
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsValid(other))
            onTriggerExit?.Invoke();
    }
}