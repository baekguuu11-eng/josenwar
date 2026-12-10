using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 전투 시뮬레이션 본체. Unity에 의존하지 않는다(화면 없이 자동 시뮬도 돌릴 수 있게).
    /// 준비 단계(AddUnit)에서만 할당하고, Tick() 안에서는 new·LINQ·문자열·로그를 쓰지 않는다.
    /// </summary>
    public sealed class BattleSim
    {
        // 개인차 난수의 종류 번호(같은 병사라도 종류마다 다른 값이 나오게)
        const uint StreamSpeed = 1;
        const uint StreamDelay = 2;
        const uint StreamOffX = 3;
        const uint StreamOffZ = 4;

        public readonly SoldierArrays Soldiers;
        public readonly UnitArrays Units;
        public readonly float TickDt;
        public readonly uint BattleSeed;

        readonly UnitTypeTable types;

        public long TickCount { get; private set; }

        public BattleSim(GameData data, int maxUnits, uint battleSeed)
        {
            types = data.Units;
            TickDt = 1f / data.Globals.Get("sim_tick_hz");
            BattleSeed = battleSeed;
            Soldiers = new SoldierArrays(data.Globals.GetInt("max_soldiers_total"));
            Units = new UnitArrays(maxUnits);
        }

        /// <summary>
        /// 부대 하나를 만든다(준비 단계 전용). 인원은 units.csv의 count.
        /// 지금(M1 2단계)은 병사를 모두 부대 중심에 둔다. 대형 배치는 3단계에서 넣는다.
        /// </summary>
        public int AddUnit(int typeIndex, float centerX, float centerZ, float heading)
        {
            UnitType type = types[typeIndex];
            if (Units.Count >= Units.Capacity)
                throw new InvalidOperationException("부대 수가 준비한 크기(" + Units.Capacity + ")를 넘습니다");
            if (Soldiers.Count + type.Count > Soldiers.Capacity)
                throw new InvalidOperationException("병사 수가 최대 인원(max_soldiers_total " + Soldiers.Capacity + ")을 넘습니다");

            int u = Units.Count++;
            Units.TypeIndex[u] = typeIndex;
            Units.FirstSoldier[u] = Soldiers.Count;
            Units.SoldierCount[u] = type.Count;
            Units.CenterX[u] = centerX;
            Units.CenterZ[u] = centerZ;
            Units.Heading[u] = heading;
            Units.Columns[u] = 0;

            SoldierArrays s = Soldiers;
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

                s.PosX[i] = s.PrevX[i] = centerX;
                s.PosZ[i] = s.PrevZ[i] = centerZ;
                s.Heading[i] = s.PrevHeading[i] = heading;
            }
            return u;
        }

        /// <summary>시뮬레이션 1틱. 지금은 이전 위치 저장만 한다(이동은 4단계).</summary>
        public void Tick()
        {
            SoldierArrays s = Soldiers;
            int n = s.Count;
            Array.Copy(s.PosX, s.PrevX, n);
            Array.Copy(s.PosZ, s.PrevZ, n);
            Array.Copy(s.Heading, s.PrevHeading, n);
            TickCount++;
        }
    }
}
