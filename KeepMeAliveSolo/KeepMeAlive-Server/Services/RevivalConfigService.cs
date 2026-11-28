//====================[ Imports ]====================
using System.Reflection;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Utils;

namespace KeepMeAlive.Server.Services;

//====================[ RevivalConfigService ]====================
[Injectable(InjectionType.Singleton)]
public class RevivalConfigService(
    ModHelper modHelper,
    JsonUtil jsonUtil,
    IReadOnlyList<SptMod> loadedMods,
    LostOnDeathConfig lostOnDeathConfig,
    ISptLogger<RevivalConfigService> logger)
{
    // WTT PackNStrap, whose belts are worn in the ArmBand slot.
    private const string PackNStrapGuid = "com.wtt.packnstrap";

    //====================[ State ]====================
    // Loaded and normalized once at pre-load, then served to clients.
    public RevivalServerConfig Config { get; private set; } = new();

    public string ModPath => modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
    public string ConfigPath => Path.Combine(ModPath, "config.json");

    //====================[ Lifecycle ]====================
    public async Task OnPreLoadAsync()
    {
        string? originalJson = File.Exists(ConfigPath) ? await File.ReadAllTextAsync(ConfigPath) : null;

        RevivalServerConfig? loaded = null;
        bool parseFailed = false;
        if (originalJson != null)
        {
            try
            {
                loaded = jsonUtil.Deserialize<RevivalServerConfig>(originalJson);
            }
            catch (Exception ex)
            {
                parseFailed = true;
                logger.Error($"[KeepMeAlive.Server] config.json is not valid JSON ({ex.Message}). Using defaults for this session; fix or delete the file to regenerate it.");
            }
        }

        Config = loaded ?? new RevivalServerConfig();
        Config.Normalize();

        // Write the file when it is missing or normalization adds or changes fields.
        string normalizedJson = jsonUtil.Serialize(Config, true) ?? string.Empty;
        if (!parseFailed && !string.Equals(originalJson?.Trim(), normalizedJson.Trim(), StringComparison.Ordinal))
        {
            await File.WriteAllTextAsync(ConfigPath, normalizedJson);
        }
    }

    //====================[ Served Config ]====================
    // What the client gets: the file's settings plus what the server settles at runtime. Settled on the first request,
    // when every mod has loaded (PackNStrap changes SPT's lost-on-death rule as it loads).
    public RevivalServerConfig GetServedConfig()
    {
        var redeploy = Config.Gameplay.Redeploy;
        redeploy.KeepBeltOnRedeploy ??= !LosesBeltOnRedeploy(redeploy.LoseBeltOnRedeploy);
        return Config;
    }

    // Auto leaves the belt on the corpse exactly when death would take it: PackNStrap's own loseArmbandOnDeath when its
    // config can be read, otherwise SPT's lost-on-death rule for the ArmBand slot (which PackNStrap turns on when that
    // setting is on, and which is what decides without PackNStrap). Leaving it on the corpse is the last resort.
    private bool LosesBeltOnRedeploy(string rule)
    {
        if (rule == RedeployReviveConfig.BeltOn) return true;
        if (rule == RedeployReviveConfig.BeltOff) return false;

        bool? packNStrap = ReadPackNStrapLoseArmbandOnDeath();
        bool lose = packNStrap ?? lostOnDeathConfig.Equipment?.ArmBand ?? true;
        string from = packNStrap.HasValue ? "PackNStrap loseArmbandOnDeath" : "SPT lost-on-death ArmBand";
        logger.Info($"[KeepMeAlive.Server] Redeploy belts: Auto, {(lose ? "left on the corpse" : "kept by the player")} ({from}).");
        return lose;
    }

    // PackNStrap's loseArmbandOnDeath, or null when PackNStrap is not loaded or its config can't be read. A missing key
    // reads as false, as PackNStrap itself reads it. Its config is JSONC, so comments and trailing commas are allowed.
    private bool? ReadPackNStrapLoseArmbandOnDeath()
    {
        try
        {
            var mod = loadedMods.FirstOrDefault(m =>
                string.Equals(m.ModMetadata?.ModGuid, PackNStrapGuid, StringComparison.OrdinalIgnoreCase));
            if (mod == null) return null;

            // The folder PackNStrap reads its own config from: its assembly's (the folder name can differ).
            var assembly = mod.Assemblies?.FirstOrDefault(a => !string.IsNullOrEmpty(a.Location));
            string folder = assembly != null ? modHelper.GetAbsolutePathToModFolder(assembly) : Path.GetFullPath(mod.Directory);
            string path = Path.Combine(folder, "config", "config.jsonc");
            if (!File.Exists(path)) return null;

            using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("loseArmbandOnDeath", out var value)) return false;
            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            };
        }
        catch (Exception ex)
        {
            logger.Warning($"[KeepMeAlive.Server] Could not read PackNStrap's config ({ex.Message}); using SPT's lost-on-death rule.");
            return null;
        }
    }
}
