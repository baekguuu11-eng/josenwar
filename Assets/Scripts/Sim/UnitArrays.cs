namespace JoseonWar.Sim
{
    /// <summary>
    /// 부대 데이터(종류별 배열). 부대의 병사는 병사 배열에서 FirstSoldier부터 SoldierCount명이 연속으로 놓인다.
    /// 배열 크기는 전투를 만들 때 부대 수로 정한다. 이동 명령은 Pending에 넣었다가 다음 틱 시작에 적용한다(결정론).
    /// </summary>
    public sealed class UnitArrays
    {
        public readonly int Capacity;
        public int Count;

        public readonly int[] TypeIndex;
        public readonly int[] FirstSoldier;
        public readonly int[] SoldierCount;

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

        public UnitArrays(int capacity)
        {
            Capacity = capacity;
            TypeIndex = new int[capacity];
            FirstSoldier = new int[capacity];
            SoldierCount = new int[capacity];
            CenterX = new float[capacity];
            CenterZ = new float[capacity];
            Heading = new float[capacity];
            Columns = new int[capacity];
            Gap = new float[capacity];
            OrderTime = new float[capacity];
            HasPending = new bool[capacity];
            Pending = new FormationPlan[capacity];
        }
    }
}
