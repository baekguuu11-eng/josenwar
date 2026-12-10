namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사 데이터(종류별 배열). 병사 하나 = 모든 배열의 같은 번호.
    /// 배열은 시작할 때 최대 인원(max_soldiers_total)으로 한 번만 만든다.
    /// 좌표는 (x, z) 평면, 방향(Heading)은 라디안이며 0 = +z, 시계 방향(위에서 볼 때)으로 증가한다.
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

        // 소속
        public readonly int[] UnitIndex;
        public readonly int[] TypeIndex;
        public readonly int[] SlotIndex;   // 부대 안 자리 번호(0 = 앞줄 왼쪽)
        public readonly bool[] Alive;

        // 개인차: 시작할 때 한 번만 뽑아 저장한다
        public readonly uint[] Seed;
        public readonly float[] SpeedMul;    // 1 ± speed_variance%
        public readonly float[] StartDelay;  // 0 ~ start_delay 초
        public readonly float[] SlotOffX;    // ± slot_offset m
        public readonly float[] SlotOffZ;
        public readonly float[] TurnRate;    // 라디안/초 = π ÷ (turn_time_min ~ max)
        public readonly float[] ArriveTol;   // arrive_tol_min ~ max m
        public readonly float[] SettleRand;  // 0~1, 정돈 시작 시간차에 섞는 개인 값

        // 이동 상태(SoldierState)와 상태별 남은 시간
        public readonly byte[] State;
        public readonly float[] Timer;
        public readonly float[] OrderDist;   // 명령 받았을 때 슬롯까지 거리(뒤처짐 계산용)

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
            SlotIndex = new int[capacity];
            Alive = new bool[capacity];
            Seed = new uint[capacity];
            SpeedMul = new float[capacity];
            StartDelay = new float[capacity];
            SlotOffX = new float[capacity];
            SlotOffZ = new float[capacity];
            TurnRate = new float[capacity];
            ArriveTol = new float[capacity];
            SettleRand = new float[capacity];
            State = new byte[capacity];
            Timer = new float[capacity];
            OrderDist = new float[capacity];
        }
    }
}
