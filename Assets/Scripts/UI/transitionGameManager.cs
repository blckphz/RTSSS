using System.Collections;
using UnityEngine;

public class transitionGameManager : MonoBehaviour
{
    [Header("Map")]
    [SerializeField]
    private GameObject mapCanvas;

    [Header("Transition")]
    [SerializeField]
    private GameObject transitionObject;

    [Header("Managers")]
    [SerializeField]
    private GameStateManager gameStateManager;

    [SerializeField]
    private EncounterManager encounterManager;

    // false = Map -> Combat
    //
    // true = Combat -> Map

    private bool returningToMap;

    private void Awake()
    {
        if (gameStateManager == null)
        {
            gameStateManager =
                FindFirstObjectByType<GameStateManager>();
        }

        if (encounterManager == null)
        {
            encounterManager =
                FindFirstObjectByType<EncounterManager>();
        }
    }

    public void TransitionPeakProcess()
    {
        returningToMap = false;

        if (transitionObject != null)
        {
            transitionObject.SetActive(true);
        }
    }

    public void TransitionToMap()
    {
        returningToMap = true;

        if (transitionObject != null)
        {
            transitionObject.SetActive(true);
        }
    }

    //
    // This method is called by the animation event through
    // transitionLinkManager.
    //

    public void StartEncounterAtPeak()
    {
        if (returningToMap)
        {
            EnableMap();

            if (gameStateManager == null)
            {
                gameStateManager =
                    FindFirstObjectByType<GameStateManager>();
            }

            if (gameStateManager != null)
            {
                gameStateManager.SetGameState(
                    GameStateManager.GameState.Map
                );
            }

            return;
        }

        DisableMap();

        if (gameStateManager == null)
        {
            gameStateManager =
                FindFirstObjectByType<GameStateManager>();
        }

        if (gameStateManager == null)
        {
            return;
        }

        gameStateManager.StartCombat();
    }

    private void EnableMap()
    {
        if (mapCanvas == null)
        {
            return;
        }

        mapCanvas.SetActive(true);

        StartCoroutine(
            CheckMapNextFrame()
        );
    }

    private void DisableMap()
    {
        if (mapCanvas == null)
        {
            return;
        }

        mapCanvas.SetActive(false);
    }

    private IEnumerator CheckMapNextFrame()
    {
        yield return null;

        if (mapCanvas == null)
        {
            yield break;
        }
    }

    public void EndTransition()
    {
        if (transitionObject != null)
        {
            transitionObject.SetActive(false);
        }
    }
}