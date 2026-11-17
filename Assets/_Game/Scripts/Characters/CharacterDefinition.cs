using UnityEngine;

public enum CharacterRarity
{
    Common,
    Uncommon,
    Rare,
    Legendary
}

/// <summary>
/// One playable character: a humanoid model plus what the lobby needs to show it.
/// Created and refreshed by Tools/Reliquary/Characters/Rebuild Characters - one per folder
/// under Assets/_Game/Characters.
/// </summary>
[CreateAssetMenu(menuName = "Reliquary/Character Definition", fileName = "Character")]
public class CharacterDefinition : ScriptableObject
{
    [Tooltip("Stable id stored in lobby member data and synced in game. Never rename once players use it.")]
    public string id;
    public string displayName;
    [Tooltip("Presentation tier for the lobby preview.")]
    public CharacterRarity rarity;

    [Tooltip("The imported humanoid model (FBX). Instantiated under the player or the lobby preview.")]
    public GameObject modelPrefab;
    [Tooltip("Humanoid avatar of the model - every player clip retargets through it.")]
    public Avatar avatar;
    [Tooltip("Uniform scale so every character stands the same height in game.")]
    public float modelScale = 1f;

    public Sprite icon;
}
