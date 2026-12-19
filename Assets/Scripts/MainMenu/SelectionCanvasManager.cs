
using UnityEngine;
using UnityEngine.InputSystem;

public class SelectionCanvasManager : MonoBehaviour
{
    [System.Serializable]
    public class SelectableObject
    {
        public SpriteRenderer targetSprite;
        public Collider2D targetCollider;
        public GameObject outline;
        public GameObject info;
    }

    [Header("Selectable Objects")]
    public SelectableObject object1;
    public SelectableObject object2;
    public SelectableObject object3;

    private void Start()
    {
        InitializeObject(object1);
        InitializeObject(object2);
        InitializeObject(object3);
    }

    private void InitializeObject(SelectableObject obj)
    {
        if (obj.targetCollider == null && obj.targetSprite != null)
            obj.targetCollider = obj.targetSprite.GetComponent<Collider2D>();

        if (obj.outline != null)
            obj.outline.SetActive(false);

        if (obj.info != null)
            obj.info.SetActive(false);
    }

    private void Update()
    {
        if (Mouse.current == null || Camera.main == null)
            return;

        ProcessObject(object1);
        ProcessObject(object2);
        ProcessObject(object3);
    }

    private void ProcessObject(SelectableObject obj)
    {
        if (obj.targetSprite == null || obj.targetCollider == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        float distance = Mathf.Abs(
            Camera.main.transform.position.z -
            obj.targetSprite.transform.position.z
        );

        Vector3 worldPosition = Camera.main.ScreenToWorldPoint(
            new Vector3(mousePosition.x, mousePosition.y, distance)
        );

        bool isHovering = obj.targetCollider.OverlapPoint(worldPosition);

        // Show outline while hovering
        if (obj.outline != null)
            obj.outline.SetActive(isHovering);

        // Left click: show information
        if (isHovering && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (obj.info != null)
                obj.info.SetActive(true);
        }

        // Right click: hide information
        if (isHovering && Mouse.current.rightButton.wasPressedThisFrame)
        {
            if (obj.info != null)
                obj.info.SetActive(false);
        }
    }
}
