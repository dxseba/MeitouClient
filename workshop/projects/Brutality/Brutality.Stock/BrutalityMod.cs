using System.Globalization;
using System.Text.Json;
using Meitou.Brutality.Effects;
using Meitou.Modding;

namespace Meitou.Brutality;

/// <summary>The impact-effects build for hosts without the runtime character presentation API.</summary>
public sealed class BrutalityMod : IMod
{
    public void Initialize(ModContext context)
    {
        string path = Path.Combine(context.Folder, "brutality.json");
        var settings = File.Exists(path)
            ? JsonSerializer.Deserialize<StockSettings>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new StockSettings()
            : new StockSettings();
        settings.ReadLegacyMenuDefaults();
        // The panel's old body-part names choice seeds the setting; the setting is the switch from now on.
        var preferences = new Ui.BrutalityUiPreferences(context.Folder);
        settings.PartLabels = preferences.SavedPartLabels;
        preferences.BindPartLabels(() => settings.PartLabels);
        Ui.BrutalityUiAdapter.Preferences = preferences;
        context.AddSettings(settings);
        if (!settings.Enabled) return;

        var effects = new MasterImpactFeed(context);
        StockAnimalDamageTest.Install(context);
        StockRobotDebris.Install(context);
        StockFlyingOrgans.Setting = () => settings.FlyingOrgans;
        StockFlyingOrgans.Install(context);
        Physics.StockNativeRagdollContacts.Install(context);
        Physics.StockRagdollRoot.Install(context);
        _ = new MasterParticleHooks(context, effects.SceneForHost, allowFlatCombat: true);
        StockHeadRules.Enabled = StockHeadFragments.Install(context) && StockHeadGate.Install(context);
        StockTorsoRules.Enabled = StockTorsoFragments.Install(context);
        StockTorsoLaunch.Install(context);
        if (StockTorsoRules.Enabled) StockTorsoProxies.Install(context);
        if (StockTorsoRules.Enabled || StockHeadRules.Enabled) StockTorsoSave.Install(context);
        if (StockTorsoRules.Enabled) StockTorsoProxySave.Install(context);
        StockPartLabels.Install(context);
        StockLimbRules.Enabled = StockLimbFragments.Install(context) && StockLimbRules.Install(context);
        StockCutEquipment.Install(context);
        if (StockLimbRules.Enabled) StockLimbSave.Install(context);
        StockWeaponStains.Install(context);
        StockGarmentDamage.Install(context);
        StockTargetHooks.Install(context);
        StockWoundPresentation.BleedingSetting = () => settings.WoundBleeding;
        StockWoundRules.ScarSetting = () => settings.Scars;
        StockWoundRules.SevereHeadSetting = () => settings.SevereHeadWounds;
        StockWoundRules.Install(context, () => settings.ChestHoleRule, () => settings.CutDigits);
        if (StockDetachedPools.Install(context))
        {
            StockNativeLimbPools.Install(context);
            StockNativeHeadPools.Install(context);
        }
        StockWetBlood.Rivers = () => settings.BloodRivers;
        StockWetBlood.Pools = () => settings.WetPools;
        StockWetBlood.Shown = () => settings.BloodPools;
        StockWetBlood.Darkness = () => settings.GroundBloodDarkness;
        StockBloodRibbon.Reflection = () => settings.PoolReflections;
        StockWetBlood.Install(context);
        StockStumpSpurts.Enabled = () => settings.StumpSpurts;
        StockStumpSpurts.Install(context);
        StockStridePrints.Enabled = () => settings.BloodRivers || settings.WetPools;
        StockStridePrints.Install(context);
        StockBowelSave.Install(context);
#if BRUTALITY_STOCK_SAVE_PROBE
        StockTorsoSaveProbe.Install(context);
        StockSandboxCombatProbe.Install(context);
#endif
        StockSaveMigration.Install(context);
        bool testMaximum = Environment.GetEnvironmentVariable("MEITOU_BRUTALITY_TEST_MAX_LEVEL") == "1";
        StockProgression.Unrestricted = () => testMaximum || settings.GoreWithoutProgression;
        StockProgression.Install(context, () => settings.HudButton);
        StockSandboxProfile.Install(context, settings.DeveloperTools);
        if (settings.DeveloperTools) StockDebugPreview.Install(context);
        StockJitWarmup.Start();
        if (StockLimbRules.Enabled) context.Log("Brutality stock limb fragments initialized");
        if (StockTorsoRules.Enabled) context.Log("Brutality stock torso fragments initialized");
        if (StockHeadRules.Enabled) context.Log("Brutality stock head fragments initialized");
        context.Log("Brutality impact effects and progression initialized on stock master");
    }

    sealed class StockSettings
    {
        public bool DeveloperTools { get; set; }
        [Setting("Brutality (restart required)", Hint = "Enables Brutality progression, advanced wounds and extra combat effects.")]
        public bool Enabled { get; set; } = true;

        [Setting("Gore without progression", Hint = "On: effects use level 100 while the skill still trains normally. Lethal torso slashes and blade thrusts dealing at least full torso part HP in cut damage can cleave. Keep Brutality enabled.")]
        public bool GoreWithoutProgression { get; set; }

        [Setting("Brutality button on the HUD",
            Hint = "Shows a Brutality button and panel at the top right. The skill is always in the Combat column of the skills window.")]
        public bool HudButton { get; set; }

        [Setting("Body-part names with Alt", Hint = "Holding Alt names severed heads, limbs and organs on the ground.")]
        public bool PartLabels { get; set; } = true;

        [Setting("Martial arts punch-through", Hint = "A bare-handed blow to the chest or stomach with enough damage leaves a hole through the body.")]
        public bool ChestHoles { get; set; } = true;

        [Setting("Punch-through only on killing blows", Hint = "On: only a punch that kills opens the hole (fights usually end in a knockout first).")]
        public bool ChestHoleLethalOnly { get; set; }

        [Setting("Punch-through damage (% of part health)",
            Hint = "Damage after armour needed, as a share of the struck chest's or stomach's maximum health.", Min = 10, Max = 150, Step = 5)]
        public int ChestHoleDamagePercent { get; set; } = 50;

        [Setting("Punch-through size (%)", Hint = "Scales the holes of new punches; holes already made keep their size.", Min = 50, Max = 150, Step = 5)]
        public int ChestHoleSizePercent { get; set; } = 100;

        [Setting("Severed fingers and toes", Hint = "A hard cut to an arm or leg can take off fingers or toes. Off: no new ones are cut; those already lost stay lost.")]
        public bool CutDigits { get; set; } = true;

        [Setting("Wound bleeding", Hint = "New cuts and stabs bleed for a few seconds and leave blood run down the skin or clothes until they heal.")]
        public bool WoundBleeding { get; set; } = true;

        [Setting("Scars", Hint = "Healed cuts and stabs leave a pale scar where they were. Off: no new scars; those already made stay.")]
        public bool Scars { get; set; } = true;

        [Setting("Severe head wounds", Hint = "A heavy blow to the head can take off the jaw, tear the scalp or break the skull; they mend when the head heals. Off: none are made and those already made are hidden (they come back if it is turned on again).")]
        public bool SevereHeadWounds { get; set; } = true;

        [Setting("Blood rivers", Hint = "Where a fight pools a lot of blood, a wet stream of it runs downhill and gathers in a pool where the ground levels out.")]
        public bool BloodRivers { get; set; } = true;

        [Setting("Blood pools", Hint = "Off: no pools of blood on the ground at all, wet or flat; the splashes, smears and drops stay (as with a blood retexture mod).")]
        public bool BloodPools { get; set; } = true;

        [Setting("Wet blood pools", Hint = "Pools of blood on the ground are drawn as a glossy, slightly see-through liquid that catches the sun, instead of flat paint.")]
        public bool WetPools { get; set; } = true;

        [Setting("Blood pool reflections (%)", Hint = "How much the wet blood pools and streams mirror the sky and what stands over them, darkened and stained red as a dark liquid mirrors. 0: a dull film.", Min = 0, Max = 100, Step = 5)]
        public int PoolReflections { get; set; } = 60;

        [Setting("Ground blood darkness (%)", Hint = "Darkens the blood painted on the ground (splashes, smears, drops and footprints) towards a deep red. 0: the game's own colour.", Min = 0, Max = 80, Step = 5)]
        public int GroundBloodDarkness { get; set; } = 50;

        [Setting("Stump blood spurts", Hint = "A severed limb and a body cut in two spurt blood from the cut in pulses, as a neck does after a decapitation, leaving splashes and small pools where it lands.")]
        public bool StumpSpurts { get; set; } = true;

        [Setting("Flying organs", Hint = "A torso cleave throws organs out of the body, each torn in two, that land with a spatter of blood.")]
        public bool FlyingOrgans { get; set; } = true;

        // The host applies saved stock values after these fallbacks, keyed by the stock manifest id.
        // Match its config path precedence and leave the old mod's settings file intact.
        internal void ReadLegacyMenuDefaults()
        {
            const string fileName = "meitou.user.json";
            var path = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }
                .Select(directory => Path.Combine(directory, fileName)).FirstOrDefault(File.Exists);
            if (path is null) return;
            try
            {
                if (new FileInfo(path).Length > 4 * 1024 * 1024) return;
                using var stream = File.OpenRead(path);
                using var document = JsonDocument.Parse(stream);
                if (document.RootElement.ValueKind != JsonValueKind.Object
                    || !document.RootElement.TryGetProperty("modSettings", out var groups) || groups.ValueKind != JsonValueKind.Object
                    || !groups.TryGetProperty("dxseba.brutality", out var old) || old.ValueKind != JsonValueKind.Object) return;

                Enabled = Switch("GoreEnabled", Enabled);
                ChestHoles = Switch(nameof(ChestHoles), ChestHoles);
                ChestHoleLethalOnly = Switch(nameof(ChestHoleLethalOnly), ChestHoleLethalOnly);
                ChestHoleDamagePercent = Slider(nameof(ChestHoleDamagePercent), ChestHoleDamagePercent, 10);
                ChestHoleSizePercent = Slider(nameof(ChestHoleSizePercent), ChestHoleSizePercent, 50);

                string? Value(string key) => old.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.String
                    ? property.GetString() : null;
                bool Switch(string key, bool fallback) => bool.TryParse(Value(key), out var value) ? value : fallback;
                int Slider(string key, int fallback, int minimum) =>
                    int.TryParse(Value(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                    && value >= minimum && value <= 150 && value % 5 == 0 ? value : fallback;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        }

        public ChestHoleRule ChestHoleRule => new(ChestHoles, ChestHoleLethalOnly, ChestHoleDamagePercent / 100f, ChestHoleSizePercent / 100f);
    }
}
