using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 전투 시뮬레이션 본체. Unity에 의존하지 않는다(화면 없이 자동 시뮬도 돌릴 수 있게).
    /// 준비 단계(생성자·AddUnit)에서만 할당하고, Tick() 안에서는 new·LINQ·문자열·로그를 쓰지 않는다.
    ///
    /// 이동 규칙(엑셀 확정 규칙 2장·대형, 프로토타입 수정 v3):
    /// - 명령은 다음 틱 시작에 적용(마지막 명령만 유효). 적용할 때 병사-슬롯을 한 번 짝짓는다.
    /// - 병사는 출발 지연(0~start_delay) 동안 몸을 돌린 뒤 자기 슬롯으로 걷는다(속도 1 ± speed_variance%).
    /// - 이동 중엔 슬롯 오차 ±moving_slot_error로 느슨하게. 예정보다 lag_catchup_dist 이상 처지면 +catchup_speed_max로 서두르고,
    ///   lead_slow_dist 이상 앞서면 같은 비율로 늦춘다.
    /// - 도착(arrive_tol 안)하면 settle_delay 시간차(앞줄일수록 빨리) 뒤 오차 ±settle_error 자리로 정돈하고 정면을 본다.
    /// - 방향 전환은 병사마다 turn_time(180° 기준) 동안.
    /// </summary>
    public sealed class BattleSim
    {
        // 개인차 난수의 종류 번호(같은 병사라도 종류마다 다른 값이 나오게)
        const uint StreamSpeed = 1;
        const uint StreamDelay = 2;
        const uint StreamOffX = 3;
        const uint StreamOffZ = 4;
        const uint StreamTurn = 5;
        const uint StreamArrive = 6;
        const uint StreamSettle = 7;

        // 정돈 시작 시간차에서 '줄 순서'와 '개인 값'의 비중(임의 배정: 앞줄→뒷줄 순서가 보이도록 줄 순서를 크게)
        const float SettleRowWeight = 0.6f;
        // 정돈 완료로 보는 거리(m). 부동소수 오차 흡수용.
        const float SnapDistance = 0.01f;

        public readonly SoldierArrays Soldiers;
        public readonly UnitArrays Units;
        public readonly MoveSettings Move;
        public readonly float TickDt;
        public readonly uint BattleSeed;

        readonly UnitTypeTable types;
        readonly SlotAssigner assigner;

        public long TickCount { get; private set; }

        public BattleSim(GameData data, int maxUnits, uint battleSeed)
        {
            types = data.Units;
            Move = new MoveSettings(data.Globals);
            TickDt = 1f / data.Globals.Get("sim_tick_hz");
            BattleSeed = battleSeed;
            Soldiers = new SoldierArrays(data.Globals.GetInt("max_soldiers_total"));
            Units = new UnitArrays(maxUnits);
            assigner = new SlotAssigner(Soldiers.Capacity);
        }

        public UnitType TypeOf(int unit) => types[Units.TypeIndex[unit]];

        /// <summary>부대 하나를 시작 대형(deploy_default_rows줄, 기본 간격)으로 세운다(준비 단계 전용). 인원은 units.csv의 count.</summary>
        public int AddUnit(int typeIndex, float centerX, float centerZ, float heading)
        {
            UnitType type = types[typeIndex];
            if (Units.Count >= Units.Capacity)
                throw new InvalidOperationException("부대 수가 준비한 크기(" + Units.Capacity + ")를 넘습니다");
            if (Soldiers.Count + type.Count > Soldiers.Capacity)
                throw new InvalidOperationException("병사 수가 최대 인원(max_soldiers_total " + Soldiers.Capacity + ")을 넘습니다");

            FormationPlan plan = FormationPlanner.Initial(centerX, centerZ, heading, type, type.Count, Move.DeployDefaultRows);

            int u = Units.Count++;
            Units.TypeIndex[u] = typeIndex;
            Units.FirstSoldier[u] = Soldiers.Count;
            Units.SoldierCount[u] = type.Count;
            SetFormation(u, plan);

            SoldierArrays s = Soldiers;
            float settleScale = SettleOffsetScale(type);
            float fwdX = MathF.Sin(heading), fwdZ = MathF.Cos(heading);
            for (int k = 0; k < type.Count; k++)
            {
                int i = s.Count++;
                uint seed = DeterministicRandom.Hash(BattleSeed, (uint)i);

                s.UnitIndex[i] = u;
                s.TypeIndex[i] = typeIndex;
                s.SlotIndex[i] = k;
                s.Alive[i] = true;
                s.Seed[i] = seed;

                s.SpeedMul[i] = 1f + type.SpeedVariance * 0.01f * DeterministicRandom.Signed(seed, StreamSpeed);
                s.StartDelay[i] = type.StartDelay * DeterministicRandom.Value01(seed, StreamDelay);
                s.SlotOffX[i] = type.SlotOffset * DeterministicRandom.Signed(seed, StreamOffX);
                s.SlotOffZ[i] = type.SlotOffset * DeterministicRandom.Signed(seed, StreamOffZ);
                float turnTime = Lerp(Move.TurnTimeMin, Move.TurnTimeMax, DeterministicRandom.Value01(seed, StreamTurn));
                s.TurnRate[i] = MathF.PI / turnTime;
                s.ArriveTol[i] = Lerp(Move.ArriveTolMin, Move.ArriveTolMax, DeterministicRandom.Value01(seed, StreamArrive));
                s.SettleRand[i] = DeterministicRandom.Value01(seed, StreamSettle);

                // 정돈된 상태로 시작
                FormationMath.SlotWorld(k, type.Count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float x, out float z);
                x += s.SlotOffX[i] * settleScale;
                z += s.SlotOffZ[i] * settleScale;
                s.PosX[i] = s.PrevX[i] = x;
                s.PosZ[i] = s.PrevZ[i] = z;
                s.Heading[i] = s.PrevHeading[i] = heading;
                s.State[i] = SoldierState.Idle;
                s.Timer[i] = 0f;
                s.OrderDist[i] = 0f;
            }
            return u;
        }

        /// <summary>이동 명령을 예약한다(다음 틱에 적용, 마지막 명령만 유효). 불가(빨강) 계획은 무시한다.</summary>
        public void OrderMove(int unit, in FormationPlan plan)
        {
            if (plan.Status == FormationPlan.StatusInvalid || plan.Columns < 1) return;
            Units.Pending[unit] = plan;
            Units.HasPending[unit] = true;
        }

        /// <summary>시뮬레이션 1틱.</summary>
        public void Tick()
        {
            SoldierArrays s = Soldiers;
            UnitArrays units = Units;
            float dt = TickDt;

            Array.Copy(s.PosX, s.PrevX, s.Count);
            Array.Copy(s.PosZ, s.PrevZ, s.Count);
            Array.Copy(s.Heading, s.PrevHeading, s.Count);

            for (int u = 0; u < units.Count; u++)
            {
                if (units.HasPending[u])
                {
                    units.HasPending[u] = false;
                    ApplyOrder(u, units.Pending[u]);
                }
            }

            for (int u = 0; u < units.Count; u++)
            {
                UnitType type = types[units.TypeIndex[u]];
                int count = units.SoldierCount[u];
                int cols = units.Columns[u];
                int rows = FormationMath.Rows(count, cols);
                float gap = units.Gap[u];
                float cx = units.CenterX[u], cz = units.CenterZ[u];
                float heading = units.Heading[u];
                float fwdX = MathF.Sin(heading), fwdZ = MathF.Cos(heading);
                float walk = type.WalkSpeed;
                float orderTime = units.OrderTime[u];
                float settleScale = SettleOffsetScale(type);

                int first = units.FirstSoldier[u];
                for (int i = first; i < first + count; i++)
                {
                    if (!s.Alive[i]) continue;

                    FormationMath.SlotWorld(s.SlotIndex[i], count, cols, gap, cx, cz, fwdX, fwdZ, out float slotX, out float slotZ);
                    byte state = s.State[i];

                    if (state == SoldierState.Waiting || state == SoldierState.Moving)
                    {
                        float tx = slotX + Clamp(s.SlotOffX[i], Move.MovingSlotError);
                        float tz = slotZ + Clamp(s.SlotOffZ[i], Move.MovingSlotError);
                        float dx = tx - s.PosX[i], dz = tz - s.PosZ[i];
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        if (state == SoldierState.Waiting)
                        {
                            Turn(i, dist > s.ArriveTol[i] ? MathF.Atan2(dx, dz) : heading, dt);
                            s.Timer[i] -= dt;
                            if (s.Timer[i] <= 0f) s.State[i] = SoldierState.Moving;
                            continue;
                        }

                        if (dist <= s.ArriveTol[i])
                        {
                            s.State[i] = SoldierState.Arrived;
                            s.Timer[i] = SettleDelay(i, rows, cols);
                            Turn(i, heading, dt);
                            continue;
                        }

                        // 예정 진행 대비 뒤처짐(+)/앞섬(-)
                        float expectedLeft = s.OrderDist[i] - walk * MathF.Max(0f, orderTime - s.StartDelay[i]);
                        float lag = dist - expectedLeft;
                        float speedMul = s.SpeedMul[i];
                        if (lag > Move.LagCatchupDist) speedMul = 1f + Move.CatchupSpeedMax;
                        else if (lag < -Move.LeadSlowDist) speedMul = 1f - Move.CatchupSpeedMax;

                        float step = walk * speedMul * dt;
                        if (step > dist) step = dist;
                        s.PosX[i] += dx / dist * step;
                        s.PosZ[i] += dz / dist * step;
                        Turn(i, MathF.Atan2(dx, dz), dt);
                    }
                    else if (state == SoldierState.Arrived)
                    {
                        Turn(i, heading, dt);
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
                            s.PosX[i] += dx / dist * step;
                            s.PosZ[i] += dz / dist * step;
                        }
                        Turn(i, heading, dt);
                    }
                    else
                    {
                        Turn(i, heading, dt);
                    }
                }

                units.OrderTime[u] = orderTime + dt;
            }

            TickCount++;
        }

        void ApplyOrder(int u, in FormationPlan plan)
        {
            SetFormation(u, plan);
            Units.OrderTime[u] = 0f;

            SoldierArrays s = Soldiers;
            int first = Units.FirstSoldier[u];
            int count = Units.SoldierCount[u];
            assigner.Assign(s, first, count, plan);

            float fwdX = MathF.Sin(plan.Heading), fwdZ = MathF.Cos(plan.Heading);
            for (int i = first; i < first + count; i++)
            {
                if (!s.Alive[i]) continue;
                FormationMath.SlotWorld(s.SlotIndex[i], count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float x, out float z);
                float dx = x + Clamp(s.SlotOffX[i], Move.MovingSlotError) - s.PosX[i];
                float dz = z + Clamp(s.SlotOffZ[i], Move.MovingSlotError) - s.PosZ[i];
                s.OrderDist[i] = MathF.Sqrt(dx * dx + dz * dz);
                s.State[i] = SoldierState.Waiting;
                s.Timer[i] = s.StartDelay[i];
            }
        }

        void SetFormation(int u, in FormationPlan plan)
        {
            Units.CenterX[u] = plan.CenterX;
            Units.CenterZ[u] = plan.CenterZ;
            Units.Heading[u] = plan.Heading;
            Units.Columns[u] = plan.Columns;
            Units.Gap[u] = plan.Gap;
        }

        // 앞줄일수록 빨리, 같은 줄 안에서는 개인 값으로 흩어지게
        float SettleDelay(int i, int rows, int cols)
        {
            int row = Soldiers.SlotIndex[i] / cols;
            float rowFrac = rows > 1 ? (float)row / (rows - 1) : 0f;
            float t = SettleRowWeight * rowFrac + (1f - SettleRowWeight) * Soldiers.SettleRand[i];
            return Lerp(Move.SettleDelayMin, Move.SettleDelayMax, t);
        }

        void Turn(int i, float target, float dt)
        {
            Soldiers.Heading[i] = FormationMath.TurnToward(Soldiers.Heading[i], target, Soldiers.TurnRate[i] * dt);
        }

        // 개인 슬롯 오차(±slot_offset)를 정돈 후 오차(±settle_error)로 줄이는 배율
        float SettleOffsetScale(UnitType type)
        {
            if (type.SlotOffset <= 0f) return 0f;
            float k = Move.SettleError / type.SlotOffset;
            return k < 1f ? k : 1f;
        }

        static float Clamp(float v, float limit) => v > limit ? limit : (v < -limit ? -limit : v);

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
