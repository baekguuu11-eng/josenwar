using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>시뮬레이션 기본 수치(globals.csv): 틱, 최대 인원, 프로토타입 맵, 시작 거리, 탐색 격자.</summary>
    public sealed class SimSettings
    {
        public readonly float TickHz;
        public readonly float TickHzMin;
        public readonly int TicksPerFrameMax;
        public readonly int MaxSoldiers;
        public readonly float MapWidth;
        public readonly float MapHeight;
        public readonly float StartDistance;
        public readonly float GridCell;

        public SimSettings(GlobalTable g, DataErrors e)
        {
            TickHz = g.Read("sim_tick_hz", 15f, 60f, e);          // 틱 15Hz 미만 금지(CLAUDE.md)
            TickHzMin = g.Read("tick_hz_min", 15f, 60f, e);
            g.CheckOrder("tick_hz_min", TickHzMin, "sim_tick_hz", TickHz, e);
            TicksPerFrameMax = g.ReadInt("ticks_per_frame_max", 1, 16, e);
            MaxSoldiers = g.ReadInt("max_soldiers_total", 1, 100000, e);
            MapWidth = g.Read("proto_map_width", 10f, 5000f, e);
            MapHeight = g.Read("proto_map_height", 10f, 5000f, e);
            StartDistance = g.Read("proto_start_dist", 0f, 5000f, e);
            GridCell = g.Read("grid_cell_soldier", 0.5f, 20f, e);
        }
    }
}
