using UnityEngine;
using UnityEngine.EventSystems;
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

    // The info is opened and closed with its FieldNotesPanel juice when
    // it has one, else just turned on and off.
    private static void ShowInfo(SelectableObject obj, bool show, bool instant = false)
    {
        if (obj == null || obj.info == null)
            return;

        FieldNotesPanel panel = obj.info.GetComponent<FieldNotesPanel>();

        if (panel == null)
            obj.info.SetActive(show);
        else if (show)
            panel.Open();
        else if (instant)
            panel.CloseNow();
        else
            panel.Close();
    }

    // Closes every info page (the Back button calls this).
    public void HideAllInfo()
    {
        ShowInfo(object1, false);
        ShowInfo(object2, false);
        ShowInfo(object3, false);
    }

    private void OnDisable()
    {
        ShowInfo(object1, false, true);
        ShowInfo(object2, false, true);
        ShowInfo(object3, false, true);
    }

    [Header("Co-op")]
    [Tooltip("The class picker. Clicking a player's hero (player 1's PlayerObject " +
             "or player 2's copy) makes the class bar and notes edit that player. " +
             "Empty = found in the scene.")]
    [SerializeField] private squadsetter picker;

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

        ShowInfo(obj, false, true);
    }

    private void Update()
    {
        if (Mouse.current == null || Camera.main == null)
            return;

        ProcessObject(object1);
        ProcessObject(object2);
        ProcessObject(object3);
    }

    // Co-op: the clicked hero's player is the one the class bar edits.
    private void EditPlayerOf(SelectableObject obj)
    {
        if (picker == null)
        {
            foreach (squadsetter setter in FindObjectsByType<squadsetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (setter.PlayerIndex == 0)
                    picker = setter;
            }
        }

        if (picker == null)
            return;

        GameObject hero = obj.targetSprite.gameObject;

        if (hero == picker.PlayerWorld)
            picker.EditPlayer(0);
        else if (hero == picker.Player2World)
            picker.EditPlayer(1);
    }

    private void ProcessObject(SelectableObject obj)
    {
        if (obj.targetSprite == null || obj.targetCollider == null)
            return;

        // Player 2's hero is hidden while Co-op is off.
        if (!obj.targetSprite.gameObject.activeInHierarchy)
        {
            if (obj.outline != null)
                obj.outline.SetActive(false);

            return;
        }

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

        // Clicks on UI in front of it (the notes, a button) are not for it.
        bool overUI = EventSystem.current != null &&
                      EventSystem.current.IsPointerOverGameObject();

        // Left click: show information
        if (isHovering && !overUI && Mouse.current.leftButton.wasPressedThisFrame)
        {
            EditPlayerOf(obj);
            ShowInfo(obj, true);
        }

        // Right click: hide information
        if (isHovering && !overUI && Mouse.current.rightButton.wasPressedThisFrame)
            ShowInfo(obj, false);
    }
}
