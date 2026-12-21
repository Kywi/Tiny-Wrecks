using System;
using UnityEngine;

namespace TinyWrecks.Config
{
    public enum RoundMutator
    {
        None = 0,
        MoonGravity = 1,
        TurboNitro = 2,
        BlackIce = 3,
        OneWheelDerby = 4,
        TntAirdrop = 5,
        Random = 6
    }

    public enum MissionObjectiveType
    {
        DuelBestOf = 0,
        SurvivalWaves = 1,
        BossDuel = 2
    }

    public readonly struct MissionDefinition
    {
        public readonly int Number;
        public readonly string Title;
        public readonly string Briefing;
        public readonly int ArenaIndex;
        public readonly int PlayerVehicleIndex;
        public readonly int EnemyVehicleIndex;
        public readonly MissionObjectiveType ObjectiveType;
        public readonly int TargetCount;
        public readonly RoundMutator Mutator;
        public readonly float EnemyScaleMultiplier;
        public readonly float EnemyMotorMultiplier;
        public readonly float SuddenDeathDelayOverride;
        public readonly int[] WaveVehicleIndices;

        public MissionDefinition(
            int number,
            string title,
            string briefing,
            int arenaIndex,
            int playerVehicleIndex,
            int enemyVehicleIndex,
            MissionObjectiveType objectiveType,
            int targetCount,
            RoundMutator mutator = RoundMutator.None,
            float enemyScaleMultiplier = 1f,
            float enemyMotorMultiplier = 1f,
            float suddenDeathDelayOverride = -1f,
            int[] waveVehicleIndices = null)
        {
            Number = number;
            Title = title;
            Briefing = briefing;
            ArenaIndex = arenaIndex;
            PlayerVehicleIndex = playerVehicleIndex;
            EnemyVehicleIndex = enemyVehicleIndex;
            ObjectiveType = objectiveType;
            TargetCount = targetCount;
            Mutator = mutator;
            EnemyScaleMultiplier = enemyScaleMultiplier;
            EnemyMotorMultiplier = enemyMotorMultiplier;
            SuddenDeathDelayOverride = suddenDeathDelayOverride;
            WaveVehicleIndices = waveVehicleIndices;
        }

        public int GetEnemyVehicleIndexForWave(int waveZeroBased)
        {
            if (WaveVehicleIndices == null || WaveVehicleIndices.Length == 0)
            {
                return EnemyVehicleIndex;
            }

            return WaveVehicleIndices[Mathf.Abs(waveZeroBased) % WaveVehicleIndices.Length];
        }
    }

    /// <summary>
    /// Static registry of Stage 4 Chaos mutator labels and the 12-mission Solo Campaign.
    /// Arena indices match MatchManager.arenaPrefabs (0..6); vehicle indices match MatchManager.vehicleCatalog (0..8).
    /// </summary>
    public static class MissionCatalog
    {
        public const int MissionCount = 12;

        public static readonly MissionDefinition[] All =
        {
            new MissionDefinition(
                1,
                "ROOKIE DUEL",
                "Warm up the tires in Classic Stadium. First to 2 stars wins!",
                arenaIndex: 0,
                playerVehicleIndex: 0,
                enemyVehicleIndex: 4,
                MissionObjectiveType.DuelBestOf,
                targetCount: 2,
                RoundMutator.None),

            new MissionDefinition(
                2,
                "SAW PIT SCRAP",
                "Pin the Buggy into the center floor saw. First to 2 stars wins!",
                arenaIndex: 1,
                playerVehicleIndex: 5,
                enemyVehicleIndex: 0,
                MissionObjectiveType.DuelBestOf,
                targetCount: 2,
                RoundMutator.None),

            new MissionDefinition(
                3,
                "MOONSHOT DOME",
                "Low-G halfpipe flips! Catch air and dunk the Formula helmet!",
                arenaIndex: 3,
                playerVehicleIndex: 4,
                enemyVehicleIndex: 2,
                MissionObjectiveType.DuelBestOf,
                targetCount: 2,
                RoundMutator.MoonGravity),

            new MissionDefinition(
                4,
                "CRATER SWEEP",
                "Survive 3 waves across armed floor mines and volatile TNT crates!",
                arenaIndex: 4,
                playerVehicleIndex: 1,
                enemyVehicleIndex: 0,
                MissionObjectiveType.SurvivalWaves,
                targetCount: 3,
                RoundMutator.None,
                waveVehicleIndices: new[] { 0, 5, 4 }),

            new MissionDefinition(
                5,
                "BRIDGE BREAKER",
                "Overdrive engines on brittle steel slabs. Drop the Bus into acid!",
                arenaIndex: 5,
                playerVehicleIndex: 7,
                enemyVehicleIndex: 6,
                MissionObjectiveType.DuelBestOf,
                targetCount: 2,
                RoundMutator.TurboNitro),

            new MissionDefinition(
                6,
                "GLACIER DERBY",
                "Zero tire grip over the acid sea! Control your slide or drown.",
                arenaIndex: 2,
                playerVehicleIndex: 3,
                enemyVehicleIndex: 1,
                MissionObjectiveType.DuelBestOf,
                targetCount: 2,
                RoundMutator.BlackIce),

            new MissionDefinition(
                7,
                "AXLE GAUNTLET",
                "Every car starts on one wheel! Clear 3 waves in the Saw Pit!",
                arenaIndex: 1,
                playerVehicleIndex: 0,
                enemyVehicleIndex: 4,
                MissionObjectiveType.SurvivalWaves,
                targetCount: 3,
                RoundMutator.OneWheelDerby,
                waveVehicleIndices: new[] { 4, 2, 5 }),

            new MissionDefinition(
                8,
                "IRON FOUNDRY",
                "Bait the Heavy Rig under the overhead press! First to 3 stars!",
                arenaIndex: 6,
                playerVehicleIndex: 5,
                enemyVehicleIndex: 3,
                MissionObjectiveType.DuelBestOf,
                targetCount: 3,
                RoundMutator.None),

            new MissionDefinition(
                9,
                "TNT OVERLOAD",
                "Live TNT crates drop every 4.5s! Outlast 4 explosive waves!",
                arenaIndex: 4,
                playerVehicleIndex: 2,
                enemyVehicleIndex: 1,
                MissionObjectiveType.SurvivalWaves,
                targetCount: 4,
                RoundMutator.TntAirdrop,
                waveVehicleIndices: new[] { 1, 7, 6, 3 }),

            new MissionDefinition(
                10,
                "NITRO PRESS",
                "Turbo overdrive meets the foundry crusher! First to 3 stars!",
                arenaIndex: 6,
                playerVehicleIndex: 1,
                enemyVehicleIndex: 7,
                MissionObjectiveType.DuelBestOf,
                targetCount: 3,
                RoundMutator.TurboNitro),

            new MissionDefinition(
                11,
                "ICE BRIDGE SIEGE",
                "Black ice + collapsing bridge deck! Clear 4 tough waves!",
                arenaIndex: 5,
                playerVehicleIndex: 7,
                enemyVehicleIndex: 5,
                MissionObjectiveType.SurvivalWaves,
                targetCount: 4,
                RoundMutator.BlackIce,
                waveVehicleIndices: new[] { 5, 3, 1, 7 }),

            new MissionDefinition(
                12,
                "BOSS: MEGA-DOZER",
                "Stand your ground on Dozer Pit! Avoid being bulldozed into molten slag by Mega-Dozer!",
                arenaIndex: 7,
                playerVehicleIndex: 3,
                enemyVehicleIndex: 8,
                MissionObjectiveType.BossDuel,
                targetCount: 3,
                RoundMutator.None,
                enemyScaleMultiplier: 1.38f,
                enemyMotorMultiplier: 1.15f,
                suddenDeathDelayOverride: 16f)
        };

        public static MissionDefinition GetMission(int zeroBasedIndex)
        {
            int clamped = Mathf.Clamp(zeroBasedIndex, 0, All.Length - 1);
            return All[clamped];
        }

        public static RoundMutator ResolveConcreteMutator(RoundMutator selected)
        {
            if (selected != RoundMutator.Random)
            {
                return selected;
            }

            // Pick among concrete chaos mutators (MoonGravity..TntAirdrop)
            return (RoundMutator)UnityEngine.Random.Range((int)RoundMutator.MoonGravity, (int)RoundMutator.TntAirdrop + 1);
        }

        public static string GetMutatorLabel(RoundMutator mutator)
        {
            return mutator switch
            {
                RoundMutator.None => "OFF",
                RoundMutator.MoonGravity => "MOON GRAVITY",
                RoundMutator.TurboNitro => "TURBO NITRO",
                RoundMutator.BlackIce => "BLACK ICE",
                RoundMutator.OneWheelDerby => "ONE-WHEEL",
                RoundMutator.TntAirdrop => "TNT AIRDROP",
                RoundMutator.Random => "RANDOM",
                _ => "OFF"
            };
        }
    }
}
