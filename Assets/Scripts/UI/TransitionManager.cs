
using UnityEngine;
using UnityEngine.SceneManagement;

public class TransitionManager : MonoBehaviour
{
    // ============================================================
    // REFERENCES
    // ============================================================

    [Header("Main Menu")]
    public MainMenuClassSelector mainMenuClassSelector;

    [Header("Transition")]
    [SerializeField] private Animator transitionAnimator;

    [Header("Scenes")]
    [SerializeField] private string mainMenuScene = "MainMenuScene";
    [SerializeField] private string gameScene = "GameScene";

    // ============================================================
    // INTERNAL
    // ============================================================

    private Transform grandParent;

    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        Debug.Log("[TransitionManager] Awake called.");

        grandParent = transform.parent != null
            ? transform.parent.parent
            : null;

        if (grandParent != null)
        {
            DontDestroyOnLoad(grandParent.gameObject);

            Debug.Log("[TransitionManager] Persistent object: " + grandParent.name);
        }
        else
        {
            Debug.LogWarning("[TransitionManager] Grandparent not found!");
        }

        Debug.Log("[TransitionManager] Current scene: " +
                  SceneManager.GetActiveScene().name);
    }

    // ============================================================
    // CALL TRANSITION
    // ============================================================

    public void CallTransition()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        Debug.Log("[TransitionManager] CallTransition called.");
        Debug.Log("[TransitionManager] Current scene: " + currentScene);


        if (currentScene == mainMenuScene)
        {
            Debug.Log("[TransitionManager] Main Menu -> Game Scene");

            if (mainMenuClassSelector != null)
            {
                mainMenuClassSelector.StartGamePressed();
            }
            else
            {
                Debug.LogError("[TransitionManager] MainMenuClassSelector missing!");
            }
        }
        else if (currentScene == gameScene)
        {
            Debug.Log("[TransitionManager] Game Scene -> Main Menu");

            PlayBackTransition();
        }
        else
        {
            Debug.LogError("[TransitionManager] Unknown scene: " + currentScene);
        }
    }

    // ============================================================
    // BACK TRANSITION
    // ============================================================

    public void PlayBackTransition()
    {
        Debug.Log("[TransitionManager] PlayBackTransition called.");



        // Ensure game is not paused.
        Time.timeScale = 1f;

        // Reactivate transition hierarchy.
        if (grandParent != null)
        {
            grandParent.gameObject.SetActive(true);
        }

        if (transitionAnimator != null)
        {
            transitionAnimator.gameObject.SetActive(true);

            transitionAnimator.Rebind();
            transitionAnimator.Update(0f);

            // Replace "Transition" with your actual Animator state name.
            transitionAnimator.Play("Transition", 0, 0f);

            Debug.Log("[TransitionManager] Back transition animation started.");
        }
    }

    // ============================================================
    // MOVE SCENE
    // ANIMATION EVENT
    // ============================================================

    public void MoveScene()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        Debug.Log("[TransitionManager] MoveScene called.");
        Debug.Log("[TransitionManager] Current scene: " + currentScene);

        Time.timeScale = 1f;

        if (currentScene == mainMenuScene)
        {
            Debug.Log("[TransitionManager] Loading Game Scene: " + gameScene);

            SceneManager.LoadScene(gameScene);
        }
        else if (currentScene == gameScene)
        {
            Debug.Log("[TransitionManager] Loading Main Menu: " + mainMenuScene);

            SceneManager.LoadScene(mainMenuScene);
        }
    }

    // ============================================================
    // IS PLAYING
    //
    // True while the scene transition still covers (part of) the
    // screen. The upgrade cards and the tutorial wait for it.
    // ============================================================

    public bool IsTransitionPlaying()
    {
        if (transitionAnimator == null ||
            !transitionAnimator.isActiveAndEnabled)
        {
            return false;
        }

        if (transitionAnimator.IsInTransition(0))
            return true;

        AnimatorStateInfo state =
            transitionAnimator.GetCurrentAnimatorStateInfo(0);

        return state.IsName("Transition") && state.normalizedTime < 1f;
    }

    // Also works when the game scene was started on its own (no
    // transition object, so nothing is playing).
    public static bool IsAnyTransitionPlaying()
    {
        TransitionManager manager =
            FindFirstObjectByType<TransitionManager>();

        return manager != null && manager.IsTransitionPlaying();
    }

    // ============================================================
    // FETCH / RESET TRANSITION
    // ============================================================

    public void FetchTransition()
    {
        Debug.Log("[TransitionManager] FetchTransition called.");

        if (grandParent != null)
        {
            grandParent.gameObject.SetActive(true);
        }

        if (transitionAnimator != null)
        {
            transitionAnimator.Rebind();
            transitionAnimator.Update(0f);
        }


        Debug.Log("[TransitionManager] Transition reset.");
    }
}
