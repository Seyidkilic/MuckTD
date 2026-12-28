using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace MuckTD
{
    /// <summary>
    /// What happened in the last wave: which towers did the work, who hurt the Core, what stood idle.
    /// The host counts while the wave runs and sends the result when it is cleared.
    /// </summary>
    public static class WaveReport
    {
        // the last finished wave, on every machine
        public static int Wave = -1, CoreLost, WorstDamage, Fallen, ByPlayers;
        public static string Worst = "";
        public static readonly Dictionary<int, int> ByTower = new Dictionary<int, int>();
        public static float ShownAt = -99f;

        // host: the running wave
        private static readonly Dictionary<int, int> now = new Dictionary<int, int>();
        private static readonly Dictionary<string, int> coreBy = new Dictionary<string, int>();
        private static int players, fallen;
        public static bool TowerHit;

        public static int Total
        {
            get { return ByPlayers + ByTower.Values.Sum(); }
        }

        public static void ResetState()
        {
            Wave = -1;
            ShownAt = -99f;
            ByTower.Clear();
            Begin();
        }

        public static void Begin()
        {
            now.Clear();
            coreBy.Clear();
            players = fallen = 0;
            // towers that stand from the start and never hit anything will show up with 0
            if (TowerManager.Instance != null)
                foreach (TowerEntity t in TowerManager.Instance.Towers.Values)
                    if (t != null && t.Type != TowerType.Amplifier) now[t.Id] = 0;
        }

        public static void Hit(TowerEntity source, int amount)
        {
            if (source == null || amount <= 0) return;
            int n;
            now.TryGetValue(source.Id, out n);
            now[source.Id] = n + amount;
        }

        public static void PlayerHit(int amount)
        {
            if (amount > 0) players += amount;
        }

        public static void CoreHit(string by, int amount)
        {
            int n;
            by = string.IsNullOrEmpty(by) ? "Abilities" : by;
            coreBy.TryGetValue(by, out n);
            coreBy[by] = n + amount;
        }

        public static void TowerDown()
        {
            fallen++;
        }

        /// <summary>Host: the wave is over.</summary>
        public static void Finish(int day)
        {
            KeyValuePair<string, int> worst = coreBy.OrderByDescending(c => c.Value).FirstOrDefault();
            Dictionary<int, int> standing = now.Where(n => TowerManager.Instance.Towers.ContainsKey(n.Key)).ToDictionary(n => n.Key, n => n.Value);
            Set(day + 1, coreBy.Values.Sum(), worst.Key ?? "", worst.Value, fallen, players, standing);
            NetworkSync.SendReport();
        }

        public static void Set(int wave, int coreLost, string worst, int worstDamage, int down, int byPlayers, Dictionary<int, int> towers)
        {
            Wave = wave;
            CoreLost = coreLost;
            Worst = worst;
            WorstDamage = worstDamage;
            Fallen = down;
            ByPlayers = byPlayers;
            ByTower.Clear();
            foreach (KeyValuePair<int, int> t in towers) ByTower[t.Key] = t.Value;
            ShownAt = Time.unscaledTime;
        }

        /// <summary>The report as lines of text, most useful first.</summary>
        public static List<string> Lines()
        {
            // the screen asks for this several times per frame
            if (lines != null && linesOf == ShownAt && Time.unscaledTime < linesUntil) return lines;
            linesOf = ShownAt;
            linesUntil = Time.unscaledTime + 0.5f;
            return lines = MakeLines();
        }

        private static List<string> lines;
        private static float linesOf, linesUntil;

        private static List<string> MakeLines()
        {
            List<string> l = new List<string>();
            float total = Mathf.Max(1, Total);
            Dictionary<int, TowerEntity> towers = TowerManager.Instance.Towers;
            List<KeyValuePair<int, int>> standing = ByTower.Where(t => towers.ContainsKey(t.Key) && towers[t.Key] != null).OrderByDescending(t => t.Value).ToList();
            int place = 1;
            foreach (KeyValuePair<int, int> t in standing.Where(t => t.Value > 0).Take(3))
                l.Add(place++ + ". " + towers[t.Key].Def.Name + " <color=#FFD27A>T" + towers[t.Key].Tier + "</color>   " + t.Value.ToString("N0") + "  <color=#9EE493>" + Mathf.RoundToInt(100f * t.Value / total) + "%</color>");
            if (ByPlayers > 0) l.Add("Players   " + ByPlayers.ToString("N0") + "  <color=#9EE493>" + Mathf.RoundToInt(100f * ByPlayers / total) + "%</color>");
            l.Add(CoreLost > 0 ? "Core lost <color=#FF9966>" + CoreLost.ToString("N0") + "</color>, most to " + Worst + " (" + Mathf.RoundToInt(100f * WorstDamage / CoreLost) + "%)" : "<color=#9EE493>The Core was not touched.</color>");
            int down = towers.Values.Count(t => t != null && t.Disabled);
            if (Fallen > 0 || down > 0) l.Add("Towers knocked out: " + Fallen + (down > 0 ? ", <color=#FF7A7A>" + down + " need repair</color>" : ""));
            List<string> idle = standing.Where(t => t.Value == 0).GroupBy(t => towers[t.Key].Def.Name).Select(g => g.Key + (g.Count() > 1 ? " x" + g.Count() : "")).ToList();
            if (idle.Count > 0) l.Add("<color=#FFB07A>Never hit anything: " + string.Join(", ", idle.Take(3).ToArray()) + (idle.Count > 3 ? "..." : "") + "</color>");
            return l;
        }
    }

    /// <summary>Host: every blow against a mob ends here; those not dealt by a tower belong to the players.</summary>
    [HarmonyPatch(typeof(Hitable), nameof(Hitable.Damage))]
    internal static class Patch_CountPlayerDamage
    {
        private static void Prefix(Hitable __instance, int newHp)
        {
            if (WaveReport.TowerHit || !TD.Active || !TD.IsHost || !(__instance is HitableMob) || WaveManager.Instance == null || !WaveManager.Instance.WaveActive) return;
            WaveReport.PlayerHit(__instance.hp - Mathf.Max(0, newHp));
        }
    }

    /// <summary>A mob that dies in the very frame it appears has not run its Start yet; the base game then trips over the missing reference.</summary>
    [HarmonyPatch(typeof(HitableMob), nameof(HitableMob.OnKill))]
    internal static class Patch_KilledAtBirth
    {
        private static void Prefix(HitableMob __instance)
        {
            if (__instance.mob == null) __instance.mob = __instance.GetComponent<Mob>();
        }
    }

    /// <summary>
    /// The base game looks up the sender and the object without checking them. While somebody is still loading one of them
    /// can be missing, which throws; such a hit is ignored instead.
    /// </summary>
    [HarmonyPatch(typeof(ServerHandle), nameof(ServerHandle.PlayerHitObject))]
    internal static class Patch_PlayerHitObject
    {
        private static readonly AccessTools.FieldRef<Packet, int> position = AccessTools.FieldRefAccess<Packet, int>("readPos");

        private static bool Prefix(int fromClient, Packet packet)
        {
            PlayerManager who;
            if (GameManager.players == null || !GameManager.players.TryGetValue(fromClient, out who) || who == null || ResourceManager.Instance == null) return false;
            int start = position(packet);
            packet.ReadInt();
            int id = packet.ReadInt();
            position(packet) = start;
            GameObject o;
            return ResourceManager.Instance.list.TryGetValue(id, out o) && o != null && o.GetComponent<Hitable>() != null;
        }
    }
}
