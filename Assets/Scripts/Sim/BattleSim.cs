using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 전투 시뮬레이션 본체(조정자). Unity에 의존하지 않는다(화면 없이 자동 시뮬도 돌릴 수 있게).
    /// 준비 단계(생성자·AddUnit)에서만 할당하고, Tick() 안에서는 new·LINQ·문자열·로그를 쓰지 않는다.
    ///
    /// 한 틱의 순서:
    ///  1) 이전 위치 저장 → 2) 예약된 명령 적용 → 3) 부대 요약(인원·중심) → 4) 공격 명령 추적
    ///  5) 진영별 격자 → 6) 목표 판단(0.25초 주기를 병사 번호로 나눔) → 7) 이동 → 8) 분리
    ///  9) 타격·피해 정산·사망 → 10) 재편성 → 11) 스태미나·사기·패주·복귀·승패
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
        const uint StreamAttack = 8;
        const uint StreamLastStand = 9;
        const uint StreamRout = 10;

        public readonly SoldierArrays Soldiers;
        public readonly UnitArrays Units;
        public readonly SimConfig Config;
        public readonly UnitTypeTable Types;
        public readonly float TickDt;
        public readonly uint BattleSeed;
        public readonly SpatialGrid[] Grids;

        /// <summary>진영별 처음 인원(승패 판정 기준).</summary>
        public readonly int[] InitialStrength = new int[Faction.Count];
        /// <summary>진영별 패배 조건이 이어진 시간.</summary>
        public readonly float[] DefeatTimer = new float[Faction.Count];

        /// <summary>승리 진영(Faction.None = 아직, Faction.Draw = 무승부).</summary>
        public byte Winner { get; internal set; } = Faction.None;
        public float WinTime { get; internal set; }

        public float Time { get; private set; }
        public long TickCount { get; private set; }

        /// <summary>판단 주기(ai_think_interval)를 틱 수로 바꾼 값.</summary>
        public readonly int ThinkTicks;

        internal readonly SlotAssigner Assigner;
        readonly MovementSystem movement;
        readonly CombatSystem combat;
        readonly SeparationSystem separation;
        readonly MoraleSystem morale;

        public BattleSim(GameData data, SimConfig config, int maxUnits, uint battleSeed)
        {
            Types = data.Units;
            Config = config;
            TickDt = 1f / config.Sim.TickHz;
            BattleSeed = battleSeed;
            Soldiers = new SoldierArrays(config.Sim.MaxSoldiers);
            Units = new UnitArrays(maxUnits);
            Assigner = new SlotAssigner(Soldiers.Capacity);
            Grids = new SpatialGrid[Faction.Count];
            for (int f = 0; f < Faction.Count; f++)
                Grids[f] = new SpatialGrid(config.Sim.MapWidth, config.Sim.MapHeight, config.Sim.GridCell, Soldiers.Capacity);
            ThinkTicks = Math.Max(1, (int)MathF.Round(config.Combat.ThinkInterval / TickDt));

            movement = new MovementSystem(this);
            combat = new CombatSystem(this);
            separation = new SeparationSystem(this);
            morale = new MoraleSystem(this);
        }

        public UnitType TypeOf(int unit) => Types[Units.TypeIndex[unit]];

        // ───────── 준비 ─────────

        /// <summary>부대 하나를 시작 대형(deploy_default_rows줄, 기본 간격)으로 세운다(준비 단계 전용). 인원은 units.csv의 count.</summary>
        public int AddUnit(int typeIndex, float centerX, float centerZ, float heading)
        {
            UnitType type = Types[typeIndex];
            MoveSettings move = Config.Move;
            if (Units.Count >= Units.Capacity)
                throw new InvalidOperationException("부대 수가 준비한 크기(" + Units.Capacity + ")를 넘습니다");
            if (Soldiers.Count + type.Count > Soldiers.Capacity)
                throw new InvalidOperationException("병사 수가 최대 인원(max_soldiers_total " + Soldiers.Capacity + ")을 넘습니다");

            FormationPlan plan = FormationPlanner.Initial(centerX, centerZ, heading, type, type.Count, move.DeployDefaultRows);
            byte faction = Faction.FromId(type.Faction);

            int u = Units.Count++;
            Units.TypeIndex[u] = typeIndex;
            Units.FactionOf[u] = faction;
            Units.FirstSoldier[u] = Soldiers.Count;
            Units.SoldierCount[u] = type.Count;
            Units.AliveCount[u] = type.Count;
            Units.PendingAttack[u] = -1;
            Units.AttackTarget[u] = -1;
            Units.Status[u] = UnitStatus.Normal;
            Units.Morale[u] = type.MoraleMax;
            Units.MoraleMax[u] = type.MoraleMax;
            Units.Stamina[u] = type.StaminaMax;
            SetFormation(u, plan);
            InitialStrength[faction] += type.Count;

            SoldierArrays s = Soldiers;
            float settleScale = SettleOffsetScale(type);
            float fwdX = MathF.Sin(heading), fwdZ = MathF.Cos(heading);
            float jitter = Config.Morale.RoutJitterDeg * (MathF.PI / 180f);
            for (int k = 0; k < type.Count; k++)
            {
                int i = s.Count++;
                uint seed = DeterministicRandom.Hash(BattleSeed, (uint)i);

                s.UnitIndex[i] = u;
                s.TypeIndex[i] = typeIndex;
                s.FactionOf[i] = faction;
                s.SlotIndex[i] = k;
                s.Alive[i] = true;
                s.Dead[i] = false;
                s.Fled[i] = false;
                s.Hp[i] = type.Hp;
                s.Seed[i] = seed;

                s.SpeedMul[i] = 1f + type.SpeedVariance * 0.01f * DeterministicRandom.Signed(seed, StreamSpeed);
                s.StartDelay[i] = type.StartDelay * DeterministicRandom.Value01(seed, StreamDelay);
                s.SlotOffX[i] = type.SlotOffset * DeterministicRandom.Signed(seed, StreamOffX);
                s.SlotOffZ[i] = type.SlotOffset * DeterministicRandom.Signed(seed, StreamOffZ);
                float turnTime = Lerp(move.TurnTimeMin, move.TurnTimeMax, DeterministicRandom.Value01(seed, StreamTurn));
                s.TurnRate[i] = MathF.PI / turnTime;
                s.ArriveTol[i] = Lerp(move.ArriveTolMin, move.ArriveTolMax, DeterministicRandom.Value01(seed, StreamArrive));
                s.SettleRand[i] = DeterministicRandom.Value01(seed, StreamSettle);
                s.AtkMul[i] = 1f + Config.Combat.AttackIntervalVarPct * 0.01f * DeterministicRandom.Signed(seed, StreamAttack);
                s.LastStand[i] = DeterministicRandom.Value01(seed, StreamLastStand) < Config.Morale.RoutLastStand;
                s.RoutAngle[i] = jitter * DeterministicRandom.Signed(seed, StreamRout);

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
                s.Target[i] = -1;
                s.LastHitBy[i] = -1;
                s.LastHitTime[i] = -1000f;
            }
            return u;
        }

        // ───────── 명령(틱 밖에서 호출, 다음 틱에 적용) ─────────

        /// <summary>패주·재집결 중이거나 사라진 부대는 명령을 받지 않는다(엑셀 3장 '패주 중 명령').</summary>
        public bool CanCommand(int unit) => Units.Status[unit] == UnitStatus.Normal;

        /// <summary>이동 명령을 예약한다(마지막 명령만 유효). 불가(빨강) 계획은 무시한다.</summary>
        public void OrderMove(int unit, in FormationPlan plan)
        {
            if (!CanCommand(unit) || plan.Status == FormationPlan.StatusInvalid || plan.Columns < 1) return;
            Units.Pending[unit] = plan;
            Units.PendingAttack[unit] = -1;
            Units.HasPending[unit] = true;
        }

        /// <summary>적 부대 공격 명령을 예약한다(엑셀 '적 부대 우클릭 = 공격 이동').</summary>
        public void OrderAttack(int unit, int enemyUnit)
        {
            if (!CanCommand(unit) || enemyUnit < 0 || Units.FactionOf[enemyUnit] == Units.FactionOf[unit]) return;
            Units.PendingAttack[unit] = enemyUnit;
            Units.HasPending[unit] = true;
        }

        // ───────── 틱 ─────────

        public void Tick()
        {
            SoldierArrays s = Soldiers;
            Array.Copy(s.PosX, s.PrevX, s.Count);
            Array.Copy(s.PosZ, s.PrevZ, s.Count);
            Array.Copy(s.Heading, s.PrevHeading, s.Count);

            UpdateSummaries();
            ApplyPendingOrders();
            for (int u = 0; u < Units.Count; u++)
                if (Units.AttackTarget[u] >= 0 && (TickCount + u) % ThinkTicks == 0) FollowAttackTarget(u, false);

            for (int f = 0; f < Faction.Count; f++) Grids[f].Build(s, (byte)f);

            combat.Think();
            movement.Tick();
            separation.Tick();
            combat.Strike();

            for (int u = 0; u < Units.Count; u++)
            {
                if (Units.DeathsThisTick[u] > 0 && Units.Status[u] != UnitStatus.Routing && Units.Columns[u] > 0)
                    Units.AliveCount[u] = Assigner.Reform(s, Units.FirstSoldier[u], Units.SoldierCount[u], Units.Columns[u]);
            }

            morale.Tick();

            Time += TickDt;
            TickCount++;
        }

        void UpdateSummaries()
        {
            SoldierArrays s = Soldiers;
            UnitArrays units = Units;
            for (int u = 0; u < units.Count; u++)
            {
                units.Engaged[u] = false;
                units.Moving[u] = false;
                units.DeathsThisTick[u] = 0;

                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                int n = 0;
                float sx = 0f, sz = 0f;
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    sx += s.PosX[i];
                    sz += s.PosZ[i];
                    n++;
                }
                units.AliveCount[u] = n;
                if (n == 0)
                {
                    units.Radius[u] = 0f;
                    continue;
                }
                float cx = sx / n, cz = sz / n;
                float r2 = 0f;
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    float dx = s.PosX[i] - cx, dz = s.PosZ[i] - cz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 > r2) r2 = d2;
                }
                units.CentroidX[u] = cx;
                units.CentroidZ[u] = cz;
                units.Radius[u] = MathF.Sqrt(r2);
            }
        }

        void ApplyPendingOrders()
        {
            UnitArrays units = Units;
            for (int u = 0; u < units.Count; u++)
            {
                if (!units.HasPending[u]) continue;
                units.HasPending[u] = false;
                if (!CanCommand(u)) continue;

                int target = units.PendingAttack[u];
                units.PendingAttack[u] = -1;
                if (target >= 0)
                {
                    units.AttackTarget[u] = target;
                    FollowAttackTarget(u, true);
                }
                else
                {
                    units.AttackTarget[u] = -1;
                    ApplyOrder(u, units.Pending[u], true);
                }
            }
        }

        /// <summary>
        /// 공격 명령: 목표 부대 앞에 우리 앞줄이 교전 거리로 닿도록 대형 위치를 잡는다.
        /// 목표가 attack_follow_update_m 이상 움직이면 다시 잡는다(처음이 아니면 교전 중인 병사는 그대로 둔다).
        /// </summary>
        void FollowAttackTarget(int u, bool fresh)
        {
            UnitArrays units = Units;
            int t = units.AttackTarget[u];
            if (t < 0 || units.Status[t] == UnitStatus.Gone || units.Status[t] == UnitStatus.Routing || units.AliveCount[t] == 0)
            {
                units.AttackTarget[u] = -1;   // 목표가 무너지면 그 자리에서 멈춘다(추격은 하지 않음)
                return;
            }

            float tx = units.CentroidX[t], tz = units.CentroidZ[t];
            if (!fresh)
            {
                float mx = tx - units.FollowX[u], mz = tz - units.FollowZ[u];
                float update = Config.Move.AttackFollowUpdate;
                if (mx * mx + mz * mz < update * update) return;
            }
            units.FollowX[u] = tx;
            units.FollowZ[u] = tz;

            float dx = tx - units.CentroidX[u], dz = tz - units.CentroidZ[u];
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            float heading = dist > 0.01f ? MathF.Atan2(dx, dz) : units.Heading[u];
            float dirX = MathF.Sin(heading), dirZ = MathF.Cos(heading);

            int cols = Math.Max(1, units.Columns[u]);
            int rows = FormationMath.Rows(units.AliveCount[u], cols);
            float ownHalf = (rows - 1) * 0.5f * units.Gap[u];
            int tRows = FormationMath.Rows(units.AliveCount[t], Math.Max(1, units.Columns[t]));
            float targetHalf = (tRows - 1) * 0.5f * units.Gap[t];
            float back = targetHalf + ownHalf + EngageDistance(TypeOf(u));

            var plan = new FormationPlan
            {
                CenterX = tx - dirX * back,
                CenterZ = tz - dirZ * back,
                Heading = heading,
                Columns = cols,
                Rows = rows,
                Gap = units.Gap[u],
                Status = FormationPlan.StatusOk,
            };
            ApplyOrder(u, plan, fresh);
        }

        /// <summary>
        /// 대형을 바꾸고 병사-슬롯을 다시 짝짓는다.
        /// fresh(플레이어 명령): 모든 병사가 교전을 풀고 출발 지연 뒤 출발한다.
        /// fresh가 아니면(공격 추적): 교전 중인 병사는 그대로 싸우고 나머지는 지연 없이 바로 걷는다.
        /// </summary>
        internal void ApplyOrder(int u, in FormationPlan plan, bool fresh)
        {
            SetFormation(u, plan);
            Units.OrderTime[u] = 0f;

            SoldierArrays s = Soldiers;
            int first = Units.FirstSoldier[u];
            int total = Units.SoldierCount[u];
            Assigner.Assign(s, first, total, plan);

            int count = Units.AliveCount[u];
            float fwdX = MathF.Sin(plan.Heading), fwdZ = MathF.Cos(plan.Heading);
            float moveErr = Config.Move.MovingSlotError;
            for (int i = first; i < first + total; i++)
            {
                if (!s.Alive[i]) continue;
                if (!fresh && s.State[i] == SoldierState.Fighting) continue;
                FormationMath.SlotWorld(s.SlotIndex[i], count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float x, out float z);
                float dx = x + Clamp(s.SlotOffX[i], moveErr) - s.PosX[i];
                float dz = z + Clamp(s.SlotOffZ[i], moveErr) - s.PosZ[i];
                s.OrderDist[i] = MathF.Sqrt(dx * dx + dz * dz);
                s.State[i] = SoldierState.Waiting;
                s.Timer[i] = fresh ? s.StartDelay[i] : 0f;
                if (fresh) s.Target[i] = -1;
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

        // ───────── 공용 계산 ─────────

        /// <summary>교전 거리 = 근접 사거리 × engage_dist_ratio, 단 큐브 폭 + engage_min_extra 이상.</summary>
        public float EngageDistance(UnitType type)
        {
            return MathF.Max(type.MeleeRange * Config.Combat.EngageDistRatio, type.CubeWidth + Config.Combat.EngageMinExtra);
        }

        /// <summary>근접 참여 줄 수: 근접 사거리 ≥ long_spear_range면 melee_rank_long, 아니면 melee_rank_default.</summary>
        public int RankLimit(UnitType type)
        {
            return type.MeleeRange >= Config.Combat.LongSpearRange ? Config.Combat.RanksLong : Config.Combat.RanksDefault;
        }

        /// <summary>동요(임계 ~ 임계 + shaken_range): 공격·방어 배율.</summary>
        public float ShakenMult(int u)
        {
            UnitType type = TypeOf(u);
            return Units.Morale[u] <= type.RoutThreshold + Config.Morale.ShakenRange ? Config.Morale.ShakenMult : 1f;
        }

        public bool IsShaken(int u) => Units.Status[u] == UnitStatus.Normal && ShakenMult(u) < 1f;

        public bool StaminaLow(int u) => Units.Stamina[u] <= TypeOf(u).StaminaMax * Config.Morale.StamLowRatio;

        public bool StaminaZero(int u) => Units.Stamina[u] <= 0f;

        /// <summary>가장 가까운 적 부대(살아 있는 병사가 있는 부대). 없으면 -1.</summary>
        public int NearestEnemyUnit(int u, out float distance)
        {
            int best = -1;
            float bestD2 = float.MaxValue;
            byte enemy = Faction.Enemy(Units.FactionOf[u]);
            for (int v = 0; v < Units.Count; v++)
            {
                if (Units.FactionOf[v] != enemy || Units.AliveCount[v] == 0) continue;
                float dx = Units.CentroidX[v] - Units.CentroidX[u], dz = Units.CentroidZ[v] - Units.CentroidZ[u];
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; best = v; }
            }
            distance = best >= 0 ? MathF.Sqrt(bestD2) : float.MaxValue;
            return best;
        }

        /// <summary>개인 슬롯 오차(±slot_offset)를 정돈 후 오차(±settle_error)로 줄이는 배율.</summary>
        public float SettleOffsetScale(UnitType type)
        {
            if (type.SlotOffset <= 0f) return 0f;
            float k = Config.Move.SettleError / type.SlotOffset;
            return k < 1f ? k : 1f;
        }

        public bool InMap(float x, float z)
        {
            return x >= 0f && x <= Config.Sim.MapWidth && z >= 0f && z <= Config.Sim.MapHeight;
        }

        internal static float Clamp(float v, float limit) => v > limit ? limit : (v < -limit ? -limit : v);

        internal static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
