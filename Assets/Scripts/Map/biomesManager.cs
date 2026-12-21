using UnityEngine;

public class biomesManager : MonoBehaviour
{
    [Header("Biomes")]
    [Tooltip(
        "Parent containing all biome GameObjects. " +
        "Example: Biomes/Dirt and Biomes/Grass."
    )]
    [SerializeField]
    private Transform biomeRoot;

    public void SetBiome(string biomeName)
    {
        if (biomeRoot == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(biomeName))
        {
            return;
        }

        for (int i = 0; i < biomeRoot.childCount; i++)
        {
            Transform biome =
                biomeRoot.GetChild(i);

            if (biome == null)
            {
                continue;
            }

            biome.gameObject.SetActive(false);
        }

        Transform selectedBiome =
            biomeRoot.Find(biomeName);

        if (selectedBiome == null)
        {
            return;
        }

        selectedBiome.gameObject.SetActive(true);
    }

    public void DisableAllBiomes()
    {
        if (biomeRoot == null)
        {
            return;
        }

        for (int i = 0; i < biomeRoot.childCount; i++)
        {
            Transform biome =
                biomeRoot.GetChild(i);

            if (biome == null)
            {
                continue;
            }

            biome.gameObject.SetActive(false);
        }
    }
}