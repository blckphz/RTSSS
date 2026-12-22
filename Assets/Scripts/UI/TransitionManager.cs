using UnityEngine;
using UnityEngine.SceneManagement;

public class TransitionManager : MonoBehaviour
{
    [Header("Main Menu")]
    public MainMenuClassSelector mainMenuClassSelector;

    [Header("Transition")]
    [SerializeField] private Animator transitionAnimator;

    [Header("Scenes")]
    [SerializeField] private string mainMenuScene = "MainMenuScene";
    [SerializeField] private string gameScene = "GameScene";

    private Transform grandParent;

    private void Awake()
    {
        grandParent = transform.parent != null
            ? transform.parent.parent
            : null;

        if (grandParent != null)
        {
            DontDestroyOnLoad(grandParent.gameObject);
        }
    }

    public void CallTransition()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        if (currentScene == mainMenuScene)
        {
            if (mainMenuClassSelector != null)
            {
                mainMenuClassSelector.StartGamePressed();
            }
        }
        else if (currentScene == gameScene)
        {
            PlayBackTransition();
        }
    }

    public void PlayBackTransition()
    {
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
        }
    }

    // Called by an event at the start of the transition animation.
    public void PlayTransitionWoosh()
    {
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayTransitionWoosh();

        // The scene is about to change: fade the music out instead of
        // letting it cut off when the scene unloads.
        musicManager.FadeOutAllMusic();
    }

    public void MoveScene()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        Time.timeScale = 1f;

        if (currentScene == mainMenuScene)
        {
            // Classes, co-op player 2 and the run seed go in before the load.
            // Only for a new run: Continue loads the save instead.
            GameSession session = GameSession.Instance;

            bool newRun = session != null && session.NewRunPending && !session.IsLoadingSavedRun;

            if (mainMenuClassSelector != null && newRun &&
                !mainMenuClassSelector.PrepareRun() &&
                CoopSession.IsOnline && !CoopNet.IsHost)
            {
                // Online: the host starts the run. The client stays behind
                // the transition until the host's start arrives, which
                // loads the game scene for both.
                Debug.Log("Online co-op: waiting for the host to start the run.");
                WaitForHost(true);
                return;
            }

            WaitForHost(false);
            SceneManager.LoadScene(gameScene);
        }
        else if (currentScene == gameScene)
        {
            SceneManager.LoadScene(mainMenuScene);
        }
    }

    // Online client behind the transition: if the host leaves, back to
    // the menu instead of waiting forever.
    private bool waitingForHost;

    private void WaitForHost(bool wait)
    {
        if (waitingForHost == wait)
            return;

        waitingForHost = wait;

        if (wait)
            CoopSession.OnPeerChanged += OnPeerChangedWhileWaiting;
        else
            CoopSession.OnPeerChanged -= OnPeerChangedWhileWaiting;
    }

    private void OnPeerChangedWhileWaiting(bool connected)
    {
        if (connected)
            return;

        WaitForHost(false);
        Debug.Log("Online co-op: the host left before starting the run.");
        SceneManager.LoadScene(mainMenuScene);
    }

    private void OnDestroy()
    {
        WaitForHost(false);
    }

    // True while the scene transition still covers (part of) the
    // screen. The upgrade cards and the tutorial wait for it.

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

    public void FetchTransition()
    {
        if (grandParent != null)
        {
            grandParent.gameObject.SetActive(true);
        }

        if (transitionAnimator != null)
        {
            transitionAnimator.Rebind();
            transitionAnimator.Update(0f);
        }
    }
}
