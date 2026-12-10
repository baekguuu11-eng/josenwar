namespace JoseonWar.Sim
{
    /// <summary>이동 명령 하나가 만들 대형(중심·방향·열 수·간격)과 미리보기 상태.</summary>
    public struct FormationPlan
    {
        public const byte StatusOk = 0;        // 초록
        public const byte StatusAdjusted = 1;  // 노랑: 한계 보정으로 폭이 바뀜
        public const byte StatusInvalid = 2;   // 빨강: 명령 불가(맵 밖 등)

        public float CenterX;
        public float CenterZ;
        public float Heading;
        public int Columns;
        public int Rows;
        public float Gap;
        public byte Status;
    }
}
