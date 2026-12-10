using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사 이동(엑셀 2장·대형, 프로토타입 수정 v3, 4장 패주).
    /// - 대기·출발 준비·이동·도착·정돈: 자기 슬롯으로 걷고 정돈한다(출발 지연, 속도 개인차, 뒤처짐 보정, 정돈 시간차).
    /// - 행군(v5.5 '정렬 부대 행군'): 대형 틀이 걷기 × (1 − 속도 개인차)로 목표까지 이동·회전하고, 병사는 틀 안 자기 자리를 따라간다.
    ///   병사 평균 뒤처짐이 march_lag_hold_m를 넘으면 틀이 기다린다. 틀이 도착하면 평소처럼 앞줄부터 정돈한다.
    /// - 적 대열 통과 금지(v5.5): 걷는 병사 앞쪽 교전 거리 안에 적이 있으면 그 자리에 멈춘다(CombatSystem이 접촉 교전을 시작한다).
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
                float heading = units.Heading[u];
                float walk = type.WalkSpeed * (sim.StaminaLow(u) ? sim.Config.Morale.StamLowSpeedMult : 1f);
                bool routingUnit = units.Status[u] == UnitStatus.Routing;
                bool marching = units.Marching[u] && !routingUnit;
                if (marching) marching = AdvanceFrame(s, units, u, type, count, walk, dt);   // 도착하면 새 대형으로 짝짓고 false
                // 병사가 따르는 대형의 열 수·간격: 행군 중이면 출발 때 모양, 아니면 새 대형
                int cols = marching ? units.FrameCols[u] : Math.Max(1, units.Columns[u]);
                float gap = marching ? units.FrameGap[u] : units.Gap[u];
                int rows = FormationMath.Rows(count, cols);

                // 병사가 향하는 대형: 행군 중이면 움직이는 틀, 아니면 최종 대형
                float cx = marching ? units.FrameX[u] : units.CenterX[u];
                float cz = marching ? units.FrameZ[u] : units.CenterZ[u];
                float frameHeading = marching ? units.FrameHeading[u] : heading;
                float fwdX = MathF.Sin(frameHeading), fwdZ = MathF.Cos(frameHeading);
                // 행군 중 병사가 바라볼 방향: 진행 방향
                float marchFace = frameHeading;
                if (marching)
                {
                    float rx = units.CenterX[u] - cx, rz = units.CenterZ[u] - cz;
                    if (rx * rx + rz * rz > 0.01f) marchFace = MathF.Atan2(rx, rz);
                }
                float engageGuard = sim.EngageDistance(type);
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
                            Turn(s, i, dist > s.ArriveTol[i] ? MathF.Atan2(dx, dz) : (marching ? marchFace : heading), dt);
                            s.Timer[i] -= dt;
                            if (s.Timer[i] <= 0f) s.State[i] = SoldierState.Moving;
                            continue;
                        }

                        if (marching)
                        {
                            // 틀 안 자기 자리를 따라간다. 자리보다 빨리 가지 않으므로 대열이 유지된다.
                            float spd = walk * s.SpeedMul[i] * (dist > move.LagCatchupDist ? 1f + move.CatchupSpeedMax : 1f);
                            if (dist > SnapDistance && !EnemyAhead(s, i, dx / dist, dz / dist, engageGuard))
                                Step(s, i, dx, dz, dist, spd * dt);
                            Turn(s, i, dist > s.ArriveTol[i] ? MathF.Atan2(dx, dz) : marchFace, dt);
                            anyMoving = true;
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

                        if (!EnemyAhead(s, i, dx / dist, dz / dist, engageGuard)) Step(s, i, dx, dz, dist, walk * speedMul * dt);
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
                            if (!EnemyAhead(s, i, dx / dist, dz / dist, engageGuard)) Step(s, i, dx, dz, dist, step);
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

        /// <summary>
        /// 행군 틀을 한 틱 진행한다(v5.7: 출발 때 모양·방향 그대로, 돌지 않고 목표 중심까지 곧게).
        /// 병사(출발 준비·이동 중)의 평균 뒤처짐이 march_lag_hold_m 이하일 때만 움직인다.
        /// 속도 = 걷기 × (1 − 속도 개인차): 가장 느린 병사도 따라올 수 있는 속도.
        /// 틀이 목표에 닿으면 새 대형으로 슬롯을 짝짓고(BattleSim.FinishMarch) false를 돌려준다.
        /// </summary>
        bool AdvanceFrame(SoldierArrays s, UnitArrays units, int u, UnitType type, int count, float walk, float dt)
        {
            float fx = units.FrameX[u], fz = units.FrameZ[u], fh = units.FrameHeading[u];
            float fwdX = MathF.Sin(fh), fwdZ = MathF.Cos(fh);
            int cols = units.FrameCols[u];
            float gap = units.FrameGap[u];

            float lagSum = 0f;
            int followers = 0;
            int first = units.FirstSoldier[u];
            for (int i = first; i < first + units.SoldierCount[u]; i++)
            {
                if (!s.Alive[i]) continue;
                byte st = s.State[i];
                if (st != SoldierState.Moving && st != SoldierState.Waiting) continue;
                FormationMath.SlotWorld(s.SlotIndex[i], count, cols, gap, fx, fz, fwdX, fwdZ, out float x, out float z);
                float dx = x - s.PosX[i], dz = z - s.PosZ[i];
                lagSum += MathF.Sqrt(dx * dx + dz * dz);
                followers++;
            }
            if (followers > 0 && lagSum / followers > sim.Config.Move.MarchLagHold) return true;   // 기다린다

            float speed = walk * (1f - type.SpeedVariance * 0.01f);
            float tx = units.CenterX[u] - fx, tz = units.CenterZ[u] - fz;
            float d = MathF.Sqrt(tx * tx + tz * tz);
            float step = speed * dt;
            if (d <= step)
            {
                units.FrameX[u] = units.CenterX[u];
                units.FrameZ[u] = units.CenterZ[u];
                sim.FinishMarch(u);
                return false;
            }
            units.FrameX[u] = fx + tx / d * step;
            units.FrameZ[u] = fz + tz / d * step;
            return true;
        }

        /// <summary>진행 방향(dirX, dirZ) 앞쪽 range 안에 살아 있는 적 병사가 있으면 true(적 대열 통과 금지).</summary>
        bool EnemyAhead(SoldierArrays s, int i, float dirX, float dirZ, float range)
        {
            SpatialGrid grid = sim.Grids[Faction.Enemy(s.FactionOf[i])];
            float x = s.PosX[i], z = s.PosZ[i];
            int x0 = grid.CellX(x - range), x1 = grid.CellX(x + range);
            int z0 = grid.CellZ(z - range), z1 = grid.CellZ(z + range);
            float r2 = range * range;
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    grid.Range(cx, cz, out int start, out int end);
                    for (int k = start; k < end; k++)
                    {
                        int j = grid.Item(k);
                        if (!s.Alive[j]) continue;
                        float dx = s.PosX[j] - x, dz = s.PosZ[j] - z;
                        if (dx * dx + dz * dz <= r2 && dx * dirX + dz * dirZ > 0f) return true;
                    }
                }
            }
            return false;
        }

        void FightStep(SoldierArrays s, int i, int cols, float homeX, float homeZ, float engageDist, bool leash, float walk, float dt)
        {
            int t = s.Target[i];
            if (t < 0 || !s.Alive[t]) return;   // 목표 정리는 CombatSystem이 한다

            float tdx = s.PosX[t] - s.PosX[i], tdz = s.PosZ[t] - s.PosZ[i];
            float tdist = MathF.Sqrt(tdx * tdx + tdz * tdz);
            bool frontRank = s.SlotIndex[i] / cols == 0 || sim.Units.Status[s.UnitIndex[i]] == UnitStatus.Routing;

            // 앞줄은 목표 앞 교전 거리 지점으로, 뒷줄은 자기 자리에서 친다.
            // 이미 교전 거리보다 가까우면 그 자리에 선다(뒤로 물러나 거리를 벌리지 않음: 짧은 무기가 다가올 수 있게, v5.7 수정)
            float px, pz;
            if (frontRank && tdist <= engageDist)
            {
                px = s.PosX[i];
                pz = s.PosZ[i];
            }
            else if (frontRank && tdist > 0.0001f)
            {
                px = s.PosX[t] - tdx / tdist * engageDist;
                pz = s.PosZ[t] - tdz / tdist * engageDist;
            }
            else
            {
                px = homeX;
                pz = homeZ;
                // 뒷줄(장창 2열 등): 자기 자리에서 목표가 근접 사거리 밖이면 사거리 안까지만 반 걸음 다가선다
                // (slot_leave_m 안, 사거리 − settle_error 지점). 자리에서 닿으면 그대로 선다(v5.7 수정)
                UnitType type = sim.TypeOf(s.UnitIndex[i]);
                float hx = s.PosX[t] - homeX, hz = s.PosZ[t] - homeZ;
                float hd = MathF.Sqrt(hx * hx + hz * hz);
                float reach = type.MeleeRange - sim.Config.Move.SettleError;
                if (hd > reach && hd > 0.0001f)
                {
                    px = s.PosX[t] - hx / hd * reach;
                    pz = s.PosZ[t] - hz / hd * reach;
                }
            }

            if (leash)
            {
                float lx = px - homeX, lz = pz - homeZ;
                float l = MathF.Sqrt(lx * lx + lz * lz);
                // 앞줄은 무조건 교전(v5.6)이므로 우회 거리까지, 나머지는 slot_leave_m까지
                float max = frontRank ? sim.Config.Combat.FlankDetourMax : sim.Config.Combat.SlotLeave;
                if (l > max)
                {
                    px = homeX + lx / l * max;
                    pz = homeZ + lz / l * max;
                }
            }

            // 교전 지점으로 가는 길에 다른 적이 교전 거리 안에 막고 있으면 멈춘다(적 대열 안으로 들어가지 않음, v5.7 수정)
            float dx = px - s.PosX[i], dz = pz - s.PosZ[i];
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist > SnapDistance && !EnemyAhead(s, i, dx / dist, dz / dist, engageDist))
                Step(s, i, dx, dz, dist, walk * s.SpeedMul[i] * dt);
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
