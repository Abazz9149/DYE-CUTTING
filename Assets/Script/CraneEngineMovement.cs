using UnityEngine;

public class CraneEngineMovement : MonoBehaviour
{
    public float moveSpeed = 5f;

    private bool moveLeft;
    private bool moveRight;

    void Update()
    {
        if (moveLeft)
        {
            transform.Translate(Vector3.forward * moveSpeed * Time.deltaTime);
        }

        if (moveRight)
        {
            transform.Translate(Vector3.back * moveSpeed * Time.deltaTime);
        }
    }

    // BUTTON EVENTS
    public void LeftButtonDown()
    {
        moveLeft = true;
    }

    public void LeftButtonUp()
    {
        moveLeft = false;
    }

    public void RightButtonDown()
    {
        moveRight = true;
    }

    public void RightButtonUp()
    {
        moveRight = false;
    }
}