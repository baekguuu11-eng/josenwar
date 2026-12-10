using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>이동·정돈에 쓰는 전역 수치(globals.csv). 시작할 때 한 번 복사해 두고 틱에서는 이것만 읽는다.</summary>
    public sealed class MoveSettings
    {
        public readonly float TurnTimeMin;
        public readonly float TurnTimeMax;
        public readonly float ArriveTolMin;
        public readonly float ArriveTolMax;
        public readonly float MovingSlotError;
        public readonly float SettleError;
        public readonly float SettleDelayMin;
        public readonly float SettleDelayMax;
        public readonly float LagCatchupDist;
        public readonly float CatchupSpeedMax;
        public readonly float LeadSlowDist;
        public readonly int DeployDefaultRows;

        public MoveSettings(GlobalTable g)
        {
            TurnTimeMin = g.Get("turn_time_min");
            TurnTimeMax = g.Get("turn_time_max");
            ArriveTolMin = g.Get("arrive_tol_min");
            ArriveTolMax = g.Get("arrive_tol_max");
            MovingSlotError = g.Get("moving_slot_error");
            SettleError = g.Get("settle_error");
            SettleDelayMin = g.Get("settle_delay_min");
            SettleDelayMax = g.Get("settle_delay_max");
            LagCatchupDist = g.Get("lag_catchup_dist");
            CatchupSpeedMax = g.Get("catchup_speed_max");
            LeadSlowDist = g.Get("lead_slow_dist");
            DeployDefaultRows = g.GetInt("deploy_default_rows");
        }
    }
}
