using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 스태미나·사기·패주·복귀·승패(엑셀 4장, 전역 수치).
    /// 스태미나(부대 단위): 교전 −stamina_fight, 이동 −stamina_walk, 패주 −stamina_run, 정지 +stamina_recover(초당).
    /// 사기(부대 단위, 0 ~ morale_cap): 모든 감소에 shock_sensitivity를 곱한다.
    ///   - 인원 1% 손실마다 −loss_per_pct. 측면·후방 피격 중 −flank/rear_loss_per_sec. 스태미나 저하 시 −low_stam_loss.
    ///   - 교전이 없으면 +morale_recover(최대 사기까지).
    ///   - 사기 ≤ 패주 임계(rout_threshold): 패주. 주변 아군 −rout_adj_loss(5초 충격 상한 shock_cap_5s, 패주 부대 면제), 주변 적 +enemy_rout_gain.
    /// 패주 중: 회복 ×rout_recover_mult. 사기 ≥ 임계 + rally_margin이고 적이 rally_enemy_dist 밖인 상태가 rally_hold_sec 이어지면 복귀
    ///   (최대 사기 −rally_max_morale_pen, 부대당 rally_max_count회, 최대 간격으로 모여 정돈 후 명령 가능). 사기 0이면 붕괴(복귀 불가).
    /// 승패: 초기 병력 대비 패주·전멸·도주 비율 ≥ defeat_ratio 또는 가용 병력 0이 defeat_hold_sec 이어지면 패배.
    /// 지휘관·경험치·전선 밀기는 아직 구현하지 않았다.
    /// </summary>
    public sealed class MoraleSystem
    {
        const float ShockWindowSec = 5f;   // shock_cap_5s의 '5초'

        readonly BattleSim sim;

        public MoraleSystem(BattleSim sim)
        {
            this.sim = sim;
        }

        public void Tick()
        {
            UnitArrays units = sim.Units;
            MoraleSettings m = sim.Config.Morale;
            float dt = sim.TickDt;

            for (int u = 0; u < units.Count; u++)
            {
                if (units.Status[u] == UnitStatus.Gone) continue;
                if (units.AliveCount[u] <= 0)
                {
                    units.Status[u] = UnitStatus.Gone;
                    units.AttackTarget[u] = -1;
                    continue;
                }

                UnitType type = sim.TypeOf(u);
                byte status = units.Status[u];
                bool routing = status == UnitStatus.Routing;

                // 스태미나
                float stam = units.Stamina[u];
                if (routing) stam -= type.StaminaRun * dt;
                else if (units.Engaged[u]) stam -= type.StaminaFight * dt;
                else if (units.Moving[u]) stam -= type.StaminaWalk * dt;
                else stam += type.StaminaRecover * dt;
                units.Stamina[u] = Math.Clamp(stam, 0f, type.StaminaMax);

                // 사기 감소
                float shock = type.ShockSensitivity;
                float morale = units.Morale[u];
                morale -= units.DeathsThisTick[u] * 100f / units.SoldierCount[u] * m.LossPerPct * shock;
                if (units.FlankTimer[u] > 0f) { morale -= m.FlankLossPerSec * shock * dt; units.FlankTimer[u] -= dt; }
                if (units.RearTimer[u] > 0f) { morale -= m.RearLossPerSec * shock * dt; units.RearTimer[u] -= dt; }
                if (sim.StaminaLow(u)) morale -= m.LowStamLoss * shock * dt;

                // 회복
                bool calm = !units.Engaged[u] && units.FlankTimer[u] <= 0f && units.RearTimer[u] <= 0f;
                if (routing) morale += type.MoraleRecover * m.RoutRecoverMult * dt;
                else if (calm && morale < units.MoraleMax[u]) morale = MathF.Min(units.MoraleMax[u], morale + type.MoraleRecover * dt);

                morale = Math.Clamp(morale, 0f, m.MoraleCap);
                units.Morale[u] = morale;
                if (morale <= 0f) units.Collapsed[u] = true;

                if (!routing && morale <= type.RoutThreshold) Rout(u);
                else if (routing) TryRally(u, type, dt);
                else if (status == UnitStatus.Regrouping && AllSettled(u)) units.Status[u] = UnitStatus.Normal;
            }

            CheckVictory(dt);
        }

        void Rout(int u)
        {
            UnitArrays units = sim.Units;
            SoldierArrays s = sim.Soldiers;
            MoraleSettings m = sim.Config.Morale;

            units.Status[u] = UnitStatus.Routing;
            units.AttackTarget[u] = -1;
            units.HasPending[u] = false;
            units.RallyTimer[u] = 0f;
            units.Marching[u] = false;

            int first = units.FirstSoldier[u];
            for (int i = first; i < first + units.SoldierCount[u]; i++)
            {
                if (!s.Alive[i]) continue;
                // 약 rout_last_stand 비율의 병사는 싸우던 자리에서 남아 싸운다
                if (s.LastStand[i] && s.State[i] == SoldierState.Fighting) continue;
                s.State[i] = SoldierState.Routing;
                s.Target[i] = -1;
            }

            // 연쇄 충격: 주변 아군 −, 주변 적 +
            byte faction = units.FactionOf[u];
            for (int v = 0; v < units.Count; v++)
            {
                if (v == u || units.Status[v] == UnitStatus.Gone || units.AliveCount[v] == 0) continue;
                float dx = units.CentroidX[v] - units.CentroidX[u], dz = units.CentroidZ[v] - units.CentroidZ[u];
                float d = MathF.Sqrt(dx * dx + dz * dz);
                if (units.FactionOf[v] == faction)
                {
                    if (d <= m.RoutAdjRadius) ApplyShock(v, m.RoutAdjLoss * sim.TypeOf(v).ShockSensitivity);
                }
                else if (d <= m.EnemyRoutRadius)
                {
                    units.Morale[v] = MathF.Min(units.MoraleMax[v], units.Morale[v] + m.EnemyRoutGain);
                }
            }
        }

        // 5초 창 안의 충격 합계를 shock_cap_5s로 제한. 패주 중인 부대는 면제.
        void ApplyShock(int v, float amount)
        {
            UnitArrays units = sim.Units;
            if (units.Status[v] == UnitStatus.Routing) return;
            if (sim.Time - units.ShockWindowStart[v] > ShockWindowSec)
            {
                units.ShockWindowStart[v] = sim.Time;
                units.ShockSum[v] = 0f;
            }
            float allowed = MathF.Max(0f, sim.Config.Morale.ShockCap5s - units.ShockSum[v]);
            float applied = MathF.Min(amount, allowed);
            units.ShockSum[v] += applied;
            units.Morale[v] = MathF.Max(0f, units.Morale[v] - applied);
        }

        void TryRally(int u, UnitType type, float dt)
        {
            UnitArrays units = sim.Units;
            MoraleSettings m = sim.Config.Morale;
            sim.NearestEnemyUnit(u, out float enemyDist);

            bool ok = !units.Collapsed[u] && units.RallyCount[u] < m.RallyMaxCount &&
                      units.Morale[u] >= type.RoutThreshold + m.RallyMargin && enemyDist > m.RallyEnemyDist;
            units.RallyTimer[u] = ok ? units.RallyTimer[u] + dt : 0f;
            if (units.RallyTimer[u] < m.RallyHoldSec) return;

            // 복귀: 최대 사기 감소, 지금 위치에 최대 간격으로 모여 정돈
            units.RallyCount[u]++;
            units.RallyTimer[u] = 0f;
            units.MoraleMax[u] *= 1f - m.RallyMaxMoralePen;
            if (units.Morale[u] > units.MoraleMax[u]) units.Morale[u] = units.MoraleMax[u];
            units.Status[u] = UnitStatus.Regrouping;

            int alive = units.AliveCount[u];
            // 시작 대형과 같은 줄 수(deploy_default_rows, 부대 최대 줄 수 이하)로 모인다. 예전 열 수를 쓰면 넓게 드래그했던 부대가 한 줄로 길게 선다(v5.7 수정)
            int rallyRows = Math.Max(1, Math.Min(sim.Config.Move.DeployDefaultRows, type.MaxRows));
            int cols = (alive + rallyRows - 1) / rallyRows;
            if (cols > alive) cols = alive;
            int enemy = sim.NearestEnemyUnit(u, out _);
            float heading = units.Heading[u];
            if (enemy >= 0)
            {
                float dx = units.CentroidX[enemy] - units.CentroidX[u], dz = units.CentroidZ[enemy] - units.CentroidZ[u];
                if (dx * dx + dz * dz > 0.0001f) heading = MathF.Atan2(dx, dz);
            }
            var plan = new FormationPlan
            {
                CenterX = units.CentroidX[u],
                CenterZ = units.CentroidZ[u],
                Heading = heading,
                Columns = cols,
                Rows = FormationMath.Rows(alive, cols),
                Gap = type.GapMax,
                Status = FormationPlan.StatusOk,
            };
            sim.ApplyOrder(u, plan, true);
        }

        bool AllSettled(int u)
        {
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;
            int first = units.FirstSoldier[u];
            for (int i = first; i < first + units.SoldierCount[u]; i++)
                if (s.Alive[i] && s.State[i] != SoldierState.Idle && s.State[i] != SoldierState.Fighting) return false;
            return true;
        }

        void CheckVictory(float dt)
        {
            if (sim.Winner != Faction.None) return;
            UnitArrays units = sim.Units;
            MoraleSettings m = sim.Config.Morale;

            bool defeated0 = false, defeated1 = false;
            for (int f = 0; f < Faction.Count; f++)
            {
                int initial = sim.InitialStrength[f];
                if (initial == 0) continue;
                int lost = 0, available = 0;
                for (int u = 0; u < units.Count; u++)
                {
                    if (units.FactionOf[u] != f) continue;
                    lost += units.SoldierCount[u] - units.AliveCount[u];
                    if (units.Status[u] == UnitStatus.Routing) lost += units.AliveCount[u];
                    else available += units.AliveCount[u];
                }
                bool losing = available == 0 || lost >= m.DefeatRatio * initial;
                sim.DefeatTimer[f] = losing ? sim.DefeatTimer[f] + dt : 0f;
                bool defeated = sim.DefeatTimer[f] >= m.DefeatHoldSec;
                if (f == Faction.Joseon) defeated0 = defeated; else defeated1 = defeated;
            }

            if (defeated0 || defeated1)
            {
                sim.Winner = defeated0 && defeated1 ? Faction.Draw : (defeated0 ? Faction.Japan : Faction.Joseon);
                sim.WinTime = sim.Time;
            }
        }
    }
}
