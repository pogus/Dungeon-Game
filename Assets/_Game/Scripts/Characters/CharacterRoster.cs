using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every playable character, in lobby order. Lives in a Resources folder so the lobby and the
/// game scene both reach it without scene references.
/// </summary>
[CreateAssetMenu(menuName = "Reliquary/Character Roster", fileName = "CharacterRoster")]
public class CharacterRoster : ScriptableObject
{
    public const string ResourcePath = "CharacterRoster";

    public List<CharacterDefinition> characters = new List<CharacterDefinition>();
    [SerializeField] private CharacterDefinition defaultCharacter;

    [Tooltip("Idle-only controller used by the lobby preview.")]
    public RuntimeAnimatorController previewController;

    private static CharacterRoster _instance;

    public static CharacterRoster Instance
    {
        get
        {
            if (_instance == null)
                _instance = Resources.Load<CharacterRoster>(ResourcePath);
            return _instance;
        }
    }

    public CharacterDefinition Default => defaultCharacter != null ? defaultCharacter : characters.Find(character => character != null);

    /// <summary>The character with this id, or the default one for unknown/empty ids.</summary>
    public CharacterDefinition Get(string id)
    {
        if (!string.IsNullOrEmpty(id))
            foreach (var c in characters)
                if (c != null && c.id == id)
                    return c;
        return Default;
    }
}
