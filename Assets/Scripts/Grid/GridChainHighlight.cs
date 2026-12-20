using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Chain lightning aiming line, ported from the RTSSS-NewMain copy of
// the game. The line itself is straight; the ElectricLightning shader
// draws the jagged, forking bolt on it, one bolt per link of the chain.
public class GridChainHighlight : MonoBehaviour, IAbilityAimPreview
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private LineRenderer lineRenderer;
    [SerializeField] private string abilitySpawnPointName = "AbilitySpawnPoint";

    // New field names on purpose: the scene still stores this project's
    // old Line Height / Line Width (1 and 1), and these defaults are the
    // values the other copy of the game uses.
    [Header("Visual")]
    [SerializeField] private float thunderLineHeight = 0.8f;
    [SerializeField] private float thunderLineWidth = 0.72f;
    [SerializeField] private bool enableDebugLogs;

    private readonly List<GameObject> chain = new List<GameObject>(8);
    private GameObject user;
    private ChainLightning chainLightning;
    private GridManager gridManager;
    private Transform abilitySpawnPoint;
    private AttackUnit lastTarget;
    private float refreshAfter;

    private void Awake()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer == null)
            return;

        lineRenderer.widthMultiplier = 1f;
        lineRenderer.startWidth = thunderLineWidth;
        lineRenderer.endWidth = thunderLineWidth;
        lineRenderer.useWorldSpace = true;
        // A whole UV interval per link pins the shader to every hit point.
        lineRenderer.textureMode = LineTextureMode.RepeatPerSegment;
        Hide();
    }

    // IAbilityAimPreview: this preview is for chain lightning.
    public bool CanPreview(AbilitySO ability) => ability is ChainLightning;

    void IAbilityAimPreview.BeginPreview(GameObject source, AbilitySO ability)
    {
        if (ability is ChainLightning chainLightningAbility)
            BeginPreview(source, chainLightningAbility);
        else
            EndPreview();
    }

    public void BeginPreview(GameObject source, ChainLightning ability)
    {
        if (user == source && chainLightning == ability)
            return;

        user = source;
        chainLightning = ability;
        lastTarget = null;
        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();
        if (mainCamera == null)
            mainCamera = Camera.main;

        abilitySpawnPoint = user != null ? user.transform : null;
        if (user == null)
            return;

        foreach (var child in user.GetComponentsInChildren<Transform>(true))
        {
            if (child.name != abilitySpawnPointName)
                continue;

            abilitySpawnPoint = child;
            break;
        }
    }

    public void EndPreview()
    {
        if (chainLightning == null && lastTarget == null)
            return;

        user = null;
        chainLightning = null;
        abilitySpawnPoint = null;
        Hide();
    }

    private void OnDisable() => EndPreview();

    private void LateUpdate()
    {
        if (chainLightning == null || lineRenderer == null)
            return;

        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (user == null || mainCamera == null || gridManager == null ||
            Mouse.current == null || EscManager.isPaused ||
            (BoardViewController.Instance != null && BoardViewController.Instance.IsRotating()))
        {
            Hide();
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var hit = Physics2D.GetRayIntersection(ray);
        var trigger = hit.collider != null ? hit.collider.GetComponentInParent<HoverInfoTrigger>() : null;
        var target = trigger != null ? trigger.GetAttackUnit() : null;
        if (target == null || target.gameObject == user || target.IsDead())
        {
            Hide();
            return;
        }

        // Re-evaluate on a new target, and a few times a second to catch
        // units moving, statuses and upgrades.
        if (lastTarget != target || Time.time >= refreshAfter)
        {
            lastTarget = target;
            refreshAfter = Time.time + 0.25f;

            chain.Clear();

            if (chainLightning.IsInitialTargetInRange(user, target.gameObject))
            {
                List<GameObject> preview = chainLightning.GetChainPreview(
                    user,
                    target.gameObject,
                    gridManager);

                if (preview != null)
                    chain.AddRange(preview);
            }

            if (enableDebugLogs)
                Debug.Log($"[GridChainHighlight] {target.name} links {chain.Count}", this);

            lineRenderer.positionCount = chain.Count > 0 ? chain.Count + 1 : 0;
            lineRenderer.enabled = chain.Count > 0;
        }

        if (chain.Count == 0)
            return;

        var start = abilitySpawnPoint != null ? abilitySpawnPoint : user.transform;
        var offset = Vector3.up * thunderLineHeight;
        lineRenderer.SetPosition(0, start.position + offset);
        for (int i = 0; i < chain.Count; i++)
        {
            if (chain[i] == null || !chain[i].activeInHierarchy)
            {
                Hide();
                return;
            }
            lineRenderer.SetPosition(i + 1, chain[i].transform.position + offset);
        }
    }

    private void Hide()
    {
        lastTarget = null;
        chain.Clear();
        if (lineRenderer == null || (!lineRenderer.enabled && lineRenderer.positionCount == 0))
            return;

        lineRenderer.positionCount = 0;
        lineRenderer.enabled = false;
    }
}
