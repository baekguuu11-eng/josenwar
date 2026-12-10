namespace JoseonWar.Sim
{
    /// <summary>진영 번호. units.csv의 faction 글자를 시작할 때 이 번호로 바꾼다.</summary>
    public static class Faction
    {
        public const byte Joseon = 0;
        public const byte Japan = 1;
        public const int Count = 2;

        /// <summary>승패 결과: 아직 없음 / 무승부.</summary>
        public const byte None = 255;
        public const byte Draw = 254;

        public static byte FromId(string faction) => faction == "japan" ? Japan : Joseon;

        public static byte Enemy(byte faction) => faction == Joseon ? Japan : Joseon;
    }
}
