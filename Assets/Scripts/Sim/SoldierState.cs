namespace JoseonWar.Sim
{
    /// <summary>병사 이동 상태(SoldierArrays.State에 byte로 저장).</summary>
    public static class SoldierState
    {
        /// <summary>자리에 정돈되어 서 있음.</summary>
        public const byte Idle = 0;
        /// <summary>명령을 받고 출발 지연(start_delay) 동안 몸만 돌림.</summary>
        public const byte Waiting = 1;
        /// <summary>슬롯을 향해 걷는 중(슬롯 오차 ±moving_slot_error, 뒤처짐 보정).</summary>
        public const byte Moving = 2;
        /// <summary>도착했고 정돈 시작을 기다림(settle_delay, 앞줄부터).</summary>
        public const byte Arrived = 3;
        /// <summary>정확한 자리(오차 ±settle_error)로 맞추는 중.</summary>
        public const byte Settling = 4;
    }
}
