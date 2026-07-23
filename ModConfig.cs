using BepInEx.Configuration;

namespace DSPVegetationScale
{
    internal static class ModConfig
    {
        private const string GeneralSection = "0 - General / 常规";
        private const string ConfigVersionKey = "Config schema version / 配置版本";
        private const int CurrentConfigVersion = 2;

        internal static bool UpgradeLegacyGiantVegetation { get; private set; }

        internal static bool DisablePlayerVegetationCollision { get; private set; }

        internal static float MaximumPlayerColliderScale { get; private set; } = 1.5f;

        internal static float PlayerCollisionDamageMultiplier { get; private set; } = 0.1f;

        internal static DistributionSettings Bind(ConfigFile config)
        {
            UpgradeLegacyGiantVegetation = false;
            ConfigEntry<int> configVersion = config.Bind(
                GeneralSection,
                ConfigVersionKey,
                0,
                "Used for automatic configuration migration. Do not edit. / 用于自动迁移配置，请勿修改。");

            AcceptableValueRange<float> multiplierRange =
                new AcceptableValueRange<float>(1f, DistributionSettings.HardMaximumMultiplier);
            AcceptableValueRange<float> giantMultiplierRange =
                new AcceptableValueRange<float>(1f, DistributionSettings.GiantHardMaximumMultiplier);

            ConfigEntry<float> superLargeMinimum = BindPeak(
                config,
                "1 - Super-large / 超大型",
                "Peak multiplier minimum / 波峰倍数下限",
                3.5f,
                "Each super-large planet selects one peak at 0.1x precision from this inclusive range. / 每个超大型星球会从此闭区间按 0.1 倍精度随机选取一个波峰。",
                multiplierRange);
            ConfigEntry<float> superLargeMaximum = BindPeak(
                config,
                "1 - Super-large / 超大型",
                "Peak multiplier maximum / 波峰倍数上限",
                5f,
                "The upper endpoint for super-large planet peaks. / 超大型星球波峰倍数的上限。",
                multiplierRange);

            ConfigEntry<float> largeMinimum = BindPeak(
                config,
                "2 - Large / 大型",
                "Peak multiplier minimum / 波峰倍数下限",
                2.5f,
                "Each large planet selects one peak at 0.1x precision from this inclusive range. / 每个大型星球会从此闭区间按 0.1 倍精度随机选取一个波峰。",
                multiplierRange);
            ConfigEntry<float> largeMaximum = BindPeak(
                config,
                "2 - Large / 大型",
                "Peak multiplier maximum / 波峰倍数上限",
                3.5f,
                "The upper endpoint for large planet peaks. / 大型星球波峰倍数的上限。",
                multiplierRange);

            ConfigEntry<float> tripleSmallMinimum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Small peak minimum / 小型峰下限",
                1f,
                "Inclusive range used to choose the smallest peak. / 用于选取最小波峰的闭区间。",
                multiplierRange);
            ConfigEntry<float> tripleSmallMaximum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Small peak maximum / 小型峰上限",
                1.5f,
                "Inclusive range used to choose the smallest peak. / 用于选取最小波峰的闭区间。",
                multiplierRange);
            ConfigEntry<float> tripleMediumMinimum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Medium peak minimum / 中型峰下限",
                2.5f,
                "Inclusive range used to choose the middle peak. / 用于选取中间波峰的闭区间。",
                multiplierRange);
            ConfigEntry<float> tripleMediumMaximum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Medium peak maximum / 中型峰上限",
                3.5f,
                "Inclusive range used to choose the middle peak. / 用于选取中间波峰的闭区间。",
                multiplierRange);
            ConfigEntry<float> tripleLargeMinimum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Large peak minimum / 大型峰下限",
                4.75f,
                "Inclusive range used to choose the largest peak. / 用于选取最大波峰的闭区间。",
                multiplierRange);
            ConfigEntry<float> tripleLargeMaximum = BindPeak(
                config,
                "3 - Triple peak / 三峰型",
                "Large peak maximum / 大型峰上限",
                6f,
                "Inclusive range used to choose the largest peak. / 用于选取最大波峰的闭区间。",
                multiplierRange);

            const string giantSection = "4 - Giant vegetation / 巨型植被";
            ConfigEntry<float> giantPlanetChance = config.Bind(
                giantSection,
                "Planet chance / 星球概率",
                0.5f,
                new ConfigDescription(
                    "Chance that a planet contains a small group of giant vegetation. / 每个星球出现一小群巨型植被的概率。",
                    new AcceptableValueRange<float>(0f, 1f)));
            ConfigEntry<int> giantMinimumCount = config.Bind(
                giantSection,
                "Minimum count / 最少数量",
                5,
                new ConfigDescription(
                    "Minimum number of unique giant plants on a selected planet. / 被选中星球上的巨型植被最少数量。",
                    new AcceptableValueRange<int>(0, 100)));
            ConfigEntry<int> giantMaximumCount = config.Bind(
                giantSection,
                "Maximum count / 最多数量",
                15,
                new ConfigDescription(
                    "Maximum number of unique giant plants on a selected planet. / 被选中星球上的巨型植被最多数量。",
                    new AcceptableValueRange<int>(0, 100)));
            ConfigEntry<float> giantMinimumMultiplier = BindGiantMultiplier(
                config,
                giantSection,
                "Minimum multiplier / 最小倍数",
                8f,
                "Minimum final multiplier for giant vegetation. / 巨型植被最终倍数下限。",
                giantMultiplierRange);
            ConfigEntry<float> giantMaximumMultiplier = BindGiantMultiplier(
                config,
                giantSection,
                "Maximum multiplier / 最大倍数",
                15f,
                "Maximum final multiplier for giant vegetation. / 巨型植被最终倍数上限。",
                giantMultiplierRange);

            DisablePlayerVegetationCollision = config.Bind(
                "4 - Player collision / 人物碰撞",
                "Disable physical collision / 关闭物理碰撞",
                false,
                "If enabled, vegetation physics colliders are not registered for the player. Building overlap still uses prototype collider geometry. / 启用后不再为人物注册植被物理碰撞；建筑重叠仍使用原型自带碰撞体。")
                .Value;
            MaximumPlayerColliderScale = config.Bind(
                "4 - Player collision / 人物碰撞",
                "Maximum collider scale / 碰撞体最大倍数",
                1.5f,
                new ConfigDescription(
                    "Caps the physical collider scale while giant vegetation can visually reach 15x. / 限制人物物理碰撞体倍数，巨型植物视觉体积仍可达到 15 倍。",
                    new AcceptableValueRange<float>(1f, DistributionSettings.HardMaximumMultiplier)))
                .Value;
            PlayerCollisionDamageMultiplier = config.Bind(
                "4 - Player collision / 人物碰撞",
                "Vegetation damage multiplier / 植被伤害倍率",
                0.1f,
                new ConfigDescription(
                    "Multiplies vegetation damage caused by player collisions. / 人物碰撞对植被造成的伤害倍率。",
                    new AcceptableValueRange<float>(0f, 1f)))
                .Value;

            if (configVersion.Value < CurrentConfigVersion)
            {
                bool saveOnConfigSet = config.SaveOnConfigSet;
                config.SaveOnConfigSet = false;
                try
                {
                    MigrateLegacyRange(superLargeMinimum, superLargeMaximum, 7f, 7f, 3.5f, 5f);
                    MigrateLegacyRange(largeMinimum, largeMaximum, 5f, 7f, 2.5f, 3.5f);
                    MigrateLegacyRange(tripleSmallMinimum, tripleSmallMaximum, 3f, 6f, 1f, 1.5f);
                    MigrateLegacyRange(tripleMediumMinimum, tripleMediumMaximum, 7f, 7f, 2.5f, 3.5f);
                    MigrateLegacyRange(tripleLargeMinimum, tripleLargeMaximum, 7f, 7f, 4.75f, 6f);
                    UpgradeLegacyGiantVegetation = MigrateLegacyRange(
                        giantMinimumMultiplier,
                        giantMaximumMultiplier,
                        DistributionSettings.LegacyGiantMinimumMultiplier,
                        DistributionSettings.LegacyGiantMaximumMultiplier,
                        8f,
                        15f);
                    configVersion.Value = CurrentConfigVersion;
                    config.Save();
                }
                finally
                {
                    config.SaveOnConfigSet = saveOnConfigSet;
                }
            }

            return new DistributionSettings(
                superLargeMinimum.Value,
                superLargeMaximum.Value,
                largeMinimum.Value,
                largeMaximum.Value,
                tripleSmallMinimum.Value,
                tripleSmallMaximum.Value,
                tripleMediumMinimum.Value,
                tripleMediumMaximum.Value,
                tripleLargeMinimum.Value,
                tripleLargeMaximum.Value,
                giantPlanetChance.Value,
                giantMinimumCount.Value,
                giantMaximumCount.Value,
                giantMinimumMultiplier.Value,
                giantMaximumMultiplier.Value);
        }

        private static bool MigrateLegacyRange(
            ConfigEntry<float> minimum,
            ConfigEntry<float> maximum,
            float legacyMinimum,
            float legacyMaximum,
            float newMinimum,
            float newMaximum)
        {
            if (NearlyEqual(minimum.Value, legacyMinimum)
                && NearlyEqual(maximum.Value, legacyMaximum))
            {
                minimum.Value = newMinimum;
                maximum.Value = newMaximum;
                return true;
            }

            return false;
        }

        private static bool NearlyEqual(float first, float second)
        {
            return System.Math.Abs(first - second) < 0.0001f;
        }

        private static ConfigEntry<float> BindPeak(
            ConfigFile config,
            string section,
            string key,
            float defaultValue,
            string description,
            AcceptableValueRange<float> range)
        {
            return config.Bind(
                section,
                key,
                defaultValue,
                new ConfigDescription(
                    description + " Values are hard-limited to 1-7. / 所有倍数均强制限制在 1-7。",
                    range));
        }

        private static ConfigEntry<float> BindGiantMultiplier(
            ConfigFile config,
            string section,
            string key,
            float defaultValue,
            string description,
            AcceptableValueRange<float> range)
        {
            return config.Bind(
                section,
                key,
                defaultValue,
                new ConfigDescription(
                    description + " Values are hard-limited to 1-15. / 巨型植被倍数强制限制在 1-15。",
                    range));
        }
    }
}
