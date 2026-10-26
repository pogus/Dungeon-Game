using UnityEngine;

/// <summary>
/// Puts a character's model under an Animator that lives on a parent object (the player root or
/// the lobby preview pivot), so the same controller, clips and scripts drive every character.
/// </summary>
public static class CharacterModel
{
    public const string ModelChildName = "Model";

    /// <summary>Replaces any previous model under <paramref name="animator"/> and rebinds it.</summary>
    public static GameObject Apply(CharacterDefinition def, Animator animator)
    {
        if (def == null || def.modelPrefab == null || animator == null) return null;

        var parent = animator.transform;
        var old = parent.Find(ModelChildName);
        if (old != null)
        {
            // Detach first: Destroy is deferred, and Rebind below must not find the old skeleton's bones.
            old.SetParent(null, false);
            old.gameObject.SetActive(false);
            Object.Destroy(old.gameObject);
        }

        var model = Object.Instantiate(def.modelPrefab, parent);
        model.name = ModelChildName;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * def.modelScale;

        // The FBX brings its own Animator; the parent's one does the driving.
        foreach (var a in model.GetComponentsInChildren<Animator>(true))
            Object.Destroy(a);

        // The bounds of a skinned mesh follow its rest pose; keep it drawn when clips move it far.
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true;

        animator.avatar = def.avatar;
        animator.Rebind();
        return model;
    }

    public static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform)
            SetLayerRecursively(t.gameObject, layer);
    }
}
