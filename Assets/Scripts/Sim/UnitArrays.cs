namespace JoseonWar.Sim
{
    /// <summary>
    /// 부대 데이터(종류별 배열). 부대의 병사는 병사 배열에서 FirstSoldier부터 SoldierCount명이 연속으로 놓인다.
    /// 배열 크기는 전투를 만들 때 부대 수로 정한다. 명령은 Pending에 넣었다가 다음 틱 시작에 적용한다(결정론).
    /// </summary>
    public sealed class UnitArrays
    {
        public readonly int Capacity;
        public int Count;

        public readonly int[] TypeIndex;
        public readonly byte[] FactionOf;
        public readonly int[] FirstSoldier;
        public readonly int[] SoldierCount;  // 처음 인원(배열 범위)
        public readonly int[] AliveCount;    // 지금 살아서 맵에 있는 인원(슬롯 계산에 씀)

        // 대형(현재 목표): 중심(대형 전체의 가운데), 정면 방향, 열 수, 간격
        public readonly float[] CenterX;
        public readonly float[] CenterZ;
        public readonly float[] Heading;
        public readonly int[] Columns;
        public readonly float[] Gap;

        // 마지막 명령 이후 지난 시간(초). 병사 뒤처짐 계산에 쓴다.
        public readonly float[] OrderTime;

        // 다음 틱에 적용할 명령(마지막 명령만 유효)
        public readonly bool[] HasPending;
        public readonly FormationPlan[] Pending;
        public readonly int[] PendingAttack;  // -1 = 이동 명령, 0 이상 = 공격할 적 부대
        public readonly int[] AttackTarget;   // 지금 공격 중인 적 부대(-1 = 없음)
        public readonly float[] FollowX;      // 공격 추적: 마지막으로 계산한 목표 부대 위치
        public readonly float[] FollowZ;

        // 상태·사기·스태미나
        public readonly byte[] Status;
        public readonly float[] Morale;
        public readonly float[] MoraleMax;   // 복귀하면 줄어든다
        public readonly float[] Stamina;
        public readonly bool[] Collapsed;    // 사기 0: 복귀 불가
        public readonly int[] RallyCount;
        public readonly float[] RallyTimer;
        public readonly float[] ShockSum;    // 5초 창 안의 충격 합계
        public readonly float[] ShockWindowStart;
        public readonly float[] FlankTimer;  // 측면 피격 사기 감소가 남은 시간
        public readonly float[] RearTimer;

        // 행군 틀(v5.5·v5.7 '정렬 부대 행군'): 정렬된 부대가 지금 모양·방향 그대로 이동할 때 병사가 따라가는 움직이는 대형
        public readonly bool[] Marching;
        public readonly float[] FrameX;
        public readonly float[] FrameZ;
        public readonly float[] FrameHeading;
        public readonly int[] FrameCols;
        public readonly float[] FrameGap;

        // 틱마다 다시 계산하는 요약
        public readonly float[] CentroidX;
        public readonly float[] CentroidZ;
        public readonly float[] Radius;
        public readonly bool[] Engaged;      // 이번 틱에 치거나 맞았음
        public readonly bool[] Moving;       // 이번 틱에 걷는 병사가 있음
        public readonly int[] DeathsThisTick;

        public UnitArrays(int capacity)
        {
            Capacity = capacity;
            TypeIndex = new int[capacity];
            FactionOf = new byte[capacity];
            FirstSoldier = new int[capacity];
            SoldierCount = new int[capacity];
            AliveCount = new int[capacity];
            CenterX = new float[capacity];
            CenterZ = new float[capacity];
            Heading = new float[capacity];
            Columns = new int[capacity];
            Gap = new float[capacity];
            OrderTime = new float[capacity];
            HasPending = new bool[capacity];
            Pending = new FormationPlan[capacity];
            PendingAttack = new int[capacity];
            AttackTarget = new int[capacity];
            FollowX = new float[capacity];
            FollowZ = new float[capacity];
            Status = new byte[capacity];
            Morale = new float[capacity];
            MoraleMax = new float[capacity];
            Stamina = new float[capacity];
            Collapsed = new bool[capacity];
            RallyCount = new int[capacity];
            RallyTimer = new float[capacity];
            ShockSum = new float[capacity];
            ShockWindowStart = new float[capacity];
            FlankTimer = new float[capacity];
            RearTimer = new float[capacity];
            Marching = new bool[capacity];
            FrameX = new float[capacity];
            FrameZ = new float[capacity];
            FrameHeading = new float[capacity];
            FrameCols = new int[capacity];
            FrameGap = new float[capacity];
            CentroidX = new float[capacity];
            CentroidZ = new float[capacity];
            Radius = new float[capacity];
            Engaged = new bool[capacity];
            Moving = new bool[capacity];
            DeathsThisTick = new int[capacity];
        }
    }
}
