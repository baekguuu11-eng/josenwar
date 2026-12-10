using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사 이동(엑셀 2장·대형, 프로토타입 수정 v3, 4장 패주).
    /// - 대기·출발 준비·이동·도착·정돈: 자기 슬롯으로 걷고 정돈한다(출발 지연, 속도 개인차, 뒤처짐 보정, 정돈 시간차).
    /// - 교전: 앞줄은 목표와 교전 거리를 유지하고, 뒷줄(장창 2열·반격하는 병사)은 자기 자리에 선다.
    ///   공격 명령이 없으면 슬롯에서 slot_leave_m 이상 벗어나지 않는다.
    /// - 패주: 가장 가까운 적 부대 반대쪽으로 ×rout_speed_mult 속도로 달아나고, 맵 밖으로 나가면 제거된다.
    /// 스태미나가 stam_low_ratio 이하이면 속도 ×stam_low_speed_mult.
    /// </summary>
    public sealed class MovementSystem
    {
        // 정돈 완료로 보는 거리(m). 부동소수 오차 흡수용.
        const float SnapDistance = 0.01f;

        readonly BattleSim sim;

        public MovementSystem(BattleSim sim)
        {
            this.sim = sim;
        }

        public void Tick()
        {
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;
            MoveSettings move = sim.Config.Move;
            float dt = sim.TickDt;

            for (int u = 0; u < units.Count; u++)
            {
                if (units.Status[u] == UnitStatus.Gone) continue;

                UnitType type = sim.TypeOf(u);
                int count = units.AliveCount[u];
                int cols = Math.Max(1, units.Columns[u]);
                int rows = FormationMath.Rows(count, cols);
                float gap = units.Gap[u];
                float cx = units.CenterX[u], cz = units.CenterZ[u];
                float heading = units.Heading[u];
                float fwdX = MathF.Sin(heading), fwdZ = MathF.Cos(heading);
                float walk = type.WalkSpeed * (sim.StaminaLow(u) ? sim.Config.Morale.StamLowSpeedMult : 1f);
                float orderTime = units.OrderTime[u];
                float settleScale = sim.SettleOffsetScale(type);
                float engageDist = sim.EngageDistance(type);
                bool routing = units.Status[u] == UnitStatus.Routing;
                bool leash = !routing && units.AttackTarget[u] < 0;

                // 패주 방향: 가장 가까운 적 부대 반대쪽(없으면 뒤쪽)
                float awayX = -fwdX, awayZ = -fwdZ;
                if (routing)
                {
                    int enemy = sim.NearestEnemyUnit(u, out float enemyDist);
                    if (enemy >= 0 && enemyDist > 0.01f)
                    {
                        awayX = (units.CentroidX[u] - units.CentroidX[enemy]) / enemyDist;
                        awayZ = (units.CentroidZ[u] - units.CentroidZ[enemy]) / enemyDist;
                    }
                }

                bool anyMoving = false;
                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    byte state = s.State[i];

                    if (state == SoldierState.Routing)
                    {
                        RoutStep(s, units, i, u, awayX, awayZ, walk, dt);
                        anyMoving = true;
                        continue;
                    }

                    FormationMath.SlotWorld(s.SlotIndex[i], count, cols, gap, cx, cz, fwdX, fwdZ, out float slotX, out float slotZ);

                    if (state == SoldierState.Fighting)
                    {
                        FightStep(s, i, cols, slotX + s.SlotOffX[i] * settleScale, slotZ + s.SlotOffZ[i] * settleScale,
                            engageDist, leash, walk, dt);
                        continue;
                    }

                    if (state == SoldierState.Waiting || state == SoldierState.Moving)
                    {
                        float tx = slotX + BattleSim.Clamp(s.SlotOffX[i], move.MovingSlotError);
                        float tz = slotZ + BattleSim.Clamp(s.SlotOffZ[i], move.MovingSlotError);
                        float dx = tx - s.PosX[i], dz = tz - s.PosZ[i];
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        if (state == SoldierState.Waiting)
                        {
                            Turn(s, i, dist > s.ArriveTol[i] ? MathF.Atan2(dx, dz) : heading, dt);
                            s.Timer[i] -= dt;
                            if (s.Timer[i] <= 0f) s.State[i] = SoldierState.Moving;
                            continue;
                        }

                        if (dist <= s.ArriveTol[i])
                        {
                            s.State[i] = SoldierState.Arrived;
                            s.Timer[i] = SettleDelay(s, i, rows, cols, move);
                            Turn(s, i, heading, dt);
                            continue;
                        }

                        // 예정 진행 대비 뒤처짐(+)/앞섬(-)
                        float expectedLeft = s.OrderDist[i] - type.WalkSpeed * MathF.Max(0f, orderTime - s.StartDelay[i]);
                        float lag = dist - expectedLeft;
                        float speedMul = s.SpeedMul[i];
                        if (lag > move.LagCatchupDist) speedMul = 1f + move.CatchupSpeedMax;
                        else if (lag < -move.LeadSlowDist) speedMul = 1f - move.CatchupSpeedMax;

                        Step(s, i, dx, dz, dist, walk * speedMul * dt);
                        Turn(s, i, MathF.Atan2(dx, dz), dt);
                        anyMoving = true;
                    }
                    else if (state == SoldierState.Arrived)
                    {
                        Turn(s, i, heading, dt);
                        s.Timer[i] -= dt;
                        if (s.Timer[i] <= 0f) s.State[i] = SoldierState.Settling;
                    }
                    else if (state == SoldierState.Settling)
                    {
                        float tx = slotX + s.SlotOffX[i] * settleScale;
                        float tz = slotZ + s.SlotOffZ[i] * settleScale;
                        float dx = tx - s.PosX[i], dz = tz - s.PosZ[i];
                        float dist = MathF.Sqrt(dx * dx + dz * dz);
                        float step = walk * s.SpeedMul[i] * dt;
                        if (dist <= step || dist <= SnapDistance)
                        {
                            s.PosX[i] = tx;
                            s.PosZ[i] = tz;
                            s.State[i] = SoldierState.Idle;
                        }
                        else
                        {
                            Step(s, i, dx, dz, dist, step);
                            anyMoving = true;
                        }
                        Turn(s, i, heading, dt);
                    }
                    else
                    {
                        // 대기: 밀리거나 재편성으로 자리에서 멀어지면 다시 정돈
                        float dx = slotX + s.SlotOffX[i] * settleScale - s.PosX[i];
                        float dz = slotZ + s.SlotOffZ[i] * settleScale - s.PosZ[i];
                        if (dx * dx + dz * dz > s.ArriveTol[i] * s.ArriveTol[i]) s.State[i] = SoldierState.Settling;
                        Turn(s, i, heading, dt);
                    }
                }

                units.Moving[u] = anyMoving;
                units.OrderTime[u] = orderTime + dt;
            }
        }

        void FightStep(SoldierArrays s, int i, int cols, float homeX, float homeZ, float engageDist, bool leash, float walk, float dt)
        {
            int t = s.Target[i];
            if (t < 0 || !s.Alive[t]) return;   // 목표 정리는 CombatSystem이 한다

            float tdx = s.PosX[t] - s.PosX[i], tdz = s.PosZ[t] - s.PosZ[i];
            float tdist = MathF.Sqrt(tdx * tdx + tdz * tdz);
            bool frontRank = s.SlotIndex[i] / cols == 0 || sim.Units.Status[s.UnitIndex[i]] == UnitStatus.Routing;

            // 앞줄은 목표 앞 교전 거리 지점으로, 뒷줄은 자기 자리에서 친다
            float px, pz;
            if (frontRank && tdist > 0.0001f)
            {
                px = s.PosX[t] - tdx / tdist * engageDist;
                pz = s.PosZ[t] - tdz / tdist * engageDist;
            }
            else
            {
                px = homeX;
                pz = homeZ;
            }

            if (leash)
            {
                float lx = px - homeX, lz = pz - homeZ;
                float l = MathF.Sqrt(lx * lx + lz * lz);
                float max = sim.Config.Combat.SlotLeave;
                if (l > max)
                {
                    px = homeX + lx / l * max;
                    pz = homeZ + lz / l * max;
                }
            }

            float dx = px - s.PosX[i], dz = pz - s.PosZ[i];
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist > SnapDistance) Step(s, i, dx, dz, dist, walk * s.SpeedMul[i] * dt);
            if (tdist > 0.0001f) Turn(s, i, MathF.Atan2(tdx, tdz), dt);
        }

        void RoutStep(SoldierArrays s, UnitArrays units, int i, int u, float awayX, float awayZ, float walk, float dt)
        {
            float a = s.RoutAngle[i];
            float cos = MathF.Cos(a), sin = MathF.Sin(a);
            float dirX = awayX * cos + awayZ * sin;
            float dirZ = -awayX * sin + awayZ * cos;
            float step = walk * sim.Config.Morale.RoutSpeedMult * s.SpeedMul[i] * dt;
            s.PosX[i] += dirX * step;
            s.PosZ[i] += dirZ * step;
            Turn(s, i, MathF.Atan2(dirX, dirZ), dt);

            if (!sim.InMap(s.PosX[i], s.PosZ[i]))
            {
                // 맵 가장자리에서 병사 단위로 제거(엑셀 4장 '패주'). 시체가 아니므로 그리지 않는다.
                s.Alive[i] = false;
                s.Fled[i] = true;
                s.Target[i] = -1;
                units.AliveCount[u]--;
            }
        }

        // 앞줄일수록 빨리, 같은 줄 안에서는 개인 값으로 흩어지게(settle_row_weight)
        static float SettleDelay(SoldierArrays s, int i, int rows, int cols, MoveSettings move)
        {
            int row = s.SlotIndex[i] / cols;
            float rowFrac = rows > 1 ? (float)row / (rows - 1) : 0f;
            float t = move.SettleRowWeight * rowFrac + (1f - move.SettleRowWeight) * s.SettleRand[i];
            return BattleSim.Lerp(move.SettleDelayMin, move.SettleDelayMax, t);
        }

        static void Step(SoldierArrays s, int i, float dx, float dz, float dist, float step)
        {
            if (step > dist) step = dist;
            s.PosX[i] += dx / dist * step;
            s.PosZ[i] += dz / dist * step;
        }

        static void Turn(SoldierArrays s, int i, float target, float dt)
        {
            s.Heading[i] = FormationMath.TurnToward(s.Heading[i], target, s.TurnRate[i] * dt);
        }
    }
}
