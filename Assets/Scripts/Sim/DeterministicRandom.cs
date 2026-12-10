namespace JoseonWar.Sim
{
    /// <summary>
    /// 결정론적 난수. 상태를 갖지 않고 (시드, 번호)를 해시해서 값을 만든다.
    /// 같은 전투 시드·같은 병사 번호면 어느 PC·어느 순서로 계산해도 같은 값이 나온다.
    /// </summary>
    public static class DeterministicRandom
    {
        /// <summary>32비트 정수 해시(lowbias32).</summary>
        public static uint Hash(uint x)
        {
            x ^= x >> 16;
            x *= 0x7feb352dU;
            x ^= x >> 15;
            x *= 0x846ca68bU;
            x ^= x >> 16;
            return x;
        }

        public static uint Hash(uint a, uint b)
        {
            return Hash(a ^ Hash(b + 0x9e3779b9U));
        }

        /// <summary>0 이상 1 미만.</summary>
        public static float Value01(uint seed, uint stream)
        {
            return (Hash(seed, stream) >> 8) * (1f / 16777216f);
        }

        /// <summary>-1 이상 1 미만.</summary>
        public static float Signed(uint seed, uint stream)
        {
            return Value01(seed, stream) * 2f - 1f;
        }
    }
}
