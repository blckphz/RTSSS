using UnityEngine;
using static GameStateManager;

public class GameOverManager : MonoBehaviour
{
    [Header("References")]

    [SerializeField]
    private GameStateManager gameStateManager;

    [SerializeField]
    private UpdateManager updateManager;

    [Header("Game Over UI")]

    [SerializeField]
    private GameObject gameOverCanvas;

    private void Awake()
    {
        if (gameStateManager == null)
        {
            gameStateManager =
                FindFirstObjectByType<GameStateManager>();
        }

        if (updateManager == null)
        {
            updateManager =
                FindFirstObjectByType<UpdateManager>();
        }

        if (gameOverCanvas != null)
        {
            gameOverCanvas.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (gameStateManager == null)
        {
            gameStateManager =
                FindFirstObjectByType<GameStateManager>();
        }

        if (gameStateManager != null)
        {
            gameStateManager.OnGameStateChanged +=
                HandleGameStateChanged;

            HandleGameStateChanged(
                gameStateManager.CurrentState
            );
        }
    }

    private void OnDisable()
    {
        if (gameStateManager != null)
        {
            gameStateManager.OnGameStateChanged -=
                HandleGameStateChanged;
        }
    }

    private void HandleGameStateChanged(
        GameState newState
    )
    {
        if (
            newState ==
            GameState.GameOver
        )
        {
            ShowGameOverCanvas();
        }
        else
        {
            HideGameOverCanvas();
        }
    }

    private void ShowGameOverCanvas()
    {
        if (gameOverCanvas == null)
        {
            return;
        }

        gameOverCanvas.SetActive(true);
    }

    private void HideGameOverCanvas()
    {
        if (gameOverCanvas == null)
        {
            return;
        }

        gameOverCanvas.SetActive(false);
    }

    public void BackToMenu()
    {
        if (updateManager == null)
        {
            updateManager =
                FindFirstObjectByType<UpdateManager>();
        }

        if (updateManager != null)
        {
            updateManager.ResetAllUpgrades();
        }

        if (gameStateManager == null)
        {
            gameStateManager =
                FindFirstObjectByType<GameStateManager>();
        }

        if (gameStateManager != null)
        {
            gameStateManager.SetGameState(
                GameState.MainMenu
            );
        }

        HideGameOverCanvas();

        RunFlow.ReturnToMainMenu();
    }
}
