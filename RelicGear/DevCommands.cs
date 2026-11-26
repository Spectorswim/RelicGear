using System.Reflection;
using HarmonyLib;
using Jotunn.Entities;

namespace RelicGear
{
    // Testing helper, safe to delete together with its registration line in RelicGear.Awake.
    // "spawn <item> 1 <level>" does not give a level above 4, so this sets the quality directly.
    internal class SetQualityCommand : ConsoleCommand
    {
        public override string Name { get { return "setquality"; } }

        public override string Help
        {
            get { return "setquality <n>: set the quality of the item in the top-left inventory slot (testing only)"; }
        }

        public override bool IsCheat { get { return true; } }

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null) { global::Console.instance.Print("setquality: no player"); return; }

            int quality;
            if (args.Length < 1 || !int.TryParse(args[0], out quality) || quality < 1)
            {
                global::Console.instance.Print("usage: setquality <n>");
                return;
            }

            Inventory inventory = player.GetInventory();
            ItemDrop.ItemData item = inventory.GetItemAt(0, 0);
            if (item == null) { global::Console.instance.Print("setquality: top-left slot is empty"); return; }

            item.m_quality = quality;
            item.m_durability = item.GetMaxDurability();

            MethodInfo changed = AccessTools.Method(typeof(Inventory), "Changed");
            if (changed != null) changed.Invoke(inventory, null);

            global::Console.instance.Print("setquality: " + item.m_shared.m_name + " is now quality " + quality);
        }
    }
}
