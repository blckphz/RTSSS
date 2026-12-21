using UnityEngine;

public class MapController : MonoBehaviour
{
    [Header("Map References")]

    [Tooltip(
        "The root GameObject containing the entire map."
    )]
    [SerializeField]
    private GameObject mapRoot;

    [Header("Startup")]

    [Tooltip(
        "If enabled, the map will be visible when the scene starts."
    )]
    [SerializeField]
    private bool showMapOnStart = true;

    private void Awake()
    {
        if (mapRoot == null)
        {
            mapRoot = gameObject;
        }
    }

    private void Start()
    {
        if (showMapOnStart)
        {
            ShowMap();
        }
        else
        {
            HideMap();
        }
    }

    public void ShowMap()
    {
        if (mapRoot == null)
        {
            return;
        }

        mapRoot.SetActive(true);
    }

    public void HideMap()
    {
        if (mapRoot == null)
        {
            return;
        }

        mapRoot.SetActive(false);
    }

    public void ToggleMap()
    {
        if (mapRoot == null)
        {
            return;
        }

        if (mapRoot.activeSelf)
        {
            HideMap();
        }
        else
        {
            ShowMap();
        }
    }

    public bool IsMapVisible()
    {
        if (mapRoot == null)
        {
            return false;
        }

        return mapRoot.activeSelf;
    }
}