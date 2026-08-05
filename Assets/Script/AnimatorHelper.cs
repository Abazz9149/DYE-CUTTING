// using UnityEngine;

// public class AnimatorHelper : MonoBehaviour {
//     public Animator targetAnimator;

//     public void SetBoolTrue(string name) => targetAnimator.SetBool(name, true);
//     public void SetBoolFalse(string name) => targetAnimator.SetBool(name, false);

//     public void SetBoolToggle(string name) => targetAnimator.SetBool(name, !targetAnimator.GetBool(name));

// }



// // new script



using UnityEngine;
using UnityEngine.Events;

public class AnimatorHelper : MonoBehaviour
{
    [Header("Animator")]
    public Animator targetAnimator;

    [Header("Die Transfer")]
    public DieTransferManager dieTransferManager;

    [Header("Animator Parameter")]
    public string liftBoolName = "IsTrollyUp";

    [Header("Events")]
    public UnityEvent OnToggleTrue;
    public UnityEvent OnToggleFalse;

    public void SetBoolTrue(string name) => targetAnimator.SetBool(name, true);
    public void SetBoolFalse(string name) => targetAnimator.SetBool(name, false);

    // public void SetBoolToggle(string name) => targetAnimator.SetBool(name, !targetAnimator.GetBool(name));
    public void SetBoolToggle(string name)
    {
        bool newValue = !targetAnimator.GetBool(name);

        targetAnimator.SetBool(name, newValue);

        if (newValue)
            OnToggleTrue?.Invoke();
        else
            OnToggleFalse?.Invoke();
    }


    // -----------------------------
    // UP
    // -----------------------------

    public void LiftUp()
    {
        targetAnimator.SetBool(liftBoolName, true);

        if (dieTransferManager != null)
        {
            dieTransferManager.LiftUp();
        }
    }

    // -----------------------------
    // DOWN
    // -----------------------------

    public void LiftDown()
    {
        targetAnimator.SetBool(liftBoolName, false);

        if (dieTransferManager != null)
        {
            dieTransferManager.LiftDown();
        }
    }

    // -----------------------------
    // OPTIONAL TOGGLE
    // -----------------------------

    public void ToggleLift()
    {
        bool current = targetAnimator.GetBool(liftBoolName);

        targetAnimator.SetBool(liftBoolName, !current);

        if (!current)
        {
            dieTransferManager.LiftUp();
        }
        else
        {
            dieTransferManager.LiftDown();
        }
    }
}