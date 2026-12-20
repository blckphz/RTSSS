using UnityEngine;

// Something that draws an aiming preview while an ability is selected,
// such as the chain lightning line. UIManager drives every preview in
// the scene through this, without knowing which abilities they serve.
public interface IAbilityAimPreview
{
    // True when this preview is the one for that ability.
    bool CanPreview(AbilitySO ability);

    // Called every frame while the ability is selected and ready.
    void BeginPreview(GameObject user, AbilitySO ability);

    void EndPreview();
}
