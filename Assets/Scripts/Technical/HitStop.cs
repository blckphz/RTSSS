using System.Collections;
using UnityEngine;

// A very short slow-down of the whole game when a hit lands, so impacts
// read as heavy. Overlapping hits (chain lightning, explosions) extend the
// current stop instead of stacking. Pausing and the speed toggle always
// win: the stop only restores the time scale it changed itself.
public sealed class HitStop : MonoBehaviour
{
    private const float StopTimeScale = 0.05f;
    private const float MaxStop = 0.14f;

    private static HitStop runner;

    private float endTime;
    private float savedTimeScale = 1f;
    private bool stopping;

    public static void Request(float seconds)
    {
        if (seconds <= 0f || EscManager.isPaused || Time.timeScale <= 0f)
            return;

        if (runner == null)
        {
            var go = new GameObject("HitStop");
            go.hideFlags = HideFlags.HideInHierarchy;
            runner = go.AddComponent<HitStop>();
        }

        runner.Begin(Mathf.Min(seconds, MaxStop));
    }

    private void Begin(float seconds)
    {
        float end = Time.unscaledTime + seconds;

        if (stopping)
        {
            endTime = Mathf.Max(endTime, end);
            return;
        }

        stopping = true;
        endTime = end;
        savedTimeScale = Time.timeScale;
        Time.timeScale = StopTimeScale;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        while (Time.unscaledTime < endTime)
            yield return null;

        stopping = false;

        // Paused or speed changed during the stop: leave it alone.
        if (!EscManager.isPaused && Mathf.Approximately(Time.timeScale, StopTimeScale))
            Time.timeScale = savedTimeScale;
    }

    private void OnDisable()
    {
        if (stopping && Mathf.Approximately(Time.timeScale, StopTimeScale))
            Time.timeScale = savedTimeScale;
        stopping = false;
    }
}
