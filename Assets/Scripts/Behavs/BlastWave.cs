using UnityEngine;

// The blast wave of an explosion: a see-through ring that races outward
// and bends the board behind it, with heat haze inside (Custom/BlastWave).
//
//     BlastWave.Spawn(position, worldRadius);
//
// Needs the "Distortion" sorting layer (above Default) and the 2D
// renderer's Camera Sorting Layer Texture bound to Default. Without the
// layer it spawns nothing, so a missing setup never draws garbage.
public class BlastWave : MonoBehaviour
{
    // Assets/Resources/BlastWave.mat
    private const string MaterialPath = "BlastWave";
    private const string SortingLayerName = "Distortion";

    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");

    private static Material sharedMaterial;
    private static Mesh quad;

    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private float duration;
    private float strength;
    private float elapsed;

    public static void Spawn(
        Vector3 position,
        float worldRadius,
        float duration = 0.5f,
        float strength = 1f)
    {
        if (worldRadius <= 0f || !SortingLayerExists())
            return;

        if (sharedMaterial == null)
            sharedMaterial = Resources.Load<Material>(MaterialPath);

        if (sharedMaterial == null)
            return;

        if (quad == null)
            quad = BuildQuad();

        GameObject wave = new GameObject("BlastWave");
        wave.transform.position = position;
        wave.transform.localScale = Vector3.one * (worldRadius * 2f);

        wave.AddComponent<MeshFilter>().sharedMesh = quad;

        MeshRenderer renderer = wave.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = sharedMaterial;
        renderer.sortingLayerName = SortingLayerName;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        BlastWave blast = wave.AddComponent<BlastWave>();
        blast.meshRenderer = renderer;
        blast.block = new MaterialPropertyBlock();
        blast.duration = Mathf.Max(0.05f, duration);
        blast.strength = strength;
        blast.Apply(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        float t = elapsed / duration;

        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        Apply(t);
    }

    // Fast out, slow at the edge (ease-out cubic), fading as it goes.
    private void Apply(float t)
    {
        float u = 1f - t;

        block.SetFloat(ProgressId, 1f - u * u * u);
        block.SetFloat(FadeId, u);
        block.SetFloat(StrengthId, strength);

        meshRenderer.SetPropertyBlock(block);
    }

    private static bool SortingLayerExists()
    {
        foreach (SortingLayer layer in SortingLayer.layers)
        {
            if (layer.name == SortingLayerName)
                return true;
        }

        return false;
    }

    private static Mesh BuildQuad()
    {
        Mesh mesh = new Mesh { name = "BlastWaveQuad" };

        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };

        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };

        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();

        return mesh;
    }
}
