
using UnityEngine;
using UnityEngine.InputSystem;

public class SelectionCanvasManager : MonoBehaviour
{
    [Header("References")]
    public SpriteRenderer targetSprite;
    public Collider2D targetCollider;
    public GameObject outline;
    public GameObject info;

    private bool isSelected = false;

    private void Start()
    {
        // Automatically find the collider if not assigned
        if (targetCollider == null && targetSprite != null)
            targetCollider = targetSprite.GetComponent<Collider2D>();

        if (outline != null)
            outline.SetActive(false);

        if (info != null)
            info.SetActive(false);
    }

    private void Update()
    {
        if (Mouse.current == null || Camera.main == null ||
            targetSprite == null || targetCollider == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        float distance = Mathf.Abs(
            Camera.main.transform.position.z - targetSprite.transform.position.z
        );

        Vector3 worldPosition = Camera.main.ScreenToWorldPoint(
            new Vector3(mousePosition.x, mousePosition.y, distance)
        );

        bool isHovering = targetCollider.OverlapPoint(worldPosition);

        // Outline only while hovering
        if (outline != null)
            outline.SetActive(isHovering);

        // Select on left click
        if (isHovering && Mouse.current.leftButton.wasPressedThisFrame)
        {
            isSelected = true;

            if (info != null)
                info.SetActive(true);

        }

        if (isHovering && Mouse.current.rightButton.wasPressedThisFrame)
        {
            isSelected = false;

            if (info != null)
                info.SetActive(false);

        }

    }
}
