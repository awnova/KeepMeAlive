using System.Text.Json.Serialization;

namespace KeepMeAlive.Server;

//====================[ RevivalServerConfig ]====================
public sealed class RevivalServerConfig
{
    // Must match KeepMeAlive-Core SyncedServerConfigStore.SupportedSchemaVersion.
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public DefibConfig Defib { get; set; } = new();
    public RevivalGameplayConfig Gameplay { get; set; } = new();

    //====================[ Normalize ]====================
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;

        Defib ??= new DefibConfig();
        Gameplay ??= new RevivalGameplayConfig();

        Defib.Normalize();
        Gameplay.Normalize();
    }
}

//====================[ DefibConfig ]====================
public sealed class DefibConfig
{
    // On by default. Existing items retain their saved footprint until they are moved.
    public bool ResizeTo2x1 { get; set; } = true;
    // How many revives one defibrillator provides; shown as the item's "uses" counter. Spent by the Defib revive with ConsumeDefib on.
    public int Uses { get; set; } = 5;
    public TradingConfig Trading { get; set; } = new();

    public void Normalize()
    {
        Uses = Math.Clamp(Uses, 1, 999);
        Trading ??= new TradingConfig();
        Trading.Normalize();
    }
}

//====================[ TradingConfig ]====================
public sealed class TradingConfig
{
    public int AmountRoubles { get; set; } = 200000;
    public int LoyaltyLevel { get; set; } = 2;

    public void Normalize()
    {
        AmountRoubles = Math.Max(1, AmountRoubles);
        LoyaltyLevel = Math.Clamp(LoyaltyLevel, 1, 4);
    }
}

//====================[ RevivalGameplayConfig ]====================
public sealed class RevivalGameplayConfig
{
    // Settings shared by every revive type: the downed state itself and the lives pool.
    public DownedConfig Downed { get; set; } = new();
    // One section per revive type: Self (own stim), Team (a teammate dragging the body, stim jab),
    // Defib (a teammate not dragging the body, defibrillator animation).
    public StimReviveConfig Self { get; set; } = StimReviveConfig.CreateSelfDefaults();
    public StimReviveConfig Team { get; set; } = StimReviveConfig.CreateTeamDefaults();
    public DefibReviveConfig Defib { get; set; } = DefibReviveConfig.CreateDefaults();
    // Redeploy: the downed player pays lives to come back at the nearest spawn point without gear (the gear stays on a corpse).
    // Off unless the server owner turns it on.
    public RedeployReviveConfig Redeploy { get; set; } = RedeployReviveConfig.CreateDefaults();
    // Template ids of the stims that Self and Team revives use up when their RequireStim is on; the first one the reviver
    // carries is used. Empty uses the game's Adrenaline stim, which the client knows by default.
    public List<string> StimItemIds { get; set; } = [];
    // Pre-list single id: read once, moved to the front of StimItemIds, then dropped from the file.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StimItemId { get; set; }
    public ProtectionConfig Protection { get; set; } = new();
    public TeamHealingConfig TeamHealing { get; set; } = new();
    public DevelopmentGameplayConfig Development { get; set; } = new();

    public void Normalize()
    {
        StimItemIds = new[] { StimItemId }.Concat(StimItemIds ?? [])
            .Select(id => (id ?? "").Trim())
            .Where(id => id.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        StimItemId = null;

        Downed ??= new DownedConfig();
        Self ??= StimReviveConfig.CreateSelfDefaults();
        Team ??= StimReviveConfig.CreateTeamDefaults();
        Defib ??= DefibReviveConfig.CreateDefaults();
        Redeploy ??= RedeployReviveConfig.CreateDefaults();
        Protection ??= new ProtectionConfig();
        TeamHealing ??= new TeamHealingConfig();
        Development ??= new DevelopmentGameplayConfig();

        Downed.Normalize();
        Self.Normalize();
        Team.Normalize();
        Defib.Normalize();
        Redeploy.Normalize();
        Protection.Normalize();
        TeamHealing.Normalize();
    }
}

//====================[ DownedConfig ]====================
public sealed class DownedConfig
{
    public float CriticalStateSeconds { get; set; } = 180f;
    public bool ApplyContusionOnDowned { get; set; } = true;
    public bool ApplyStunOnDowned { get; set; } = true;
    public float DownedMovementSpeedPercent { get; set; } = 50f;
    public bool BlockUiWhenDowned { get; set; } = true;
    public bool UnconsciousOnDowned { get; set; } = false;
    public int MaxLivesPerRaid { get; set; } = 5;

    public void Normalize()
    {
        CriticalStateSeconds = Math.Max(1f, CriticalStateSeconds);
        DownedMovementSpeedPercent = Math.Clamp(DownedMovementSpeedPercent, 0f, 100f);
        MaxLivesPerRaid = Math.Max(0, MaxLivesPerRaid); // 0 = unlimited lives
    }
}

//====================[ ReviveTypeConfig ]====================
// What every revive type owns: whether it is on, how long it takes, what it costs, and what the revived player gets
// (restore, invulnerability, cooldown, effects). Item requirements live on the subclasses.
public abstract class ReviveTypeConfig
{
    public bool Enabled { get; set; } = true;
    public float HoldSeconds { get; set; } = 5f;
    public int LivesCost { get; set; } = 1;
    // Lets this revive go ahead with fewer lives left than LivesCost (but at least one); it spends the rest, so the
    // player's next down cannot be revived.
    public bool AllowInsufficientLives { get; set; }
    public bool RestoreBodyParts { get; set; } = true;
    public BodyRestorePercentConfig RestorePercent { get; set; } = BodyRestorePercentConfig.CreateNeutralDefaults();
    public bool RemoveLightBleeds { get; set; }
    public bool RemoveHeavyBleeds { get; set; }
    public bool RemoveLegFractures { get; set; }
    public bool RemoveArmFractures { get; set; }
    public float InvulnerabilityDurationSeconds { get; set; } = 5f;
    public float InvulnerabilitySpeedPercent { get; set; } = 100f;
    public float CooldownSeconds { get; set; }
    public bool ApplyContusionOnRevive { get; set; } = true;
    public float ContusionDurationSeconds { get; set; }
    public bool ApplyPainOnRevive { get; set; }
    public float PainDurationSeconds { get; set; } = 30f;

    public virtual void Normalize()
    {
        HoldSeconds = Math.Max(0.1f, HoldSeconds);
        LivesCost = Math.Max(0, LivesCost);

        RestorePercent ??= BodyRestorePercentConfig.CreateNeutralDefaults();
        RestorePercent.Normalize();

        InvulnerabilityDurationSeconds = Math.Max(0f, InvulnerabilityDurationSeconds);
        // The client applies this as a movement speed limit, which cannot raise speed above normal.
        InvulnerabilitySpeedPercent = float.IsFinite(InvulnerabilitySpeedPercent)
            ? Math.Clamp(InvulnerabilitySpeedPercent, 0f, 100f)
            : 100f;
        CooldownSeconds = Math.Max(0f, CooldownSeconds);
        ContusionDurationSeconds = Math.Max(0f, ContusionDurationSeconds);
        PainDurationSeconds = Math.Max(0f, PainDurationSeconds);
    }
}

//====================[ StimReviveConfig ]====================
// Self and Team revives: the reviver may be required to carry a stim.
public sealed class StimReviveConfig : ReviveTypeConfig
{
    // The reviver must carry a stim.
    public bool RequireStim { get; set; }
    // ConsumeStim deletes the stim as the revive starts; it only applies while RequireStim is on.
    public bool ConsumeStim { get; set; }

    public static StimReviveConfig CreateSelfDefaults() => new()
    {
        Enabled = true,
        HoldSeconds = 8f,
        LivesCost = 3,
        RequireStim = false,
        ConsumeStim = false,
        RestoreBodyParts = true,
        RestorePercent = BodyRestorePercentConfig.CreateNeutralDefaults(),
        RemoveLightBleeds = false,
        RemoveHeavyBleeds = true,
        RemoveLegFractures = false,
        RemoveArmFractures = false,
        InvulnerabilityDurationSeconds = 10f,
        InvulnerabilitySpeedPercent = 60f,
        CooldownSeconds = 240f,
        ApplyContusionOnRevive = true,
        ContusionDurationSeconds = 10f,
        ApplyPainOnRevive = true,
        PainDurationSeconds = 30f
    };

    public static StimReviveConfig CreateTeamDefaults() => new()
    {
        Enabled = true,
        HoldSeconds = 6f,
        LivesCost = 2,
        RequireStim = false,
        ConsumeStim = false,
        RestoreBodyParts = true,
        RestorePercent = BodyRestorePercentConfig.CreateTeamDefaults(),
        RemoveLightBleeds = true,
        RemoveHeavyBleeds = true,
        RemoveLegFractures = false,
        RemoveArmFractures = false,
        InvulnerabilityDurationSeconds = 7f,
        InvulnerabilitySpeedPercent = 80f,
        CooldownSeconds = 180f,
        ApplyContusionOnRevive = true,
        ContusionDurationSeconds = 6f,
        ApplyPainOnRevive = true,
        PainDurationSeconds = 20f
    };
}

//====================[ DefibReviveConfig ]====================
// Defib revive: the reviver may be required to carry a defibrillator, and may spend one of its uses.
public sealed class DefibReviveConfig : ReviveTypeConfig
{
    public bool RequireDefib { get; set; } = true;
    public bool ConsumeDefib { get; set; }

    // The premium revive: needs a brought-in defibrillator (kept after use), so it is the fastest and cleanest.
    public static DefibReviveConfig CreateDefaults() => new()
    {
        Enabled = true,
        HoldSeconds = 4f,
        LivesCost = 1,
        RequireDefib = true,
        ConsumeDefib = false,
        RestoreBodyParts = true,
        RestorePercent = BodyRestorePercentConfig.CreateDefibDefaults(),
        RemoveLightBleeds = true,
        RemoveHeavyBleeds = true,
        RemoveLegFractures = true,
        RemoveArmFractures = true,
        InvulnerabilityDurationSeconds = 5f,
        InvulnerabilitySpeedPercent = 100f,
        CooldownSeconds = 90f,
        ApplyContusionOnRevive = true,
        ContusionDurationSeconds = 3f,
        ApplyPainOnRevive = true,
        PainDurationSeconds = 10f
    };
}

//====================[ RedeployReviveConfig ]====================
// Redeploy: no item requirement, the cost is lives. HoldSeconds is the key hold; there is no progress phase afterwards.
public sealed class RedeployReviveConfig : ReviveTypeConfig
{
    public const string BeltAuto = "Auto";
    public const string BeltOn = "On";
    public const string BeltOff = "Off";

    // A belt is a container worn in the ArmBand slot (WTT PackNStrap's belts). On leaves it, with what is in it, on the
    // corpse; Off keeps it on the player; Auto follows PackNStrap's loseArmbandOnDeath (see RevivalConfigService). A plain
    // armband always stays on the player.
    public string LoseBeltOnRedeploy { get; set; } = BeltAuto;

    // The rule the clients act on, LoseBeltOnRedeploy with Auto settled by the server at runtime: true keeps the belt on the
    // player. Served to clients only; null, so never written to config.json.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? KeepBeltOnRedeploy { get; set; }

    public override void Normalize()
    {
        base.Normalize();
        string rule = (LoseBeltOnRedeploy ?? "").Trim();
        LoseBeltOnRedeploy = rule.Equals(BeltOn, StringComparison.OrdinalIgnoreCase) ? BeltOn
            : rule.Equals(BeltOff, StringComparison.OrdinalIgnoreCase) ? BeltOff
            : BeltAuto;
        KeepBeltOnRedeploy = null;
    }

    // A fresh start: full health, clean wounds, a short grace period instead of a cooldown.
    public static RedeployReviveConfig CreateDefaults() => new()
    {
        Enabled = false,
        HoldSeconds = 3f,
        LivesCost = 1,
        RestoreBodyParts = true,
        RestorePercent = BodyRestorePercentConfig.CreateFullDefaults(),
        RemoveLightBleeds = true,
        RemoveHeavyBleeds = true,
        RemoveLegFractures = true,
        RemoveArmFractures = true,
        InvulnerabilityDurationSeconds = 10f,
        InvulnerabilitySpeedPercent = 100f,
        CooldownSeconds = 0f,
        ApplyContusionOnRevive = false,
        ContusionDurationSeconds = 0f,
        ApplyPainOnRevive = false,
        PainDurationSeconds = 0f
    };
}

//====================[ BodyRestorePercentConfig ]====================
public sealed class BodyRestorePercentConfig
{
    public float Head { get; set; }
    public float Chest { get; set; }
    public float Stomach { get; set; }
    public float Arms { get; set; }
    public float Legs { get; set; }

    public static BodyRestorePercentConfig CreateNeutralDefaults() => new()
    {
        Head = 20f,
        Chest = 35f,
        Stomach = 35f,
        Arms = 35f,
        Legs = 35f
    };

    public static BodyRestorePercentConfig CreateTeamDefaults() => new()
    {
        Head = 30f,
        Chest = 45f,
        Stomach = 45f,
        Arms = 45f,
        Legs = 45f
    };

    public static BodyRestorePercentConfig CreateFullDefaults() => new()
    {
        Head = 100f,
        Chest = 100f,
        Stomach = 100f,
        Arms = 100f,
        Legs = 100f
    };

    public static BodyRestorePercentConfig CreateDefibDefaults() => new()
    {
        Head = 60f,
        Chest = 75f,
        Stomach = 75f,
        Arms = 75f,
        Legs = 75f
    };

    public void Normalize()
    {
        Head = Math.Clamp(Head, 0f, 100f);
        Chest = Math.Clamp(Chest, 0f, 100f);
        Stomach = Math.Clamp(Stomach, 0f, 100f);
        Arms = Math.Clamp(Arms, 0f, 100f);
        Legs = Math.Clamp(Legs, 0f, 100f);
    }
}

//====================[ ProtectionConfig ]====================
public sealed class ProtectionConfig
{
    public bool BlockDeathInCritical { get; set; } = true;
    public bool EnableGodMode { get; set; } = true;
    public bool EnableGhostMode { get; set; } = true;
    // Chance (0-1) that a headshot which would down a player kills them outright instead; 0 turns it off.
    public float DeathFromHeadshotChance { get; set; }

    public void Normalize()
    {
        DeathFromHeadshotChance = Math.Clamp(DeathFromHeadshotChance, 0f, 1f);
    }
}

//====================[ TeamHealingConfig ]====================
public sealed class TeamHealingConfig
{
    public bool Enabled { get; set; } = true;
    public float UseTimeMultiplier { get; set; } = 1f;
    public float MinHpResourceToDisplay { get; set; } = 50f;
    public float NutritionMinDeficitToDisplay { get; set; } = 0.5f;
    public bool AllowLootDownedPlayers { get; set; } = true;

    public void Normalize()
    {
        UseTimeMultiplier = Math.Max(0.01f, UseTimeMultiplier);
        MinHpResourceToDisplay = Math.Max(0f, MinHpResourceToDisplay);
        NutritionMinDeficitToDisplay = Math.Max(0f, NutritionMinDeficitToDisplay);
    }
}

//====================[ DevelopmentGameplayConfig ]====================
public sealed class DevelopmentGameplayConfig
{
    // Turns on the clients' debug logging and the revive, network and self-revive traces.
    public bool DebugMode { get; set; }
}
