using HarmonyLib;
using System.Reflection;
using System.Collections.Generic;

public class OcbPlantGrowInfo : IModApi
{

    // Entry class for A20 patching
    public void InitMod(Mod mod)
    {
        Log.Out("OCB Harmony Patch: " + GetType().ToString());
        Harmony harmony = new Harmony(GetType().ToString());
        harmony.PatchAll(Assembly.GetExecutingAssembly());
    }

    // Programmatically patch block.xml
    [HarmonyPatch(typeof(Block))]
    [HarmonyPatch("AssignIds")]
    public class Block_AssignIds
    {
        static void Postfix()
        {
            foreach (Block block in Block.list)
            {
                if (block is BlockPlant)
                {
                    // Patch display info for plants (show more data)
                    block.DisplayInfo = Block.EnumDisplayInfo.Custom;
                    block.Properties.Values["RemoteDescription"] = "true";
                }
            }
        }
    }

    [HarmonyPatch(typeof(Block))]
    [HarmonyPatch("GetCustomDescription")]
    public class Block_GetCustomDescription
    {

        static readonly FieldInfo FieldScheduledTicksDict = AccessTools
            .Field(typeof(WorldBlockTicker), "scheduledTicksDict");

        static readonly FieldInfo FieldLightLevelGrow = AccessTools
            .Field(typeof(BlockPlantGrowing), "lightLevelGrow");

        static readonly FieldInfo FieldLightLevelStay = AccessTools
            .Field(typeof(BlockPlant), "lightLevelStay");

        public static bool Prefix(
            Vector3i _blockPos,
            BlockValue _bv,
            ref string __result)
        {
            if (_bv.Block is BlockPlantGrowing plant)
            {
                __result = _bv.Block.GetLocalizedBlockName();
                if (GameManager.Instance.World is WorldBase world)
                {
                    // This returns null on dedicated clients
                    if (world.GetWBT() is WorldBlockTicker ticker)
                    {
                        if (FieldScheduledTicksDict.GetValue(ticker) is
                            Dictionary<int, WorldBlockTickerEntry> scheduled)
                        {
                            var hash = WorldBlockTickerEntry.ToHashCode(_blockPos, _bv.type);
                            if (scheduled.TryGetValue(hash, out WorldBlockTickerEntry entry))
                            {
                                // Get an estimation how much progress until next tick
                                ulong rest = entry.scheduledTime - GameTimer.Instance.ticks;
                                __result += string.Format("\n" +
                                    Localization.Get("plantProgress"),
                                    plant.GetTickRate() == 0 ? 0 :
                                        100 - 100 * rest / plant.GetTickRate(),
                                    rest, plant.GetTickRate());
                                // Check light levels to indicate if plant can grow or not
                                if (world.ChunkCache != null)
                                {
                                    byte lightSun = world.ChunkCache.GetLight(
                                        _blockPos + Vector3i.up, Chunk.LIGHT_TYPE.SUN);
                                    string localization = "plantWithering";
                                    int levelStay = (int)FieldLightLevelStay.GetValue(plant);
                                    int levelGrow = (int)FieldLightLevelGrow.GetValue(plant);
                                    if (lightSun >= levelGrow) localization = "plantGrowing";
                                    else if (lightSun >= levelStay) localization = "plantStaying";
                                    __result += string.Format("\n" +
                                        Localization.Get(localization),
                                        lightSun, levelStay, levelGrow);
                                }
                            }
                        }
                    }
                }
                return false;
            }
            return true;
        }
    }

}
