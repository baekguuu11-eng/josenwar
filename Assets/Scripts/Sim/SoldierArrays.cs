namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사 데이터(종류별 배열). 병사 하나 = 모든 배열의 같은 번호.
    /// 배열은 시작할 때 최대 인원(max_soldiers_total)으로 한 번만 만든다.
    /// 좌표는 (x, z) 평면, 방향(Heading)은 라디안이며 0 = +z, 시계 방향(위에서 볼 때)으로 증가한다.
    /// 살아 있음(Alive) = 계산 대상. 사망(Dead)은 시체로 남아 그리기만 하고, 도주(Fled)는 맵 밖으로 나가 사라진 병사다.
    /// </summary>
    public sealed class SoldierArrays
    {
        public readonly int Capacity;
        public int Count;

        // 위치·방향: 현재 틱과 이전 틱(화면 보간용)
        public readonly float[] PosX;
        public readonly float[] PosZ;
        public readonly float[] PrevX;
        public readonly float[] PrevZ;
        public readonly float[] Heading;
        public readonly float[] PrevHeading;

        // 소속·생존
        public readonly int[] UnitIndex;
        public readonly int[] TypeIndex;
        public readonly byte[] FactionOf;
        public readonly int[] SlotIndex;   // 부대 안 자리 번호(0 = 앞줄 왼쪽)
        public readonly bool[] Alive;
        public readonly bool[] Dead;
        public readonly bool[] Fled;
        public readonly float[] Hp;

        // 개인차: 시작할 때 한 번만 뽑아 저장한다
        public readonly uint[] Seed;
        public readonly float[] SpeedMul;    // 1 ± speed_variance%
        public readonly float[] StartDelay;  // 0 ~ start_delay 초
        public readonly float[] SlotOffX;    // ± slot_offset m
        public readonly float[] SlotOffZ;
        public readonly float[] TurnRate;    // 라디안/초 = π ÷ (turn_time_min ~ max)
        public readonly float[] ArriveTol;   // arrive_tol_min ~ max m
        public readonly float[] SettleRand;  // 0~1, 정돈 시작 시간차에 섞는 개인 값
        public readonly float[] AtkMul;      // 공격 주기 배율 1 ± attack_interval_var%
        public readonly bool[] LastStand;    // 부대가 패주해도 남아 싸우는 병사(rout_last_stand 비율)
        public readonly float[] RoutAngle;   // 패주 방향 흩어짐(라디안)

        // 행동 상태
        public readonly byte[] State;
        public readonly float[] Timer;
        public readonly float[] OrderDist;   // 명령 받았을 때 슬롯까지 거리(뒤처짐 계산용)

        // 교전
        public readonly int[] Target;        // 목표 병사 번호(-1 = 없음)
        public readonly float[] TargetSince; // 목표를 정한 시각(target_hold_sec 판정)
        public readonly float[] AttackTimer; // 다음 타격까지 남은 시간
        public readonly int[] LastHitBy;     // 마지막으로 나를 친 병사(-1 = 없음)
        public readonly float[] LastHitTime;

        // 분리용 작업 배열(틱마다 덮어씀)
        public readonly float[] PushX;
        public readonly float[] PushZ;

        public SoldierArrays(int capacity)
        {
            Capacity = capacity;
            PosX = new float[capacity];
            PosZ = new float[capacity];
            PrevX = new float[capacity];
            PrevZ = new float[capacity];
            Heading = new float[capacity];
            PrevHeading = new float[capacity];
            UnitIndex = new int[capacity];
            TypeIndex = new int[capacity];
            FactionOf = new byte[capacity];
            SlotIndex = new int[capacity];
            Alive = new bool[capacity];
            Dead = new bool[capacity];
            Fled = new bool[capacity];
            Hp = new float[capacity];
            Seed = new uint[capacity];
            SpeedMul = new float[capacity];
            StartDelay = new float[capacity];
            SlotOffX = new float[capacity];
            SlotOffZ = new float[capacity];
            TurnRate = new float[capacity];
            ArriveTol = new float[capacity];
            SettleRand = new float[capacity];
            AtkMul = new float[capacity];
            LastStand = new bool[capacity];
            RoutAngle = new float[capacity];
            State = new byte[capacity];
            Timer = new float[capacity];
            OrderDist = new float[capacity];
            Target = new int[capacity];
            TargetSince = new float[capacity];
            AttackTimer = new float[capacity];
            LastHitBy = new int[capacity];
            LastHitTime = new float[capacity];
            PushX = new float[capacity];
            PushZ = new float[capacity];
        }
    }
}
