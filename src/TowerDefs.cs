using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MuckTD
{
    public enum TowerType
    {
        Archer = 0,
        Sniper = 1,
        Repeater = 2,
        Cannon = 3,
        Ballista = 4,
        Frost = 5,
        Repulsor = 6,
        Amplifier = 7
    }

    public enum TargetMode
    {
        First,      // closest to the Core
        Strongest,  // highest current HP
        Closest,    // closest to the tower
        Boss        // bosses, then the strongest
    }

    public class TowerDef
    {
        public TowerType Type;
        public string Name;
        public string Role;
        public string EliteText;
        public bool Special;
        public float Damage;
        public float Range;
        public float Cooldown;
        public float Hp;
        public float CostScale;
        public float Splash;
        public float Width;
        public TargetMode Mode;
        public Color Accent;
    }

    public struct Cost
    {
        public string Item;
        public int Amount;

        public Cost(string item, int amount)
        {
            Item = item;
            Amount = amount;
        }
    }

    public static class TowerDefs
    {
        public const int MaxTier = 5;
        public const float TowerRadius = 1.0f;
        public static readonly string[] ModeNames = { "Nearest to the Core", "Strongest", "Nearest to the tower", "Bosses first" };

        /// <summary>Repulsors hit everything around them and Amplifiers nothing, so there is nothing to choose.</summary>
        public static bool HasModes(TowerType t) { return t != TowerType.Repulsor && t != TowerType.Amplifier; }

        public static readonly TowerDef[] All =
        {
            new TowerDef { Type = TowerType.Archer, Name = "Archer Guard", Role = "Medium range, reliable single target",
                EliteText = "Twin arrows + 15% crit (x2.5)", Damage = 20f, Range = 22f, Cooldown = 0.85f, Hp = 450f, CostScale = 1.0f,
                Mode = TargetMode.First, Accent = new Color(1f, 0.75f, 0.35f) },
            new TowerDef { Type = TowerType.Sniper, Name = "Marksman", Role = "Long range, high damage, targets strongest",
                EliteText = "Double shot + 35% crit (x3)", Damage = 60f, Range = 40f, Cooldown = 2.15f, Hp = 350f, CostScale = 1.25f,
                Mode = TargetMode.Strongest, Accent = new Color(0.9f, 0.95f, 1f) },
            new TowerDef { Type = TowerType.Repeater, Name = "Repeater", Role = "Short range, very high fire rate",
                EliteText = "Triple-target volleys", Damage = 6f, Range = 14f, Cooldown = 0.16f, Hp = 500f, CostScale = 1.1f,
                Mode = TargetMode.Closest, Accent = new Color(1f, 0.92f, 0.3f) },
            new TowerDef { Type = TowerType.Cannon, Name = "Mortar Cannon", Role = "Slow, AoE splash damage",
                EliteText = "Huge blast + 3 cluster bomblets", Damage = 38f, Range = 24f, Cooldown = 2.6f, Hp = 600f, CostScale = 1.4f,
                Splash = 5f, Mode = TargetMode.First, Accent = new Color(1f, 0.45f, 0.15f) },
            new TowerDef { Type = TowerType.Ballista, Name = "Piercing Ballista", Role = "Bolt pierces every enemy in a line",
                EliteText = "Double wide bolts", Damage = 32f, Range = 30f, Cooldown = 2.0f, Hp = 500f, CostScale = 1.3f,
                Width = 1.4f, Mode = TargetMode.First, Accent = new Color(0.55f, 1f, 0.55f) },
            new TowerDef { Type = TowerType.Frost, Name = "Cryo Spire", Role = "Slows all nearby, periodically freezes", Special = true,
                EliteText = "Chain freeze: freezes all + spreads", Damage = 3f, Range = 13f, Cooldown = 1.25f, Hp = 450f, CostScale = 1.2f,
                Mode = TargetMode.Closest, Accent = new Color(0.45f, 0.9f, 1f) },
            new TowerDef { Type = TowerType.Repulsor, Name = "Repulsor", Role = "Knocks enemies back toward spawn (long CD)", Special = true,
                EliteText = "Mega knockback + 1.5s stun, 20m", Damage = 10f, Range = 11f, Cooldown = 10f, Hp = 650f, CostScale = 1.2f,
                Mode = TargetMode.Closest, Accent = new Color(0.8f, 0.45f, 1f) },
            new TowerDef { Type = TowerType.Amplifier, Name = "Amplifier", Role = "Boosts damage & fire rate of nearby towers", Special = true,
                EliteText = "+40% damage, +30% fire rate", Damage = 0f, Range = 13f, Cooldown = 1f, Hp = 400f, CostScale = 1.5f,
                Mode = TargetMode.Closest, Accent = new Color(1f, 0.85f, 0.2f) },
        };

        public static readonly float[] DmgMult = { 0f, 1f, 1.9f, 3.4f, 6f, 11f };
        public static readonly float[] RangeAdd = { 0f, 0f, 2f, 4f, 6f, 10f };
        public static readonly float[] RateMult = { 0f, 1f, 1.12f, 1.25f, 1.4f, 1.75f };
        public static readonly float[] HpMult = { 0f, 1f, 1.8f, 3f, 4.5f, 7.5f };
        public static readonly float[] AmpDamage = { 0f, 0.10f, 0.15f, 0.20f, 0.27f, 0.40f };
        public static readonly float[] AmpRate = { 0f, 0.08f, 0.12f, 0.16f, 0.20f, 0.30f };

        public static readonly string[] TierNames = { "-", "Wood/Stone", "Iron", "Mithril/Gold", "Adamantite", "Obamium/Chunkium" };

        public static readonly Color[] TierBody =
        {
            Color.gray,
            new Color(0.55f, 0.42f, 0.28f),   // wood / stone
            new Color(0.62f, 0.64f, 0.68f),   // iron
            new Color(0.35f, 0.72f, 1.00f),   // mithril (gold trim)
            new Color(0.85f, 0.16f, 0.22f),   // adamantite
            new Color(0.72f, 0.22f, 1.00f),   // obamium / chunkium (elite)
        };

        public static readonly Color[] TierTrim =
        {
            Color.gray,
            new Color(0.45f, 0.45f, 0.45f),
            new Color(0.40f, 0.42f, 0.46f),
            new Color(1.00f, 0.80f, 0.25f),
            new Color(0.35f, 0.05f, 0.08f),
            new Color(1.00f, 0.55f, 0.95f),
        };

        public static TowerDef Get(TowerType t)
        {
            int i = (int)t;
            if (i < 0 || i >= All.Length) i = 0;
            return All[i];
        }

        public static int ClampTier(int tier)
        {
            return Mathf.Clamp(tier, 1, MaxTier);
        }

        public static int MaxHp(TowerType t, int tier)
        {
            tier = ClampTier(tier);
            return Mathf.Max(50, Mathf.RoundToInt(Get(t).Hp * HpMult[tier] * Plugin.TowerHpMultiplier.Value));
        }

        public static float Range(TowerType t, int tier)
        {
            tier = ClampTier(tier);
            TowerDef d = Get(t);
            if (t == TowerType.Repulsor)
            {
                return tier >= 5 ? 20f : d.Range + (tier - 1) * 1.5f;
            }
            if (t == TowerType.Frost || t == TowerType.Amplifier)
            {
                return d.Range + RangeAdd[tier] * 0.5f;
            }
            return d.Range + RangeAdd[tier];
        }

        public static float BaseCooldown(TowerType t, int tier)
        {
            tier = ClampTier(tier);
            TowerDef d = Get(t);
            if (t == TowerType.Repulsor)
            {
                return tier >= 5 ? 5f : d.Cooldown - (tier - 1);
            }
            return d.Cooldown / RateMult[tier];
        }

        public static float BaseDamage(TowerType t, int tier)
        {
            tier = ClampTier(tier);
            return Get(t).Damage * DmgMult[tier];
        }

        /// <summary>Cost to BUILD (tier 1) or to UPGRADE INTO the given tier.</summary>
        public static List<Cost> TierCost(TowerType t, int tier)
        {
            float s = Get(t).CostScale;
            List<Cost> list = new List<Cost>();
            switch (ClampTier(tier))
            {
                case 1:
                    list.Add(new Cost(Items.Wood, Mathf.CeilToInt(20f * s)));
                    list.Add(new Cost(Items.Rock, Mathf.CeilToInt(12f * s)));
                    break;
                case 2:
                    list.Add(new Cost(Items.Iron, Mathf.CeilToInt(6f * s)));
                    break;
                case 3:
                    list.Add(new Cost(Items.Mithril, Mathf.CeilToInt(5f * s)));
                    list.Add(new Cost(Items.Gold, Mathf.CeilToInt(4f * s)));
                    break;
                case 4:
                    list.Add(new Cost(Items.Adamantite, Mathf.CeilToInt(6f * s)));
                    break;
                case 5:
                    list.Add(new Cost(Items.Obamium, Mathf.CeilToInt(4f * s)));
                    list.Add(new Cost(Items.Chunkium, Mathf.CeilToInt(3f * s)));
                    break;
            }
            return list;
        }

        /// <summary>Repair = 50% of the current tier's material cost, scaled by missing HP (min 1 each).</summary>
        public static List<Cost> RepairCost(TowerType t, int tier, int hp, int maxHp)
        {
            float missing = maxHp <= 0 ? 1f : Mathf.Clamp01(1f - hp / (float)maxHp);
            List<Cost> list = new List<Cost>();
            foreach (Cost c in TierCost(t, tier))
            {
                list.Add(new Cost(c.Item, Mathf.Max(1, Mathf.CeilToInt(c.Amount * 0.5f * missing))));
            }
            return list;
        }

        public static List<Cost> CoreRepairCost(int day)
        {
            List<Cost> list = new List<Cost> { new Cost(Items.Wood, 30), new Cost(Items.Rock, 20) };
            if (day >= 8) list.Add(new Cost(Items.Iron, 4));
            if (day >= 16) list.Add(new Cost(Items.Mithril, 3));
            return list;
        }
    }

    /// <summary>Inventory helpers. Item names verified from Muck's serialized InventoryItem assets.</summary>
    public static class Items
    {
        public const string Wood = "Wood";
        public const string Rock = "Rock";
        public const string Iron = "Iron bar";
        public const string Gold = "Gold bar";
        public const string Mithril = "Mithril bar";
        public const string Adamantite = "Adamantite bar";
        public const string Obamium = "Obamium bar";
        public const string Chunkium = "Chunkium bar!";

        private static readonly Dictionary<string, int> idCache = new Dictionary<string, int>();
        private static readonly HashSet<string> warned = new HashSet<string>();

        public static bool FreeBuild
        {
            get { return Plugin.FreeBuildForTesting.Value || NetworkSync.HostFreeBuild; }
        }

        public static string ShortName(string item)
        {
            switch (item)
            {
                case Iron: return "Iron";
                case Gold: return "Gold";
                case Mithril: return "Mithril";
                case Adamantite: return "Adamantite";
                case Obamium: return "Obamium";
                case Chunkium: return "Chunkium";
                default: return item;
            }
        }

        public static int GetId(string name)
        {
            int id;
            if (idCache.TryGetValue(name, out id)) return id;
            if (ItemManager.Instance == null || ItemManager.Instance.allItems == null) return -1;
            id = -1;
            foreach (KeyValuePair<int, InventoryItem> kv in ItemManager.Instance.allItems)
            {
                if (kv.Value != null && kv.Value.name == name) { id = kv.Key; break; }
            }
            if (id < 0)
            {
                // tolerant fallback (case / punctuation differences between game versions)
                string norm = Normalize(name);
                foreach (KeyValuePair<int, InventoryItem> kv in ItemManager.Instance.allItems)
                {
                    if (kv.Value != null && Normalize(kv.Value.name) == norm) { id = kv.Key; break; }
                }
            }
            if (id >= 0) idCache[name] = id;
            else if (warned.Add(name)) Plugin.Log.LogWarning("Item not found in ItemManager: '" + name + "'");
            return id;
        }

        private static string Normalize(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        public static int Count(string name)
        {
            int id = GetId(name);
            if (id < 0 || InventoryUI.Instance == null || InventoryUI.Instance.cells == null) return 0;
            int n = 0;
            foreach (InventoryCell cell in InventoryUI.Instance.cells)
            {
                if (cell != null && cell.currentItem != null && cell.currentItem.id == id) n += cell.currentItem.amount;
            }
            return n;
        }

        public static bool CanAfford(List<Cost> costs)
        {
            if (FreeBuild) return true;
            foreach (Cost c in costs)
            {
                if (GetId(c.Item) < 0 || Count(c.Item) < c.Amount) return false;
            }
            return true;
        }

        /// <summary>Removes the items. Returns the list actually paid (empty when FreeBuild), or null if unaffordable.</summary>
        public static List<Cost> Pay(List<Cost> costs)
        {
            if (FreeBuild) return new List<Cost>();
            if (!CanAfford(costs)) return null;
            foreach (Cost c in costs)
            {
                int id = GetId(c.Item);
                int left = c.Amount;
                foreach (InventoryCell cell in InventoryUI.Instance.cells)
                {
                    if (left <= 0) break;
                    if (cell == null || cell.currentItem == null || cell.currentItem.id != id) continue;
                    int take = Mathf.Min(left, cell.currentItem.amount);
                    cell.currentItem.amount -= take;
                    left -= take;
                    if (cell.currentItem.amount <= 0) cell.RemoveItem();
                    else cell.UpdateCell();
                }
            }
            RefreshHotbar();
            return new List<Cost>(costs);
        }

        public static void Refund(List<Cost> costs)
        {
            if (costs == null || InventoryUI.Instance == null || ItemManager.Instance == null) return;
            foreach (Cost c in costs)
            {
                int id = GetId(c.Item);
                if (id < 0 || c.Amount <= 0) continue;
                try
                {
                    InventoryItem item = ScriptableObject.CreateInstance<InventoryItem>();
                    item.Copy(ItemManager.Instance.allItems[id], c.Amount);
                    int left = InventoryUI.Instance.AddItemToInventory(item);
                    if (left > 0)
                    {
                        InventoryItem rest = ScriptableObject.CreateInstance<InventoryItem>();
                        rest.Copy(ItemManager.Instance.allItems[id], left);
                        InventoryUI.Instance.DropItemIntoWorld(rest);
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("Refund failed for " + c.Item + ": " + e.Message);
                }
            }
            RefreshHotbar();
        }

        private static void RefreshHotbar()
        {
            try
            {
                if (Hotbar.Instance != null) Hotbar.Instance.UpdateHotbar();
            }
            catch { }
        }

        public static string Describe(List<Cost> costs, bool rich)
        {
            if (FreeBuild) return rich ? "<color=#7CFC00>FREE (testing)</color>" : "FREE";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < costs.Count; i++)
            {
                Cost c = costs[i];
                if (i > 0) sb.Append("  ");
                if (rich)
                {
                    int have = Count(c.Item);
                    bool ok = have >= c.Amount && GetId(c.Item) >= 0;
                    sb.Append(ok ? "<color=#9EE493>" : "<color=#FF7A7A>");
                    sb.Append(c.Amount).Append(' ').Append(ShortName(c.Item)).Append(" (").Append(have).Append(')');
                    sb.Append("</color>");
                }
                else
                {
                    sb.Append(c.Amount).Append(' ').Append(ShortName(c.Item));
                }
            }
            return sb.ToString();
        }

        public static void ClearCache()
        {
            idCache.Clear();
        }
    }
}
