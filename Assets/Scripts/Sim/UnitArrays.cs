namespace JoseonWar.Sim
{
    /// <summary>
    /// 부대 데이터(종류별 배열). 부대의 병사는 병사 배열에서 FirstSoldier부터 SoldierCount명이 연속으로 놓인다.
    /// 배열 크기는 전투를 만들 때 부대 수로 정한다.
    /// </summary>
    public sealed class UnitArrays
    {
        public readonly int Capacity;
        public int Count;

        public readonly int[] TypeIndex;
        public readonly int[] FirstSoldier;
        public readonly int[] SoldierCount;

        // 대형: 중심(앞줄 가운데가 아니라 대형 전체의 가운데), 정면 방향, 열 수
        public readonly float[] CenterX;
        public readonly float[] CenterZ;
        public readonly float[] Heading;
        public readonly int[] Columns;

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
        }
    }
}
