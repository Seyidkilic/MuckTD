using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MuckTD
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.mucktd.towerdefense";
        public const string Name = "MuckTD";
        public const string Version = "1.3.1";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        internal static GameObject Root;
        internal static readonly List<string> FailedPatches = new List<string>();

        // General
        internal static ConfigEntry<bool> EnableTowerDefense;
        internal static ConfigEntry<bool> FreeBuildForTesting;
        internal static ConfigEntry<bool> TeleportToCoreOnStart;
        internal static ConfigEntry<bool> TowerKillsDropLoot;
        // Keys
        internal static ConfigEntry<KeyCode> KeyTogglePanel;
        internal static ConfigEntry<KeyCode> KeyPlaceCore;
        internal static ConfigEntry<KeyCode> KeySkipWave;
        // Core
        internal static ConfigEntry<int> CoreBaseHp;
        internal static ConfigEntry<int> CoreHpPerDay;
        internal static ConfigEntry<float> AuraRadius;
        internal static ConfigEntry<float> AuraRegenPerSecond;
        internal static ConfigEntry<float> AuraDamageMultiplier;
        internal static ConfigEntry<float> ExtraPrepSeconds;
        // Respawn
        internal static ConfigEntry<bool> EnableCoreRespawn;
        internal static ConfigEntry<float> RespawnSeconds;
        internal static ConfigEntry<bool> KeepInventory;
        // Waves
        internal static ConfigEntry<bool> NewCreatures;
        // Looks
        internal static ConfigEntry<bool> ShowEnemyPaths;
        internal static ConfigEntry<float> EffectDensity;
        internal static ConfigEntry<float> CreatureVolume;
        internal static ConfigEntry<bool> CreatureShadows;
        internal static ConfigEntry<float> WaveSizeMultiplier;
        internal static ConfigEntry<int> MaxAliveWaveMobs;
        internal static ConfigEntry<float> SpawnRadius;
        internal static ConfigEntry<float> MobStructureDamageMultiplier;
        internal static ConfigEntry<float> PlayerAggroRange;
        internal static ConfigEntry<float> TowerAggroRange;
        // Towers
        internal static ConfigEntry<float> TowerDamageMultiplier;
        internal static ConfigEntry<float> TowerHpMultiplier;
        internal static ConfigEntry<int> MaxTowers;

        private void Awake()
        {
            Log = Logger;
            ItemManagerRepair.Init();
            BindConfig();

            Harmony = new Harmony(Guid);
            PatchSafely();

            Models.Load();

            Root = new GameObject("MuckTD_Root");
            DontDestroyOnLoad(Root);
            Root.hideFlags = HideFlags.HideAndDontSave;
            Root.AddComponent<TDSession>();
            Root.AddComponent<CoreManager>();
            Root.AddComponent<WaveManager>();
            Root.AddComponent<TowerManager>();
            Root.AddComponent<UIManager>();
            Root.AddComponent<RespawnManager>();

            Log.LogInfo(Name + " " + Version + " loaded" + (FailedPatches.Count > 0 ? " (failed patches: " + string.Join(", ", FailedPatches.ToArray()) + ")" : ""));
        }

        /// <summary>Patch each [HarmonyPatch] class individually so one broken hook never takes down the rest.</summary>
        private static void PatchSafely()
        {
            foreach (Type t in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
            {
                if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try
                {
                    Harmony.CreateClassProcessor(t).Patch();
                }
                catch (Exception e)
                {
                    FailedPatches.Add(t.Name);
                    Log.LogError("Patch failed: " + t.Name + " -> " + e.Message);
                }
            }
        }

        private void BindConfig()
        {
            EnableTowerDefense = Config.Bind("General", "EnableTowerDefense", true, "Master switch. TD mode only runs in Survival games.");
            FreeBuildForTesting = Config.Bind("General", "FreeBuildForTesting", false, "Bypass all material costs (building, upgrading, repairing). When the HOST enables it, it applies to everyone.");
            TeleportToCoreOnStart = Config.Bind("General", "TeleportToCoreOnStart", true, "Teleport each player next to the Ancient Core once it is first placed.");
            TowerKillsDropLoot = Config.Bind("General", "TowerKillsDropLoot", true, "Mobs killed by towers drop their normal loot.");

            KeyTogglePanel = Config.Bind("Keys", "TogglePanel", KeyCode.T, "Open/close the tower build/upgrade panel.");
            KeyPlaceCore = Config.Bind("Keys", "PlaceCore", KeyCode.F6, "HOST: place/reset the Ancient Core at your position.");
            KeySkipWave = Config.Bind("Keys", "SkipWave", KeyCode.F7, "HOST: call the next wave early (only when no wave is running).");

            CoreBaseHp = Config.Bind("Core", "CoreBaseHp", 2500, "Core max HP on day 0 (single player).");
            CoreHpPerDay = Config.Bind("Core", "CoreHpPerDay", 250, "Linear Core max HP growth per day. Mob damage grows ~polynomially, so the Core becomes fragile late.");
            AuraRadius = Config.Bind("Core", "AuraRadius", 22f, "Radius of the Core buff aura (meters).");
            AuraRegenPerSecond = Config.Bind("Core", "AuraRegenPerSecond", 4f, "Player HP regenerated per second inside the aura (+1% max HP/s on top).");
            AuraDamageMultiplier = Config.Bind("Core", "AuraDamageMultiplier", 1.25f, "Player damage multiplier inside the aura.");
            ExtraPrepSeconds = Config.Bind("Core", "ExtraPrepSeconds", 45f, "After the Emergency Break, the day clock is frozen this many seconds on top of a full day of prep.");

            EnableCoreRespawn = Config.Bind("Respawn", "EnableCoreRespawn", true, "While the Ancient Core stands, dead players respawn next to it and all-players-dead does NOT end the game. Game Over only comes from the Core being destroyed after its Emergency Break.");
            RespawnSeconds = Config.Bind("Respawn", "RespawnSeconds", 5f, "Seconds of death camera before respawning at the Core (minimum 1).");
            KeepInventory = Config.Bind("Respawn", "KeepInventory", true, "Players who respawn at the Core keep their items and armor. The HOST's setting applies to everyone. false = items drop where they died, as in the base game.");

            NewCreatures = Config.Bind("Waves", "NewCreatures", true, "HOST: MuckTD's own creatures and milestone bosses join the waves. false = only the base game's mobs.");
            ShowEnemyPaths = Config.Bind("Looks", "ShowEnemyPaths", true, "By day, arrows around the Core show where the next wave will come from.");
            EffectDensity = Config.Bind("Looks", "EffectDensity", 1f, "Amount of particles, 0 to 2. Lowered automatically while the game runs below 50 FPS.");
            CreatureVolume = Config.Bind("Looks", "CreatureVolume", 0.7f, "Loudness of MuckTD's own creature sounds, 0 to 1 (on top of the game's volume setting).");
            CreatureShadows = Config.Bind("Looks", "CreatureShadows", true, "Small creatures near you cast shadows. Bosses always do.");
            WaveSizeMultiplier = Config.Bind("Waves", "WaveSizeMultiplier", 1f, "Global multiplier on wave mob counts.");
            MaxAliveWaveMobs = Config.Bind("Waves", "MaxAliveWaveMobs", 70, "Cap of simultaneously alive wave mobs (performance). Extra mobs queue up.");
            SpawnRadius = Config.Bind("Waves", "SpawnRadius", 85f, "Distance from the Core where wave lanes spawn.");
            MobStructureDamageMultiplier = Config.Bind("Waves", "MobStructureDamageMultiplier", 1f, "Multiplier on mob damage dealt to the Core and towers.");
            PlayerAggroRange = Config.Bind("Waves", "PlayerAggroRange", 12f, "Wave mobs divert to players within this range.");
            TowerAggroRange = Config.Bind("Waves", "TowerAggroRange", 7f, "Wave mobs attack towers within this range of them on the way to the Core.");

            TowerDamageMultiplier = Config.Bind("Towers", "TowerDamageMultiplier", 1f, "Global tower damage multiplier.");
            TowerHpMultiplier = Config.Bind("Towers", "TowerHpMultiplier", 1f, "Global tower HP multiplier.");
            MaxTowers = Config.Bind("Towers", "MaxTowers", 60, "Maximum number of towers per game.");
        }

        private void OnDestroy()
        {
            // Root is DontDestroyOnLoad; BepInEx may destroy the plugin object in some setups — keep patches alive.
        }
    }

    /// <summary>Shared runtime state queries.</summary>
    internal static class TD
    {
        public static bool IsHost
        {
            get { return LocalClient.serverOwner; }
        }

        public static int MyId
        {
            get { return LocalClient.instance != null ? LocalClient.instance.myId : 0; }
        }

        public static bool InGame
        {
            get { return GameManager.instance != null && GameManager.state != GameManager.GameState.Loading; }
        }

        public static bool Playing
        {
            get { return GameManager.instance != null && GameManager.state == GameManager.GameState.Playing; }
        }

        public static bool Active
        {
            get
            {
                return Plugin.EnableTowerDefense.Value && GameManager.instance != null && GameManager.gameSettings != null
                       && GameManager.gameSettings.gameMode == GameSettings.GameMode.Survival;
            }
        }

        public static int Day
        {
            get { return GameManager.instance != null ? Mathf.Max(0, GameManager.instance.currentDay) : 0; }
        }

        public static bool LocalPlayerAlive
        {
            get
            {
                return PlayerMovement.Instance != null && PlayerStatus.Instance != null && !PlayerStatus.Instance.IsPlayerDead();
            }
        }

        public static int PlayerCount
        {
            get
            {
                if (GameManager.instance == null) return 1;
                try { return Mathf.Max(1, GameManager.instance.GetPlayersInLobby()); }
                catch { return 1; }
            }
        }

        public static Vector3 XZ(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        public static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Session lifecycle: reset on scene change, ensure packet handlers, periodic host state broadcast.</summary>
    internal class TDSession : MonoBehaviour
    {
        private int lastGameManagerId;
        private float stateTimer;
        private float dirtyTimer;

        private void Awake()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
        }

        private void OnSceneChanged(Scene a, Scene b)
        {
            ResetAll("scene change -> " + b.name);
        }

        internal static void ResetAll(string why)
        {
            try
            {
                if (CoreManager.Instance != null) CoreManager.Instance.ResetState();
                if (WaveManager.Instance != null) WaveManager.Instance.ResetState();
                if (TowerManager.Instance != null) TowerManager.Instance.ResetState();
                if (UIManager.Instance != null) UIManager.Instance.ResetState();
                if (RespawnManager.Instance != null) RespawnManager.Instance.ResetState();
                NetworkSync.ResetState();
                Items.ClearCache();
                Creatures.ResetState();
                Fx.ClearCaches();
                Plugin.Log.LogInfo("Session reset (" + why + ")");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("ResetAll: " + e);
            }
        }

        private void Update()
        {
            try
            {
                NetworkSync.EnsureHandlers();

                int gmId = GameManager.instance != null ? GameManager.instance.GetInstanceID() : 0;
                if (gmId != lastGameManagerId)
                {
                    if (lastGameManagerId != 0) ResetAll("new GameManager");
                    lastGameManagerId = gmId;
                }

                if (!TD.Active || !TD.InGame || !TD.IsHost) return;
                stateTimer -= Time.unscaledDeltaTime;
                dirtyTimer -= Time.unscaledDeltaTime;
                if (stateTimer <= 0f)
                {
                    stateTimer = 0.5f;
                    NetworkSync.BroadcastState();
                }
                else if (dirtyTimer <= 0f)
                {
                    dirtyTimer = 0.15f;
                    NetworkSync.FlushDirty();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("TDSession.Update: " + e);
            }
        }
    }
}
