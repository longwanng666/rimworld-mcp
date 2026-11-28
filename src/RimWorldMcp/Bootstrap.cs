using System;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Verse;

namespace RimWorldMcp
{
    [StaticConstructorOnStartup]
    public static class Bootstrap
    {
        static Bootstrap()
        {
            try
            {
                var harmony = new Harmony("local.rimworld.mcp");
                harmony.PatchAll(Assembly.GetExecutingAssembly());
                Log.Message("[RimWorldMCP] Harmony patches applied");
                McpServer.Start();
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] bootstrap failed: " + ex);
            }
        }
    }

    [HarmonyPatch(typeof(Root), "Update")]
    internal static class Patch_Root_Update
    {
        private static int logged;

        public static void Postfix()
        {
            try
            {
                if (Interlocked.Exchange(ref logged, 1) == 0)
                {
                    Log.Message("[RimWorldMCP] Root.Update pump active");
                }
                McpServer.Pump();
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] Root.Update postfix failed: " + ex);
            }
        }
    }

    [HarmonyPatch(typeof(Root_Play), "Update")]
    internal static class Patch_RootPlay_Update
    {
        private static int logged;

        public static void Postfix()
        {
            try
            {
                if (Interlocked.Exchange(ref logged, 1) == 0)
                {
                    Log.Message("[RimWorldMCP] Root_Play.Update pump active");
                }
                McpServer.Pump();
            }
            catch (Exception ex)
            {
                Log.Error("[RimWorldMCP] Root_Play.Update postfix failed: " + ex);
            }
        }
    }
}
