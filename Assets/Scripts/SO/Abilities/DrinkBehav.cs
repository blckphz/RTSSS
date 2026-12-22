using UnityEngine;

public class DrinkBehav : MonoBehaviour
{
    // Co-op: the other player can't attack while this is in flight.
    private void OnEnable() => AttackWindow.Hold(this);
    private void OnDisable() => AttackWindow.Release(this);

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    }

    // Update is called once per frame
    void Update()
    {
    }
}
