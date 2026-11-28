using System.Threading;
using Verse;

namespace RimWorldMcp
{
    // GameComponent 由游戏在载入存档时自动创建。它作为主线程泵的兜底：
    // 即使 Harmony 补丁没挂上，殖民地内仍能处理队列。
    public sealed class McpGameComponent : GameComponent
    {
        private static int logged;

        public McpGameComponent()
        {
        }

        public McpGameComponent(Game game)
        {
        }

        public override void ExposeData()
        {
        }

        public override void FinalizeInit()
        {
            Log.Message("[RimWorldMCP] GameComponent ready");
            McpServer.Pump();
        }

        public override void GameComponentTick()
        {
            if (Interlocked.Exchange(ref logged, 1) == 0)
            {
                Log.Message("[RimWorldMCP] GameComponent tick pump active");
            }
            McpServer.Pump();
        }
    }
}
