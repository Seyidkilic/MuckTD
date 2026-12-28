using System.Reflection;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace MuckTD
{
    /// <summary>
    /// After the first match the game's item list points to an object the game itself has destroyed: the menu scene brings a
    /// second copy that registers itself and is removed at once. The game goes on using its tables, but every check whether
    /// the item list exists fails from then on. The surviving object takes over the fresh tables here.
    /// </summary>
    internal static class ItemManagerRepair
    {
        internal static void Init()
        {
            SceneManager.sceneLoaded += (scene, mode) => Repair();
        }

        private static void Repair()
        {
            try
            {
                ItemManager fresh = ItemManager.Instance;
                if (NetworkController.Instance == null || ReferenceEquals(fresh, null)) return;
                ItemManager living = NetworkController.Instance.GetComponent<ItemManager>();
                if (living == null || ReferenceEquals(living, fresh)) return;
                foreach (FieldInfo field in AccessTools.GetDeclaredFields(typeof(ItemManager)))
                    if (!field.IsStatic) field.SetValue(living, field.GetValue(fresh));
                ItemManager.Instance = living;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("Item list repair failed: " + e.Message);
            }
        }
    }
}
