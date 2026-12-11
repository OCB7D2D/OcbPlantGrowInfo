using HarmonyLib;
using System.Reflection;

public class OcbPlantGrowInfo : IModApi
{

    // Mod entry point
    public void InitMod(Mod mod)
    {
        Log.Out("[OcbPlantGrowInfo] OCB Harmony Patch: " + GetType().ToString());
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
                        var hash = WorldBlockTickerEntry.ToHashCode(_blockPos, _bv.type);
                        WorldBlockTickerEntry entry = null;
                        lock (ticker.lockObject)
                        {
                            ticker.scheduledTicksDict.TryGetValue(hash, out entry);
                        }
                        if (entry != null)
                        {
                            // Get an estimation how much progress until next tick
                            ulong now = GameTimer.Instance.ticks;
                            ulong rest = entry.scheduledTime > now
                                ? entry.scheduledTime - now : 0;
                            ulong tickRate = plant.GetTickRate();
                            double progress = tickRate == 0 || rest >= tickRate
                                ? 0 : 100.0 * (double)(tickRate - rest) / tickRate;
                            progress = System.Math.Min(100.0,
                                System.Math.Max(0.0, progress));
                            __result += string.Format("\n" +
                                Localization.Get("plantProgress"),
                                progress, rest, tickRate);
                            // Check light levels to indicate if plant can grow or not
                            if (world.ChunkCache != null)
                            {
                                byte lightSun = world.ChunkCache.GetLight(
                                    _blockPos + Vector3i.up, Chunk.LIGHT_TYPE.SUN);
                                string localization = "plantWithering";
                                int levelStay = plant.lightLevelStay;
                                int levelGrow = plant.lightLevelGrow;
                                if (lightSun >= levelGrow) localization = "plantGrowing";
                                else if (lightSun >= levelStay) localization = "plantStaying";
                                __result += string.Format("\n" +
                                    Localization.Get(localization),
                                    lightSun, levelStay, levelGrow);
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
