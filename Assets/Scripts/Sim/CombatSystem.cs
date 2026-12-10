using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 근접 교전(엑셀 1장, v5 시뮬 검증 반영).
    /// Think(판단, ai_think_interval 주기를 병사 번호로 나눠 틱마다 일부만):
    ///   - 목표 유지: target_hold_sec 동안, engage_search_range 안이면 바꾸지 않는다.
    ///   - 새 목표: 가까울수록·정면일수록 좋은 점수, 이미 max_attackers명에게 공격받는 적은 제외.
    ///   - 찾을 수 있는 병사: 참여 줄(장창 2줄·일반 1줄) 안이고, 서 있거나(대기·도착·정돈·교전) 부대가 공격 명령 중.
    ///     줄 밖 병사도 맞으면 때린 적에게 반격한다. 패주 부대의 남아 싸우는 병사는 줄과 상관없이 싸운다.
    ///   - 접촉(v5.5): 적이 교전 거리(몸이 맞닿은 거리) 안에 있으면 줄·상태와 상관없이 싸운다(적 대열 사이로 지나가지 않게).
    ///   - 맞상대(v5.5): 나를 노리는 적은 점수 × target_mutual_weight로 우선하고, 공격자 수 한도도 넘을 수 있다(1:1로 마주 봄).
    ///   - 앞줄 무조건 교전(v5.6): 교전 중(병사 하나라도 싸우는 중)이거나 공격 명령 중인 부대의 앞줄 병사는 목표가 없으면
    ///     flank_detour_max 안 가장 가까운 적을 찾는다. 한도 안의 적이 없으면 한도를 넘어서라도(2:1·3:1) 싸운다.
    /// Strike(타격, 매 틱): 공격 주기(개인차 ±attack_interval_var%, 첫 타 0~first_strike_delay)마다 근접 사거리 안이면 피해 이벤트.
    ///   피해 = 공격 × K ÷ (K + max(0, 방어 − 관통)) × global_damage_scale, 최소 min_damage.
    ///   방어는 정면 ±front_angle / 측면 / 후방(side·rear_def_mult), 동요 ×shaken, 스태미나 0이면 ×stam_zero_def_mult.
    ///   뒷줄(장창 2열)의 공격은 ×rear_rank_dmg. 이벤트는 틱 끝에 한 번에 정산한다(결정론, 확정 규칙).
    /// </summary>
    public sealed class CombatSystem
    {
        readonly BattleSim sim;
        readonly int[] attackers;    // 병사별 나를 목표로 한 병사 수
        readonly int[] unitFighting; // 부대별 싸우는 병사 수(판단 시작 때)
        readonly int[] eventTarget;
        readonly int[] eventFrom;
        readonly float[] eventDamage;
        readonly byte[] eventFacing; // 부대 기준 0 정면, 1 측면, 2 후방(사기 감소용)
        int eventCount;

        public CombatSystem(BattleSim sim)
        {
            this.sim = sim;
            int cap = sim.Soldiers.Capacity;
            attackers = new int[cap];
            unitFighting = new int[sim.Units.Capacity];
            eventTarget = new int[cap];
            eventFrom = new int[cap];
            eventDamage = new float[cap];
            eventFacing = new byte[cap];
        }

        // ───────── 판단 ─────────

        public void Think()
        {
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;
            CombatSettings c = sim.Config.Combat;
            int n = s.Count;

            Array.Clear(attackers, 0, n);
            Array.Clear(unitFighting, 0, units.Count);
            for (int i = 0; i < n; i++)
            {
                int t = s.Target[i];
                if (s.Alive[i] && t >= 0 && s.State[i] == SoldierState.Fighting)
                {
                    attackers[t]++;
                    unitFighting[s.UnitIndex[i]]++;
                }
            }
            float detour2 = c.FlankDetourMax * c.FlankDetourMax;

            int group = (int)(sim.TickCount % sim.ThinkTicks);
            float range2 = c.SearchRange * c.SearchRange;

            for (int i = group; i < n; i += sim.ThinkTicks)
            {
                if (!s.Alive[i]) continue;
                int u = s.UnitIndex[i];
                byte status = units.Status[u];
                byte state = s.State[i];
                bool routingUnit = status == UnitStatus.Routing;
                if (state == SoldierState.Routing) continue;

                int cols = sim.ActiveColumns(u);
                bool frontRow = s.SlotIndex[i] / cols == 0;

                // 지금 목표 유지(앞줄은 우회 거리까지)
                int cur = s.Target[i];
                float keep2 = frontRow && detour2 > range2 ? detour2 : range2;
                if (state == SoldierState.Fighting && cur >= 0 && s.Alive[cur] && sim.Time - s.TargetSince[i] < c.TargetHoldSec
                    && Dist2(s, i, cur) <= keep2)
                    continue;

                UnitType type = sim.TypeOf(u);
                bool inRank = s.SlotIndex[i] / cols < sim.RankLimit(type);
                bool standing = state == SoldierState.Idle || state == SoldierState.Arrived ||
                                state == SoldierState.Settling || state == SoldierState.Fighting;
                bool maySeek = routingUnit ? s.LastStand[i] : (inRank && (standing || units.AttackTarget[u] >= 0));

                int best = -1;
                if (maySeek) best = FindTarget(s, i, c, range2, true, false);
                else if (!routingUnit)
                {
                    float contact = sim.EngageDistance(type);   // 접촉 = 몸이 맞닿은 거리(교전 거리). 무기 길이가 아니다
                    best = FindTarget(s, i, c, contact * contact, true, false);
                }

                // 앞줄 무조건 교전: 부딪힌 부대의 앞줄은 빈 적을 찾아 우회하고, 없으면 한도를 넘어서라도 싸운다
                if (best < 0 && frontRow && !routingUnit && (unitFighting[u] > 0 || units.AttackTarget[u] >= 0))
                {
                    best = FindTarget(s, i, c, detour2, true, true);
                    if (best < 0) best = FindTarget(s, i, c, detour2, false, true);
                }

                // 반격: 최근(target_hold_sec 안)에 나를 친 적
                if (best < 0)
                {
                    int hitter = s.LastHitBy[i];
                    if (hitter >= 0 && s.Alive[hitter] && sim.Time - s.LastHitTime[i] < c.TargetHoldSec && Dist2(s, i, hitter) <= range2)
                        best = hitter;
                }

                if (best >= 0)
                {
                    if (best != cur || state != SoldierState.Fighting)
                    {
                        if (cur >= 0 && state == SoldierState.Fighting) attackers[cur]--;
                        attackers[best]++;
                        s.Target[i] = best;
                        s.TargetSince[i] = sim.Time;
                        s.State[i] = SoldierState.Fighting;
                        s.AttackTimer[i] = c.FirstStrikeDelay * DeterministicRandom.Value01(s.Seed[i], (uint)sim.TickCount);
                    }
                }
                else if (state == SoldierState.Fighting)
                {
                    StopFighting(s, i, routingUnit);
                }
            }
        }

        // capLimit: max_attackers명에게 이미 공격받는 적은 건너뛴다(맞상대·지금 목표는 예외)
        // skipRouting: 도주 중인 병사는 건너뛴다(앞줄 우회 탐색이 도망병을 쫓아 흩어지지 않게, v5.7 수정)
        int FindTarget(SoldierArrays s, int i, CombatSettings c, float range2, bool capLimit, bool skipRouting)
        {
            SpatialGrid grid = sim.Grids[Faction.Enemy(s.FactionOf[i])];
            float x = s.PosX[i], z = s.PosZ[i];
            float fwdX = MathF.Sin(s.Heading[i]), fwdZ = MathF.Cos(s.Heading[i]);
            float range = MathF.Sqrt(range2);
            int x0 = grid.CellX(x - range), x1 = grid.CellX(x + range);
            int z0 = grid.CellZ(z - range), z1 = grid.CellZ(z + range);
            int cur = s.Target[i];

            int best = -1;
            float bestScore = float.MaxValue;
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    grid.Range(cx, cz, out int start, out int end);
                    for (int k = start; k < end; k++)
                    {
                        int j = grid.Item(k);
                        if (skipRouting && s.State[j] == SoldierState.Routing) continue;
                        float dx = s.PosX[j] - x, dz = s.PosZ[j] - z;
                        float d2 = dx * dx + dz * dz;
                        if (d2 > range2) continue;
                        bool mutual = s.Target[j] == i && s.State[j] == SoldierState.Fighting;
                        if (capLimit && attackers[j] >= c.MaxAttackers && j != cur && !mutual) continue;
                        float d = MathF.Sqrt(d2);
                        float cos = d > 0.0001f ? (dx * fwdX + dz * fwdZ) / d : 1f;
                        float score = d * (1f + c.TargetFrontWeight * (1f - cos));
                        if (mutual) score *= c.TargetMutualWeight;
                        if (score < bestScore || (score == bestScore && j < best))
                        {
                            bestScore = score;
                            best = j;
                        }
                    }
                }
            }
            return best;
        }

        // 목표를 잃으면 자리로 돌아간다. 패주 부대의 남은 병사는 싸울 상대가 없으면 함께 달아난다.
        static void StopFighting(SoldierArrays s, int i, bool routingUnit)
        {
            s.Target[i] = -1;
            s.State[i] = routingUnit ? SoldierState.Routing : SoldierState.Settling;
        }

        // ───────── 타격·정산 ─────────

        public void Strike()
        {
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;
            CombatSettings c = sim.Config.Combat;
            MoraleSettings m = sim.Config.Morale;
            float dt = sim.TickDt;
            float frontCos = MathF.Cos(c.FrontAngleDeg * (MathF.PI / 180f));
            float rearCos = -frontCos;   // 측면은 front_angle ~ 180 − front_angle
            eventCount = 0;

            int n = s.Count;
            for (int i = 0; i < n; i++)
            {
                if (!s.Alive[i] || s.State[i] != SoldierState.Fighting) continue;
                int t = s.Target[i];
                int u = s.UnitIndex[i];
                if (t < 0 || !s.Alive[t])
                {
                    StopFighting(s, i, units.Status[u] == UnitStatus.Routing);
                    continue;
                }

                s.AttackTimer[i] -= dt;
                if (s.AttackTimer[i] > 0f) continue;

                UnitType type = sim.TypeOf(u);
                float dx = s.PosX[t] - s.PosX[i], dz = s.PosZ[t] - s.PosZ[i];
                float d2 = dx * dx + dz * dz;
                if (d2 > type.MeleeRange * type.MeleeRange)
                {
                    s.AttackTimer[i] = 0f;   // 닿는 즉시 친다
                    continue;
                }

                float interval = type.MeleeInterval * s.AtkMul[i];
                if (sim.StaminaZero(u)) interval /= m.StamZeroAtkSpeed;
                s.AttackTimer[i] = interval;

                // 피격 방향: 목표가 보는 방향과 목표→공격자 방향의 각도
                int tu = s.UnitIndex[t];
                UnitType ttype = sim.TypeOf(tu);
                float d = MathF.Sqrt(d2);
                float cos = d > 0.0001f ? (-dx * MathF.Sin(s.Heading[t]) - dz * MathF.Cos(s.Heading[t])) / d : 1f;
                byte facing = cos >= frontCos ? (byte)0 : (cos > rearCos ? (byte)1 : (byte)2);
                float facingMult = facing == 0 ? 1f : (facing == 1 ? c.SideDefMult : c.RearDefMult);

                float attack = type.MeleeAttack * sim.ShakenMult(u);
                int cols = sim.ActiveColumns(u);
                if (s.SlotIndex[i] / cols >= 1 && units.Status[u] != UnitStatus.Routing) attack *= c.RearRankDamage;

                float defense = ttype.MeleeDefense * facingMult * sim.ShakenMult(tu);
                if (sim.StaminaZero(tu)) defense *= m.StamZeroDefMult;
                float effDef = MathF.Max(0f, defense - type.Pierce);
                float damage = attack * c.DamageK / (c.DamageK + effDef) * c.GlobalDamageScale;
                if (damage < c.MinDamage) damage = c.MinDamage;

                eventTarget[eventCount] = t;
                eventFrom[eventCount] = i;
                eventDamage[eventCount] = damage;
                eventFacing[eventCount] = UnitSide(tu, s.PosX[i], s.PosZ[i]);
                eventCount++;

                units.Engaged[u] = true;
                units.Engaged[tu] = true;
            }

            Resolve(s, units, c);
        }

        void Resolve(SoldierArrays s, UnitArrays units, CombatSettings c)
        {
            for (int k = 0; k < eventCount; k++)
            {
                int t = eventTarget[k];
                if (!s.Alive[t]) continue;   // 같은 틱에 이미 쓰러짐
                int tu = s.UnitIndex[t];

                s.Hp[t] -= eventDamage[k];
                s.LastHitBy[t] = eventFrom[k];
                s.LastHitTime[t] = sim.Time;
                if (eventFacing[k] == 1) units.FlankTimer[tu] = c.FacingHoldSec;
                else if (eventFacing[k] == 2) units.RearTimer[tu] = c.FacingHoldSec;

                if (s.Hp[t] <= 0f)
                {
                    // 체력 0 즉사. 시체는 남기고 계산에서 제외(확정 규칙)
                    s.Hp[t] = 0f;
                    s.Alive[t] = false;
                    s.Dead[t] = true;
                    s.Target[t] = -1;
                    s.State[t] = SoldierState.Idle;
                    units.DeathsThisTick[tu]++;
                    units.AliveCount[tu]--;
                }
            }
        }

        /// <summary>
        /// 부대 기준 피격 방향(사기 감소용): 공격자 위치를 목표 부대의 대형 좌표(앞·오른쪽)로 바꿔
        /// 대형 사각형의 앞 변·옆 변·뒷 변 중 어느 쪽에 더 가까운지로 정한다.
        /// 병사 개인의 방향(피해 배율)과 따로 판정해서, 정면 난전에서 병사가 몸을 돌려도 부대 측면 피격이 되지 않게 한다.
        /// </summary>
        byte UnitSide(int u, float ax, float az)
        {
            UnitArrays units = sim.Units;
            float h = sim.ActiveHeading(u);
            float fwdX = MathF.Sin(h), fwdZ = MathF.Cos(h);
            float dx = ax - units.CentroidX[u], dz = az - units.CentroidZ[u];
            float f = dx * fwdX + dz * fwdZ;
            float r = dx * fwdZ - dz * fwdX;
            int cols = sim.ActiveColumns(u);
            int rows = FormationMath.Rows(Math.Max(1, units.AliveCount[u]), cols);
            float gap = sim.ActiveGap(u);
            float halfW = (cols - 1) * 0.5f * gap + gap;
            float halfD = (rows - 1) * 0.5f * gap + gap;
            float nf = f / halfD, nr = MathF.Abs(r) / halfW;
            if (nf >= nr) return 0;
            if (-nf >= nr) return 2;
            return 1;
        }

        static float Dist2(SoldierArrays s, int a, int b)
        {
            float dx = s.PosX[a] - s.PosX[b], dz = s.PosZ[a] - s.PosZ[b];
            return dx * dx + dz * dz;
        }
    }
}
