// LiftButton.cs
using UnityEngine;

public class LiftButton : MonoBehaviour
{
    [Header("Reference")]
    public DieTransferManager dieTransferManager;

    public void PressUp()
    {
        dieTransferManager.LiftUp();
    }

    public void PressDown()
    {
        dieTransferManager.LiftDown();
    }
}