using System.Collections.Generic;
using UnityEngine;

public class WalkParticleManager : MonoBehaviour
{
    public static WalkParticleManager Instance { get; private set; }

    [Header("Particle Pool")]
    [SerializeField] private GameObject walkParticlePrefab;
    [SerializeField] private int initialPoolSize = 10;
    [SerializeField] private bool expandablePool = true;

    [Header("Particle Root")]
    [SerializeField] private Transform particleRoot;

    private readonly Queue<GameObject> availableParticles =
        new Queue<GameObject>();

    private readonly List<GameObject> activeParticles =
        new List<GameObject>();

    // The particle systems of each pooled effect, looked up once instead
    // of every frame.
    private readonly Dictionary<GameObject, ParticleSystem[]> systemsOf =
        new Dictionary<GameObject, ParticleSystem[]>();

    private ParticleSystem[] SystemsOf(GameObject particle)
    {
        if (!systemsOf.TryGetValue(particle, out ParticleSystem[] systems))
        {
            systems = particle.GetComponentsInChildren<ParticleSystem>(true);
            systemsOf[particle] = systems;
        }

        return systems;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (particleRoot == null)
        {
            particleRoot = transform;
        }

        PrewarmPool();
    }

    private void OnEnable()
    {
        UnitMoveBrain.OnWalkParticleTile += HandleWalkParticleTile;
    }

    private void OnDisable()
    {
        UnitMoveBrain.OnWalkParticleTile -= HandleWalkParticleTile;

        ReleaseAllParticles();
    }

    private void Update()
    {
        CheckFinishedParticles();
    }

    private void PrewarmPool()
    {
        if (walkParticlePrefab == null)
        {
            return;
        }

        initialPoolSize =
            Mathf.Max(
                0,
                initialPoolSize
            );

        for (int i = 0;
             i < initialPoolSize;
             i++)
        {
            GameObject particle =
                CreateParticleInstance();

            if (particle != null)
            {
                availableParticles.Enqueue(
                    particle
                );
            }
        }
    }

    private GameObject CreateParticleInstance()
    {
        if (walkParticlePrefab == null)
        {
            return null;
        }

        GameObject particle =
            Instantiate(
                walkParticlePrefab,
                particleRoot
            );

        particle.name =
            walkParticlePrefab.name + "_Pooled";

        particle.SetActive(false);

        particle.transform.localPosition =
            Vector3.zero;

        particle.transform.localRotation =
            Quaternion.identity;

        particle.transform.localScale =
            Vector3.one;

        return particle;
    }

    private GameObject GetParticleFromPool()
    {
        while (availableParticles.Count > 0)
        {
            GameObject particle =
                availableParticles.Dequeue();

            if (particle != null)
            {
                return particle;
            }
        }

        if (!expandablePool)
        {
            return null;
        }

        return CreateParticleInstance();
    }

    private void HandleWalkParticleTile(
        Vector3 worldPosition
    )
    {
        GameObject particle =
            GetParticleFromPool();

        if (particle == null)
        {
            return;
        }

        particle.transform.SetParent(
            particleRoot,
            false
        );

        particle.transform.position =
            worldPosition;

        particle.transform.rotation =
            Quaternion.identity;

        particle.transform.localScale =
            Vector3.one;

        particle.SetActive(true);

        activeParticles.Add(
            particle
        );

        PlayParticleSystems(
            particle
        );
    }

    private void PlayParticleSystems(
        GameObject particle
    )
    {
        if (particle == null)
        {
            return;
        }

        ParticleSystem[] systems = SystemsOf(particle);

        if (systems.Length == 0)
        {
            return;
        }

        for (int i = 0;
             i < systems.Length;
             i++)
        {
            ParticleSystem system =
                systems[i];

            if (system == null)
            {
                continue;
            }

            system.Clear(true);
            system.Play(true);
        }
    }

    private void CheckFinishedParticles()
    {
        if (activeParticles.Count == 0)
        {
            return;
        }

        for (int i = activeParticles.Count - 1;
             i >= 0;
             i--)
        {
            GameObject particle =
                activeParticles[i];

            if (particle == null)
            {
                activeParticles.RemoveAt(i);
                continue;
            }

            ParticleSystem[] systems = SystemsOf(particle);

            if (systems.Length == 0)
            {
                ReturnParticleToPool(
                    particle
                );

                activeParticles.RemoveAt(i);

                continue;
            }

            bool allFinished = true;

            for (int j = 0;
                 j < systems.Length;
                 j++)
            {
                ParticleSystem system =
                    systems[j];

                if (system == null)
                {
                    continue;
                }

                if (system.IsAlive(true))
                {
                    allFinished = false;
                    break;
                }
            }

            if (!allFinished)
            {
                continue;
            }

            ReturnParticleToPool(
                particle
            );

            activeParticles.RemoveAt(i);
        }
    }

    private void ReturnParticleToPool(
        GameObject particle
    )
    {
        if (particle == null)
        {
            return;
        }

        particle.SetActive(false);

        particle.transform.SetParent(
            particleRoot,
            false
        );

        particle.transform.localPosition =
            Vector3.zero;

        particle.transform.localRotation =
            Quaternion.identity;

        particle.transform.localScale =
            Vector3.one;

        availableParticles.Enqueue(
            particle
        );
    }

    private void ReleaseAllParticles()
    {
        for (int i = 0;
             i < activeParticles.Count;
             i++)
        {
            GameObject particle =
                activeParticles[i];

            if (particle == null)
            {
                continue;
            }

            ParticleSystem[] systems = SystemsOf(particle);

            for (int j = 0;
                 j < systems.Length;
                 j++)
            {
                if (systems[j] == null)
                {
                    continue;
                }

                systems[j].Stop(
                    true,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );
            }

            ReturnParticleToPool(
                particle
            );
        }

        activeParticles.Clear();
    }
}