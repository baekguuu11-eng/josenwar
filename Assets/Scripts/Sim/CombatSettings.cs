using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>근접 교전 수치(globals.csv, 엑셀 1장·v5 시뮬 검증 반영).</summary>
    public sealed class CombatSettings
    {
        public readonly float DamageK;
        public readonly float MinDamage;
        public readonly float GlobalDamageScale;
        public readonly float FrontAngleDeg;
        public readonly float FacingHoldSec;
        public readonly float SideDefMult;
        public readonly float RearDefMult;
        public readonly int MaxAttackers;
        public readonly float ThinkInterval;
        public readonly float SearchRange;
        public readonly float EngageDistRatio;
        public readonly float EngageMinExtra;
        public readonly float TargetHoldSec;
        public readonly float SlotLeave;
        public readonly float LongSpearRange;
        public readonly float RearRankDamage;
        public readonly float AttackIntervalVarPct;
        public readonly float FirstStrikeDelay;
        public readonly int RanksLong;
        public readonly int RanksDefault;
        public readonly float TargetFrontWeight;
        public readonly float TargetMutualWeight;
        public readonly float FlankDetourMax;

        public CombatSettings(GlobalTable g, DataErrors e)
        {
            DamageK = g.Read("damage_k", 1f, 100000f, e);
            MinDamage = g.Read("min_damage", 0f, 1000f, e);
            GlobalDamageScale = g.Read("global_damage_scale", 0.01f, 10f, e);
            FrontAngleDeg = g.Read("front_angle", 0f, 180f, e);
            FacingHoldSec = g.Read("facing_hold_sec", 0f, 10f, e);
            SideDefMult = g.Read("side_def_mult", 0f, 2f, e);
            RearDefMult = g.Read("rear_def_mult", 0f, 2f, e);
            MaxAttackers = g.ReadInt("max_attackers", 1, 20, e);
            ThinkInterval = g.Read("ai_think_interval", 0.05f, 5f, e);
            SearchRange = g.Read("engage_search_range", 1f, 100f, e);
            EngageDistRatio = g.Read("engage_dist_ratio", 0.1f, 1f, e);
            EngageMinExtra = g.Read("engage_min_extra", 0f, 5f, e);
            TargetHoldSec = g.Read("target_hold_sec", 0f, 30f, e);
            SlotLeave = g.Read("slot_leave_m", 0f, 50f, e);
            LongSpearRange = g.Read("long_spear_range", 0f, 20f, e);
            RearRankDamage = g.Read("rear_rank_dmg", 0f, 2f, e);
            AttackIntervalVarPct = g.Read("attack_interval_var", 0f, 100f, e);
            FirstStrikeDelay = g.Read("first_strike_delay", 0f, 10f, e);
            RanksLong = g.ReadInt("melee_rank_long", 1, 10, e);
            RanksDefault = g.ReadInt("melee_rank_default", 1, 10, e);
            TargetFrontWeight = g.Read("target_front_weight", 0f, 10f, e);
            TargetMutualWeight = g.Read("target_mutual_weight", 0.01f, 1f, e);
            FlankDetourMax = g.Read("flank_detour_max", 0f, 100f, e);
        }
    }
}
