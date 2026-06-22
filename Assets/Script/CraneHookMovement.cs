using UnityEngine;

public class CraneHookMovement : MonoBehaviour
{
    public float moveSpeed = 3f;

    private bool moveUp;
    private bool moveDown;

    void Update()
    {
        if (moveUp)
        {
            transform.Translate(Vector3.forward* moveSpeed * Time.deltaTime);
        }

        if (moveDown)
        {
            transform.Translate(Vector3.back * moveSpeed * Time.deltaTime);
        }
    }

    // BUTTON EVENTS
    public void UpButtonDown()
    {
        moveUp = true;
    }

    public void UpButtonUp()
    {
        moveUp = false;
    }

    public void DownButtonDown()
    {
        moveDown = true;
    }

    public void DownButtonUp()
    {
        moveDown = false;
    }
}