using UnityEngine;

/// <summary>
/// Reward of a room puzzle: the team gets a key for this floor (default: the vault key that opens locked dead-end
/// vault doors). Wire <see cref="GrantKey"/> into the source action's onAuthoritativeResolve (server / standalone only).
/// The visual runs on EVERY machine from the synced resolve: a key rises out of <see cref="riseFrom"/>, hovers, then
/// flies to the nearest player and shrinks away. FloorManager reads this component on room prefabs to know which floors
/// contain a key source (it never locks a vault unless the key is reachable).
/// </summary>
public sealed class VaultKeyReward : MonoBehaviour
{
    [SerializeField] private string keyId = TeamKeyring.VaultKey;
    [SerializeField, Tooltip("The action whose resolve grants the key (for the visual on every machine).")]
    private TempleRoomAction source;
    [SerializeField, Tooltip("Where the key rises from (e.g. the chest lid hinge). Defaults to this transform.")]
    private Transform riseFrom;
    [SerializeField, Min(0f), Tooltip("Seconds after the resolve before the key appears (lets the lid open).")]
    private float revealDelay = .45f;

    private const float Rise = 1.2f, Hover = .55f, Fly = .85f, LightFade = .4f;
    private float resolvedAt = -1f, shownAt = -1f;
    private Transform key;
    private Light glow;
    private Vector3 start, flyFrom;
    private Transform flyTo;

    public string KeyId => keyId;
    public TempleRoomAction Source => source;
    /// <summary>0 before the key appears, 1 while it is on its way, 2 once it reached the player.</summary>
    public int VisualStage { get; private set; }
    /// <summary>Keys currently rising/flying on this machine; the HUD waits until they have arrived.</summary>
    public static int InFlight { get; private set; }
    private bool counted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => InFlight = 0;

    /// <summary>UnityEvent target. Trusted: only TempleRoomAction's authoritative resolve calls it.</summary>
    public void GrantKey()
    {
        if (TeamKeyring.GrantAuthoritative(keyId))
            Debug.Log($"[VaultKeyReward] Team received '{keyId}' from {name}.");
    }

    /// <summary>True when a room prefab contains a reward for this key (used by FloorManager when locking vaults).</summary>
    public static bool PrefabGrants(GameObject prefab, string key)
    {
        if (!prefab || string.IsNullOrEmpty(key)) return false;
        foreach (var reward in prefab.GetComponentsInChildren<VaultKeyReward>(true))
            if (reward.keyId == key) return true;
        return false;
    }

    private void Update()
    {
        if (VisualStage == 2 || !source || !source.Resolved) return;
        if (resolvedAt < 0f) { resolvedAt = Time.time; counted = true; InFlight++; }
        if (!key)
        {
            if (Time.time < resolvedAt + revealDelay) return;
            BuildKey();
            shownAt = Time.time;
            VisualStage = 1;
        }
        float t = Time.time - shownAt;
        float riseT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Rise));
        float spin = t * 80f;
        if (t < Rise + Hover)
        {
            key.SetPositionAndRotation(start + Vector3.up * (1.15f * riseT + .04f * Mathf.Sin(t * 2.2f)),
                Quaternion.Euler(0f, spin, 0f));
            key.localScale = Vector3.one * Mathf.Lerp(.35f, 1f, riseT);
            flyFrom = key.position;
        }
        else
        {
            if (!flyTo) flyTo = NearestPlayerChest(flyFrom);
            float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Rise - Hover) / Fly));
            Vector3 target = flyTo ? flyTo.position : flyFrom;
            key.SetPositionAndRotation(Vector3.Lerp(flyFrom, target, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * .45f),
                Quaternion.Euler(0f, spin, 0f));
            key.localScale = Vector3.one * Mathf.Lerp(1f, .2f, f);
            if (f >= 1f)
            {
                VisualStage = 2;
                if (counted) { counted = false; InFlight--; }
                Destroy(key.gameObject);
                return;
            }
        }
        // Slow fades only (no flashing): light in over 0.4 s, out over the last 0.4 s of the flight.
        float end = Rise + Hover + Fly;
        glow.intensity = 1.6f * Mathf.SmoothStep(0f, 1f, Mathf.Min(t / LightFade, (end - t) / LightFade));
    }

    private void OnDestroy()
    {
        if (counted) { counted = false; InFlight--; } // floor cleared mid-flight
    }

    private Transform NearestPlayerChest(Vector3 from)
    {
        Transform best = null;
        float bestD = float.MaxValue;
        foreach (var player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            float d = (player.transform.position - from).sqrMagnitude;
            if (d >= bestD) continue;
            bestD = d;
            var chest = player.transform.Find("CameraTarget");
            best = chest ? chest : player.transform;
        }
        return best;
    }

    private void BuildKey()
    {
        var from = riseFrom ? riseFrom : transform;
        start = from.position + Vector3.up * .15f;
        key = new GameObject("Vault key (reward)").transform;
        key.SetParent(transform, true);
        key.position = start;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var gold = new Material(shader) { name = "Vault key gold (runtime)" };
        gold.SetColor("_BaseColor", new Color(.95f, .70f, .28f));
        gold.SetFloat("_Metallic", .3f);
        gold.SetFloat("_Smoothness", .45f);
        gold.SetFloat("_EnvironmentReflections", 0f);
        gold.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        gold.EnableKeyword("_EMISSION");
        gold.SetColor("_EmissionColor", new Color(.85f, .58f, .16f));
        // Bow: a ring of 10 short bars, then shaft, collar and two bit teeth. Key stands upright, about 0.5 m.
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f;
            Part(gold, new Vector3(Mathf.Cos(a) * .085f, .16f + Mathf.Sin(a) * .085f, 0f),
                new Vector3(.075f, .05f, .06f), a * Mathf.Rad2Deg + 90f);
        }
        Part(gold, new Vector3(0f, -.05f, 0f), new Vector3(.055f, .34f, .055f), 0f);
        Part(gold, new Vector3(0f, .055f, 0f), new Vector3(.1f, .04f, .07f), 0f);
        Part(gold, new Vector3(.055f, -.165f, 0f), new Vector3(.08f, .05f, .05f), 0f);
        Part(gold, new Vector3(.045f, -.215f, 0f), new Vector3(.06f, .045f, .05f), 0f);
        foreach (Transform child in key) child.localPosition *= 1.8f;
        foreach (Transform child in key) child.localScale *= 1.8f;
        glow = new GameObject("Vault key glow").AddComponent<Light>();
        glow.transform.SetParent(key, false);
        glow.type = LightType.Point;
        glow.range = 3.2f;
        glow.color = new Color(1f, .78f, .42f);
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
    }

    private void Part(Material material, Vector3 position, Vector3 size, float rollDegrees)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.name = "Key part";
        part.transform.SetParent(key, false);
        part.transform.localPosition = position;
        part.transform.localRotation = Quaternion.Euler(0f, 0f, rollDegrees);
        part.transform.localScale = size;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
