using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>스태미나·사기·패주·복귀·승패 수치(globals.csv, 엑셀 4장).</summary>
    public sealed class MoraleSettings
    {
        // 스태미나
        public readonly float StamLowRatio;
        public readonly float StamLowSpeedMult;
        public readonly float StamZeroAtkSpeed;
        public readonly float StamZeroDefMult;
        public readonly float LowStamLoss;

        // 사기
        public readonly float MoraleCap;
        public readonly float ShakenRange;
        public readonly float ShakenMult;
        public readonly float LossPerPct;
        public readonly float FlankLossPerSec;
        public readonly float RearLossPerSec;
        public readonly float RoutAdjRadius;
        public readonly float RoutAdjLoss;
        public readonly float EnemyRoutRadius;
        public readonly float EnemyRoutGain;
        public readonly float ShockCap5s;

        // 패주·복귀
        public readonly float RoutSpeedMult;
        public readonly float RoutLastStand;
        public readonly float RoutRecoverMult;
        public readonly float RoutJitterDeg;
        public readonly float RallyMargin;
        public readonly float RallyHoldSec;
        public readonly float RallyEnemyDist;
        public readonly int RallyMaxCount;
        public readonly float RallyMaxMoralePen;

        // 승패
        public readonly float DefeatRatio;
        public readonly float DefeatHoldSec;

        public MoraleSettings(GlobalTable g, DataErrors e)
        {
            StamLowRatio = g.Read("stam_low_ratio", 0f, 1f, e);
            StamLowSpeedMult = g.Read("stam_low_speed_mult", 0f, 2f, e);
            StamZeroAtkSpeed = g.Read("stam_zero_atk_speed", 0.01f, 2f, e);
            StamZeroDefMult = g.Read("stam_zero_def_mult", 0f, 2f, e);
            LowStamLoss = g.Read("low_stam_loss", 0f, 100f, e);

            MoraleCap = g.Read("morale_cap", 1f, 1000f, e);
            ShakenRange = g.Read("shaken_range", 0f, 200f, e);
            ShakenMult = g.Read("shaken_atk_def_mult", 0f, 2f, e);
            LossPerPct = g.Read("loss_per_pct", 0f, 100f, e);
            FlankLossPerSec = g.Read("flank_loss_per_sec", 0f, 100f, e);
            RearLossPerSec = g.Read("rear_loss_per_sec", 0f, 100f, e);
            RoutAdjRadius = g.Read("rout_adj_radius", 0f, 1000f, e);
            RoutAdjLoss = g.Read("rout_adj_loss", 0f, 200f, e);
            EnemyRoutRadius = g.Read("enemy_rout_radius", 0f, 1000f, e);
            EnemyRoutGain = g.Read("enemy_rout_gain", 0f, 200f, e);
            ShockCap5s = g.Read("shock_cap_5s", 0f, 1000f, e);

            RoutSpeedMult = g.Read("rout_speed_mult", 0.1f, 5f, e);
            RoutLastStand = g.Read("rout_last_stand", 0f, 1f, e);
            RoutRecoverMult = g.Read("rout_recover_mult", 0f, 5f, e);
            RoutJitterDeg = g.Read("rout_jitter_deg", 0f, 90f, e);
            RallyMargin = g.Read("rally_margin", 0f, 200f, e);
            RallyHoldSec = g.Read("rally_hold_sec", 0f, 600f, e);
            RallyEnemyDist = g.Read("rally_enemy_dist", 0f, 1000f, e);
            RallyMaxCount = g.ReadInt("rally_max_count", 0, 10, e);
            RallyMaxMoralePen = g.Read("rally_max_morale_pen", 0f, 1f, e);

            DefeatRatio = g.Read("defeat_ratio", 0f, 1f, e);
            DefeatHoldSec = g.Read("defeat_hold_sec", 0f, 600f, e);
        }
    }
}
