using UnityEngine;

public class CableScaler : MonoBehaviour
{
    public float scaleSpeed = 1f;

    private bool increaseScale;
    private bool decreaseScale;

    void Update()
    {
        Vector3 scale = transform.localScale;

        if (increaseScale)
        {
            scale.x += scaleSpeed * Time.deltaTime;
        }

        if (decreaseScale)
        {
            scale.x -= scaleSpeed * Time.deltaTime;
        }

        // Minimum scale limit
        scale.x = Mathf.Clamp(scale.x, 0.1f, 100f);

        transform.localScale = scale;
    }

    // BUTTON EVENTS
    public void ScaleIncreaseDown()
    {
        increaseScale = true;
    }

    public void ScaleIncreaseUp()
    {
        increaseScale = false;
    }

    public void ScaleDecreaseDown()
    {
        decreaseScale = true;
    }

    public void ScaleDecreaseUp()
    {
        decreaseScale = false;
    }
}