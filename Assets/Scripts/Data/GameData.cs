namespace JoseonWar.Data
{
    /// <summary>시작할 때 한 번 읽은 게임 데이터 묶음. 이후 바꾸지 않는다.</summary>
    public sealed class GameData
    {
        public readonly UnitTypeTable Units;
        public readonly GlobalTable Globals;

        public GameData(UnitTypeTable units, GlobalTable globals)
        {
            Units = units;
            Globals = globals;
        }
    }
}
