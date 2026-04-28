using System;
using System.Collections.Generic;
using System.Linq;
using RoR2;
using UnityEngine;

namespace CatchupLoot
{
    public static class PlayerCatchupManager
    {
        private static readonly Dictionary<ItemTier, float> TierWeights = new()
        {
            [ItemTier.Tier1] = 1f,   // white
            [ItemTier.Tier2] = 3f,   // green
            [ItemTier.Tier3] = 10f,  // red
            [ItemTier.Boss] = 15f,   // yellow / boss
        };

        private static readonly HashSet<ItemTier> IgnoredTiers = new()
        {
            ItemTier.Lunar,
            ItemTier.VoidTier1,
            ItemTier.VoidTier2,
            ItemTier.VoidTier3,
            ItemTier.VoidBoss,
            ItemTier.NoTier,
        };

        public static ItemTier? GetCatchupTier(NetworkUser user)
        {
            var players = GetPlayers();
            if (players.Count <= 1) return null;

            var allCounts = new Dictionary<uint, Dictionary<ItemTier, int>>();
            foreach (var p in players)
            {
                if (p?.master?.inventory != null)
                    allCounts[p.netId.Value] = CountItemsByTier(p);
            }

            if (allCounts.Count <= 1) return null;
            if (!allCounts.TryGetValue(user.netId.Value, out var myCounts)) return null;

            var maxCounts = new Dictionary<ItemTier, int>();
            foreach (var tier in TierWeights.Keys)
            {
                maxCounts[tier] = allCounts.Values
                    .Select(c => c.TryGetValue(tier, out var v) ? v : 0)
                    .Max();
            }

            ItemTier? bestTier = null;
            float bestScore = 0f;

            foreach (var tier in TierWeights.Keys)
            {
                int deficit = maxCounts[tier] - (myCounts.TryGetValue(tier, out var v) ? v : 0);
                if (deficit > 0)
                {
                    float score = deficit * TierWeights[tier];
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestTier = tier;
                    }
                }
            }

            return bestTier;
        }

        public static int GetDeficit(NetworkUser user, ItemTier tier)
        {
            var players = GetPlayers();
            if (players.Count <= 1) return 0;

            var allCounts = new Dictionary<uint, Dictionary<ItemTier, int>>();
            foreach (var p in players)
            {
                if (p?.master?.inventory != null)
                    allCounts[p.netId.Value] = CountItemsByTier(p);
            }

            if (!allCounts.TryGetValue(user.netId.Value, out var myCounts)) return 0;

            int myCount = myCounts.TryGetValue(tier, out var c) ? c : 0;
            int maxCount = allCounts.Values.Select(dict => dict.TryGetValue(tier, out var v) ? v : 0).Max();
            return Math.Max(0, maxCount - myCount);
        }

        public static float GetCatchupChance(int deficit, ItemTier tier)
        {
            if (deficit <= 0) return 0f;
            return Math.Min(deficit * 0.05f, 0.5f);
        }

        public static PickupIndex GetRandomPickupForTier(ItemTier tier)
        {
            if (Run.instance == null) return PickupIndex.none;

            try
            {
                var list = tier switch
                {
                    ItemTier.Tier1 => Run.instance.availableTier1DropList,
                    ItemTier.Tier2 => Run.instance.availableTier2DropList,
                    ItemTier.Tier3 => Run.instance.availableTier3DropList,
                    ItemTier.Boss => Run.instance.availableBossDropList,
                    _ => null,
                };

                if (list != null && list.Count > 0)
                    return list[UnityEngine.Random.Range(0, list.Count)];
            }
            catch { }

            return PickupIndex.none;
        }

        private static List<NetworkUser> GetPlayers()
        {
            if (NetworkUser.readOnlyInstancesList != null && NetworkUser.readOnlyInstancesList.Count > 0)
                return NetworkUser.readOnlyInstancesList.ToList();

            return PlayerCharacterMasterController.instances
                .Where(p => p?.networkUser != null)
                .Select(p => p.networkUser)
                .ToList();
        }

        private static Dictionary<ItemTier, int> CountItemsByTier(NetworkUser user)
        {
            var result = new Dictionary<ItemTier, int>();
            var inv = user?.master?.inventory;
            if (inv == null) return result;

            foreach (ItemTier tier in Enum.GetValues(typeof(ItemTier)))
            {
                if (IgnoredTiers.Contains(tier)) continue;
                try { result[tier] = inv.GetTotalItemCountOfTier(tier); }
                catch { result[tier] = 0; }
            }
            return result;
        }
    }
}
