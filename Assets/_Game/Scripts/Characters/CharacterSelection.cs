using System;
using UnityEngine;

/// <summary>
/// The local player's chosen character. Set in the lobby, read by the owning player when it
/// spawns in game. Remembered between sessions.
/// </summary>
public static class CharacterSelection
{
    /// <summary>Key of the lobby member data entry that carries each member's character id.</summary>
    public const string MemberDataKey = "Character";

    private const string PrefsKey = "Reliquary.Character";

    public static event Action<string> OnChanged;

    private static string _overrideId;

    public static string LocalCharacterId
    {
        get
        {
            if (!string.IsNullOrEmpty(_overrideId)) return _overrideId;
            var saved = PlayerPrefs.GetString(PrefsKey, "");
            var roster = CharacterRoster.Instance;
            var def = roster != null ? roster.Get(saved) : null;
            return def != null ? def.id : saved;
        }
        set
        {
            _overrideId = null;
            PlayerPrefs.SetString(PrefsKey, value ?? "");
            PlayerPrefs.Save();
            OnChanged?.Invoke(value);
        }
    }

    /// <summary>
    /// For test instances that share PlayerPrefs with the main one: pick a character for this
    /// run only, without changing the saved choice. Launch argument: -character &lt;id&gt;.
    /// </summary>
    public static void SetSessionOverride(string id) => _overrideId = id;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnChanged = null;
        _overrideId = null;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-character")
                _overrideId = args[i + 1];
    }
}
