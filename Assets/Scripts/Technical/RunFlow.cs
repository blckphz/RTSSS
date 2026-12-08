using UnityEngine;
using UnityEngine.SceneManagement;

// Shared steps for leaving a run, used by the game over screen and the
// run complete screen.
public static class RunFlow
{
    private const string MainMenuSceneName = "MainMenuScene";

    public static void ReturnToMainMenu()
    {
        // A paused or slowed game would freeze the transition animation.
        Time.timeScale = 1f;

        // The transition object comes from the menu scene and may be
        // switched off while the game scene is running.
        TransitionManager transition =
            Object.FindFirstObjectByType<TransitionManager>(
                FindObjectsInactive.Include
            );

        if (transition != null)
        {
            // Plays the transition; its animation event loads the menu.
            transition.PlayBackTransition();
            return;
        }

        // The game scene was started on its own (for example from the
        // editor), so there is no transition to play.
        SceneManager.LoadScene(MainMenuSceneName);
    }
}
