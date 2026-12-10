using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>이동·정돈·분리 수치(globals.csv). 시작할 때 한 번 복사해 두고 틱에서는 이것만 읽는다.</summary>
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
        public readonly float SettleRowWeight;
        public readonly float LagCatchupDist;
        public readonly float CatchupSpeedMax;
        public readonly float LeadSlowDist;
        public readonly int DeployDefaultRows;
        public readonly float SeparationPad;
        public readonly float SeparationMaxStep;
        public readonly float AttackFollowUpdate;
        public readonly float MarchLagHold;

        public MoveSettings(GlobalTable g, DataErrors e)
        {
            TurnTimeMin = g.Read("turn_time_min", 0.05f, 10f, e);
            TurnTimeMax = g.Read("turn_time_max", 0.05f, 10f, e);
            ArriveTolMin = g.Read("arrive_tol_min", 0.01f, 5f, e);
            ArriveTolMax = g.Read("arrive_tol_max", 0.01f, 5f, e);
            MovingSlotError = g.Read("moving_slot_error", 0f, 5f, e);
            SettleError = g.Read("settle_error", 0f, 5f, e);
            SettleDelayMin = g.Read("settle_delay_min", 0f, 30f, e);
            SettleDelayMax = g.Read("settle_delay_max", 0f, 30f, e);
            SettleRowWeight = g.Read("settle_row_weight", 0f, 1f, e);
            LagCatchupDist = g.Read("lag_catchup_dist", 0.1f, 100f, e);
            CatchupSpeedMax = g.Read("catchup_speed_max", 0f, 1f, e);
            LeadSlowDist = g.Read("lead_slow_dist", 0.1f, 100f, e);
            DeployDefaultRows = g.ReadInt("deploy_default_rows", 1, 100, e);
            SeparationPad = g.Read("separation_pad", 0f, 2f, e);
            SeparationMaxStep = g.Read("separation_max_step", 0f, 5f, e);
            AttackFollowUpdate = g.Read("attack_follow_update_m", 0.1f, 100f, e);
            MarchLagHold = g.Read("march_lag_hold_m", 0.1f, 50f, e);
        }
    }
}
