namespace JoseonWar.Sim
{
    /// <summary>부대 상태(UnitArrays.Status에 byte로 저장). 사기 단계 안정·동요는 사기 값으로 따로 판정한다.</summary>
    public static class UnitStatus
    {
        /// <summary>명령을 받는 보통 상태(안정 또는 동요).</summary>
        public const byte Normal = 0;
        /// <summary>패주 중. 명령 불가.</summary>
        public const byte Routing = 1;
        /// <summary>복귀해서 산개 대형으로 모이는 중. 정돈이 끝나면 Normal.</summary>
        public const byte Regrouping = 2;
        /// <summary>전멸했거나 모두 도주해 맵에 없음.</summary>
        public const byte Gone = 3;
    }
}
