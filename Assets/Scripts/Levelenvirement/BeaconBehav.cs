using UnityEngine;

public class BeaconBehav : MonoBehaviour
{
    public static BeaconBehav Instance { get; private set; }

    private HealthManager healthManager;

    public HealthManager Health
    {
        get
        {
            if (healthManager == null)
                healthManager = GetComponent<HealthManager>();

            return healthManager;
        }
    }

    private void Awake()
    {
        healthManager = GetComponent<HealthManager>();
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool IsAlive()
    {
        return Health != null && Health.IsAlive();
    }

    public Vector3 GetWorldPosition()
    {
        return transform.position;
    }

    public GameObject GetTargetObject()
    {
        return gameObject;
    }
}