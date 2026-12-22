using UnityEngine;

public class BombProjectile : MonoBehaviour
{
    // Co-op: the other player can't attack while this is in flight.
    private void OnEnable() => AttackWindow.Hold(this);
    private void OnDisable() => AttackWindow.Release(this);

    [Header("Height")]
    [Tooltip("Grows with its height in the air and casts a shadow on the ground, so it looks like it comes up towards the camera.")]
    [SerializeField] private FlightShadow.Settings heightJuice = new FlightShadow.Settings();

    private readonly FlightShadow flightShadow = new FlightShadow();

    private GameObject user;
    private AbilitySO sourceAbility;

    private Vector3 startPosition;
    private Vector3 targetPosition;

    private GridManager gridManager;
    private GameObject explosionPrefab;

    private int explosionRadius;
    private float explosionDelay;
    private float speed;
    private int explosionDamage;

    private AbilitySO.RangeShape explosionShape =
        AbilitySO.RangeShape.Diamond;

    private float flightTime;
    private float elapsedTime;
    private float arcHeight = 2f;

    private Quaternion originalRotation;
    private bool initialized;

    // Dice for the explosion, drawn when thrown (see ExplosionAttack).
    private uint diceState;
    private bool hasExploded;

    public void Initialize(
        GameObject user,
        Vector3 targetPosition,
        GridManager gridManager,
        GameObject explosionPrefab,
        int explosionRadius,
        float explosionDelay,
        float speed,
        int explosionDamage)
    {
        AbilitySO.RangeShape shape =
            AbilitySO.RangeShape.Diamond;

        if (explosionPrefab != null)
        {
            ExplosionAttack attack =
                explosionPrefab.GetComponent<ExplosionAttack>();

            if (attack == null)
            {
                attack =
                    explosionPrefab.GetComponentInChildren<ExplosionAttack>(true);
            }

            if (attack != null)
                shape = attack.GetExplosionShape();
        }

        Initialize(
            user,
            targetPosition,
            gridManager,
            explosionPrefab,
            explosionRadius,
            explosionDelay,
            speed,
            explosionDamage,
            shape,
            null);
    }

    public void Initialize(
        GameObject user,
        Vector3 targetPosition,
        GridManager gridManager,
        GameObject explosionPrefab,
        int explosionRadius,
        float explosionDelay,
        float speed,
        int explosionDamage,
        AbilitySO.RangeShape explosionShape)
    {
        Initialize(
            user,
            targetPosition,
            gridManager,
            explosionPrefab,
            explosionRadius,
            explosionDelay,
            speed,
            explosionDamage,
            explosionShape,
            null);
    }

    public void Initialize(
        GameObject user,
        Vector3 targetPosition,
        GridManager gridManager,
        GameObject explosionPrefab,
        int explosionRadius,
        float explosionDelay,
        float speed,
        int explosionDamage,
        AbilitySO.RangeShape explosionShape,
        AbilitySO sourceAbility)
    {
        this.user = user;
        this.sourceAbility = sourceAbility;
        this.targetPosition = targetPosition;
        this.gridManager = gridManager;
        this.explosionPrefab = explosionPrefab;

        this.explosionRadius = Mathf.Max(0, explosionRadius);
        this.explosionDelay = Mathf.Max(0f, explosionDelay);
        this.speed = Mathf.Max(0.01f, speed);
        this.explosionDamage = Mathf.Max(0, explosionDamage);
        this.explosionShape = explosionShape;

        startPosition = transform.position;
        originalRotation = transform.rotation;

        float distance = Vector3.Distance(
            startPosition,
            targetPosition);

        flightTime = Mathf.Max(0.05f, distance / this.speed);

        elapsedTime = 0f;
        hasExploded = false;
        initialized = true;

        diceState = (uint)GameRandom.Range(1, int.MaxValue);

        flightShadow.Begin(transform, startPosition, heightJuice);
    }

    private void OnDestroy()
    {
        flightShadow.End();
    }

    private void Update()
    {
        if (!initialized || hasExploded)
            return;

        elapsedTime += Time.deltaTime;

        float t = Mathf.Clamp01(elapsedTime / flightTime);

        Vector3 position = Vector3.Lerp(
            startPosition,
            targetPosition,
            t);

        float height = Mathf.Sin(t * Mathf.PI);

        // Ground point first: that's where the shadow goes.
        flightShadow.Update(height, position);

        position.y += height * arcHeight;

        transform.position = position;
        transform.rotation = originalRotation;

        if (t >= 1f)
            Explode();
    }

    private void Explode()
    {
        if (!initialized || hasExploded)
            return;

        hasExploded = true;
        initialized = false;

        flightShadow.End();

        if (explosionPrefab == null)
        {
            Destroy(gameObject);
            return;
        }

        GameObject explosionObject = Instantiate(
            explosionPrefab,
            targetPosition,
            Quaternion.identity);

        if (explosionObject == null)
        {
            Destroy(gameObject);
            return;
        }

        ExplosionAttack explosionAttack =
            explosionObject.GetComponent<ExplosionAttack>();

        if (explosionAttack == null)
        {
            explosionAttack =
                explosionObject.GetComponentInChildren<ExplosionAttack>(true);
        }

        if (explosionAttack == null)
        {
            Destroy(explosionObject);
            Destroy(gameObject);
            return;
        }

        // Configure the explosion before initializing it.
        explosionAttack.SetExplosionRadius(explosionRadius);
        explosionAttack.SetExplosionDamage(explosionDamage);
        explosionAttack.SetExplosionDelay(explosionDelay);
        explosionAttack.SetExplosionShape(explosionShape);

        // Pass the ability so the explosion can calculate critical hits.
        explosionAttack.SetSourceAbility(sourceAbility);
        explosionAttack.SetDiceState(diceState);

        explosionAttack.Initialize(user);

        Destroy(gameObject);
    }
}