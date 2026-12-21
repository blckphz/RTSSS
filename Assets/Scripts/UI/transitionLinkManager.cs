using UnityEngine;

public class transitionLinkManager : MonoBehaviour
{
    private transitionGameManager transitionManager;
    public GameObject RoundINdicator;

    private void Start()
    {
        transitionManager =
            FindFirstObjectByType<transitionGameManager>();
    }

    // Called by an event at the start of the transition animation.
    public void PlayTransitionWoosh()
    {
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayTransitionWoosh();
    }

    // Called by the transition animation at its peak.
    public void TransitionPeak()
    {
        if (transitionManager == null)
        {
            transitionManager =
                FindFirstObjectByType<transitionGameManager>();
        }

        if (transitionManager == null)
        {
            return;
        }

        // Let transitionGameManager decide whether
        // we are going to combat or returning to the map.
        transitionManager.StartEncounterAtPeak();
        RoundINdicator.SetActive(true);
    }

    // Called by the transition animation when it finishes.
    public void EndTransition()
    {
        if (transitionManager == null)
        {
            transitionManager =
                FindFirstObjectByType<transitionGameManager>();
        }

        if (transitionManager == null)
        {
            return;
        }

        transitionManager.EndTransition();
    }
}
