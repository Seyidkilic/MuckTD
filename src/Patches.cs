using System;
using HarmonyLib;
using UnityEngine;

namespace MuckTD
{
    // One class per hook: Plugin.PatchSafely() patches each independently, so a single
    // incompatible hook is logged and skipped instead of disabling the whole mod.

    [HarmonyPatch(typeof(Server), nameof(Server.InitializeServerPackets))]
    internal static class Patch_ServerPackets
    {
        private static void Postfix()
        {
            NetworkSync.RegisterServer();
        }
    }

    [HarmonyPatch(typeof(LocalClient), nameof(LocalClient.InitializeClientData))]
    internal static class Patch_ClientPackets
    {
        private static void Postfix()
        {
            NetworkSync.RegisterClient();
        }
    }

    /// <summary>Replace vanilla night spawning (incl. boss nights) with TD waves. GameLoop only runs on the host.</summary>
    [HarmonyPatch(typeof(GameLoop), "StartNight")]
    internal static class Patch_StartNight
    {
        private static bool Prefix(GameLoop __instance)
        {
            if (!TD.Active || !LocalClient.serverOwner || WaveManager.Instance == null) return true;
            try
            {
                WaveManager.Instance.OnNightStarted(__instance.currentDay);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("OnNightStarted: " + e);
            }
            return false;
        }
    }

    /// <summary>Wave mobs path to players nearby, towers in their way, otherwise the Core.</summary>
    [HarmonyPatch(typeof(MobServerEnemy), "FindNextPosition")]
    internal static class Patch_FindNextPosition
    {
        private static bool Prefix(MobServerEnemy __instance, ref Vector3 __result)
        {
            if (!TD.Active || !LocalClient.serverOwner) return true;
            TDMob td = __instance.GetComponent<TDMob>();
            if (td == null || !td.IsWaveMob || td.mob == null) return true;
            if (CoreManager.Instance == null || !CoreManager.Instance.Exists) return true;
            try
            {
                __result = td.ServerFindNextPosition(__instance);
            }
            catch (Exception e)
            {
                // ServerFindNextPosition schedules the next repath first, so never fall back to vanilla here
                Plugin.Log.LogError("TD FindNextPosition: " + e.Message);
                __result = Vector3.zero;
            }
            return false;
        }
    }

    /// <summary>Frozen mobs don't attack.</summary>
    [HarmonyPatch(typeof(MobServerEnemy), "Behaviour")]
    internal static class Patch_EnemyBehaviour
    {
        private static bool Prefix(MobServerEnemy __instance)
        {
            TDMob td = __instance.GetComponent<TDMob>();
            return td == null || !td.Frozen;
        }
    }

    /// <summary>
    /// Vanilla Mob.SetTarget indexes GameManager.players[targetId]; the server sends -1 when a mob
    /// targets a structure (also vanilla's own build-targeting), which throws on clients. Ignore ids
    /// that aren't players; the structure target arrives via NetworkSync.
    /// </summary>
    [HarmonyPatch(typeof(Mob), nameof(Mob.SetTarget))]
    internal static class Patch_MobSetTarget
    {
        private static bool Prefix(int targetId)
        {
            return GameManager.players != null && GameManager.players.ContainsKey(targetId) && GameManager.players[targetId] != null;
        }
    }

    /// <summary>Host: when a wave mob swings at a structure, apply deterministic structure damage.</summary>
    [HarmonyPatch(typeof(Mob), nameof(Mob.Attack))]
    internal static class Patch_MobAttack
    {
        private static void Postfix(Mob __instance, int attackAnimationIndex)
        {
            if (!LocalClient.serverOwner || !TD.Active) return;
            TDMob td = __instance.GetComponent<TDMob>();
            if (td == null) return;
            try
            {
                td.OnServerAttack(attackAnimationIndex);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("TD Attack hook: " + e.Message);
            }
        }
    }

    /// <summary>Core aura: damage multiplier for the local player's hits (melee, bow, everything goes through here).</summary>
    [HarmonyPatch(typeof(ClientSend), nameof(ClientSend.PlayerDamageMob))]
    internal static class Patch_PlayerDamageMob
    {
        private static void Prefix(ref int damage)
        {
            if (!TD.Active || CoreManager.Instance == null || !CoreManager.Instance.LocalInAura) return;
            damage = Mathf.RoundToInt(damage * Plugin.AuraDamageMultiplier.Value);
        }
    }

    /// <summary>Block attack/use input while the tower panel or placement mode is active.</summary>
    [HarmonyPatch(typeof(OtherInput), nameof(OtherInput.IsAnyMenuOpen))]
    internal static class Patch_IsAnyMenuOpen
    {
        private static void Postfix(ref bool __result)
        {
            if (UIManager.CapturesInput) __result = true;
        }
    }

    /// <summary>Extra prep time after the Emergency Break freezes the day clock (host and clients).</summary>
    [HarmonyPatch(typeof(DayCycle), "Update")]
    internal static class Patch_DayCycleUpdate
    {
        private static bool Prefix()
        {
            return !(TD.Active && WaveManager.Instance != null && WaveManager.Instance.ClockPaused);
        }
    }

    /// <summary>
    /// Host: vanilla ServerHandle.PlayerDied calls this after every death and ends the game when nobody is alive.
    /// While the Ancient Core stands, dead players respawn at it instead, so all-dead is not a loss.
    /// The real Game Over comes from CoreManager.TriggerGameOver (Core destroyed after the Emergency Break).
    /// </summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckIfGameOver))]
    internal static class Patch_CheckIfGameOver
    {
        private static bool Prefix()
        {
            return !RespawnManager.CoreRespawnAvailable;
        }
    }

    /// <summary>
    /// Keep items and armor when the death leads to a Core respawn. Vanilla drops every cell inside PlayerDied, so the
    /// cells are emptied before it runs and filled again afterwards.
    /// </summary>
    [HarmonyPatch(typeof(PlayerStatus), "PlayerDied")]
    internal static class Patch_KeepInventory
    {
        internal class Saved
        {
            public InventoryItem[] Cells;
            public InventoryItem Mouse;
            public int[] Armor;
        }

        private static bool Enabled
        {
            get { return RespawnManager.CoreRespawnAvailable && (TD.IsHost ? Plugin.KeepInventory.Value : NetworkSync.HostKeepInventory); }
        }

        private static void Prefix(PlayerStatus __instance, out Saved __state)
        {
            __state = null;
            InventoryUI ui = InventoryUI.Instance;
            if (!Enabled || ui == null || ui.allCells == null) return;
            Saved s = new Saved { Cells = new InventoryItem[ui.allCells.Length], Mouse = ui.currentMouseItem, Armor = new int[__instance.armor.Length] };
            for (int i = 0; i < s.Armor.Length; i++) s.Armor[i] = __instance.armor[i] != null ? __instance.armor[i].id : -1;
            for (int i = 0; i < s.Cells.Length; i++)
            {
                if (ui.allCells[i] == null) continue;
                s.Cells[i] = ui.allCells[i].currentItem;
                ui.allCells[i].currentItem = null;
            }
            ui.currentMouseItem = null;
            __state = s;
        }

        // a finalizer also runs when the original throws, so items can never be lost
        private static void Finalizer(PlayerStatus __instance, Saved __state)
        {
            if (__state == null) return;
            InventoryUI ui = InventoryUI.Instance;
            for (int i = 0; i < __state.Cells.Length; i++)
            {
                if (ui.allCells[i] == null) continue;
                ui.allCells[i].currentItem = __state.Cells[i];
                ui.allCells[i].UpdateCell();
            }
            try
            {
                for (int i = 0; i < __state.Armor.Length; i++) if (__state.Armor[i] >= 0) __instance.UpdateArmor(i, __state.Armor[i]);
                if (__state.Mouse != null)
                {
                    int left = ui.AddItemToInventory(__state.Mouse);
                    if (left > 0) ClientSend.DropItem(__state.Mouse.id, left);
                }
                if (Hotbar.Instance != null) Hotbar.Instance.UpdateHotbar();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Keep inventory: " + e.Message);
            }
        }
    }

    /// <summary>Local death camera: pull back and up over the corpse instead of vanilla death/spectate camera.</summary>
    [HarmonyPatch(typeof(MoveCamera), "LateUpdate")]
    internal static class Patch_MoveCameraLateUpdate
    {
        private static bool Prefix(MoveCamera __instance)
        {
            RespawnManager rm = RespawnManager.Instance;
            if (rm == null || !rm.CameraOverride) return true;
            try
            {
                rm.DriveCamera(__instance);
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Death camera: " + e.Message);
                return true;
            }
        }
    }

    /// <summary>Clients: apply a wave tag that arrived before its mob.</summary>
    [HarmonyPatch(typeof(MobSpawner), nameof(MobSpawner.SpawnMob))]
    internal static class Patch_SpawnMob
    {
        private static void Postfix(int mobId)
        {
            if (LocalClient.serverOwner) return;
            try
            {
                NetworkSync.ApplyPendingTag(mobId);
            }
            catch { }
        }
    }
}
