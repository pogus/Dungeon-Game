using PurrNet;
using UnityEngine;

/// <summary>
/// Which character this player is. The owner sets it from the lobby choice on spawn; PurrNet syncs
/// the id to everyone, and each machine swaps in the matching model under the player's Animator.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerCharacter : NetworkBehaviour
{
    [SerializeField] private SyncVar<string> characterId = new SyncVar<string>("", ownerAuth: true);

    private Animator animator;
    private string appliedId;

    public string CharacterId => appliedId;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        characterId.onChanged += Apply;

        // Show the default character until the real choice arrives, so a remote player is never invisible.
        Apply(characterId.value);
    }

    protected override void OnDestroy()
    {
        characterId.onChanged -= Apply;
        base.OnDestroy();
    }

    protected override void OnSpawned(bool asServer)
    {
        base.OnSpawned(asServer);

        // Owner-authoritative: only the owning client writes (a host gets this call once as server, once as client).
        if (isOwner && !asServer)
            characterId.value = CharacterSelection.LocalCharacterId;

        Apply(characterId.value);
    }

    private void Apply(string id)
    {
        var roster = CharacterRoster.Instance;
        if (roster == null)
        {
            Debug.LogError("[PlayerCharacter] No CharacterRoster in Resources - run Tools/Reliquary/Characters/Rebuild Characters.", this);
            return;
        }

        var def = roster.Get(id);
        if (def == null || def.id == appliedId) return;

        CharacterModel.Apply(def, animator);
        appliedId = def.id;
        if (isSpawned)
            Debug.Log($"[PlayerCharacter] {(isOwner ? "local" : "remote")} player {owner} is {def.displayName}", this);
    }
}
