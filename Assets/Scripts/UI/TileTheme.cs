using TMPro;
using UnityEngine;

// The same small set of sliced pixel frames is used by the menu, map and battle UI.
[CreateAssetMenu(menuName = "UI/Tile Theme")]
public sealed class TileTheme : ScriptableObject
{
    public TMP_FontAsset font;
    public Sprite paper;
    public Sprite oak;
    public Sprite brass;
    public Sprite crown;
    public Sprite waymark;
    public Sprite cleared;
}
