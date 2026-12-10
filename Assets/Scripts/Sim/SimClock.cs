namespace JoseonWar.Sim
{
    /// <summary>
    /// 고정 틱 시계. 화면 프레임 시간을 모아 두었다가 틱 간격만큼 쌓일 때마다 틱 1회를 허락한다.
    /// 한 프레임에 허락하는 틱은 상한(ticks_per_frame_max)까지이고, 넘친 시간은 버린다(느린 PC에서 밀림 방지).
    /// Alpha는 마지막 틱 이후 지난 비율(0~1)로, 화면 보간에 쓴다.
    /// </summary>
    public sealed class SimClock
    {
        public readonly float TickHz;
        public readonly float TickDt;
        public readonly int MaxTicksPerFrame;

        double accumulator;

        public float Alpha { get; private set; }

        /// <summary>상한에 걸려 버린 틱 수(누적). 0이 아니면 PC가 틱을 따라가지 못한 적이 있다는 뜻.</summary>
        public long DroppedTicks { get; private set; }

        public SimClock(float tickHz, int maxTicksPerFrame)
        {
            TickHz = tickHz;
            TickDt = 1f / tickHz;
            MaxTicksPerFrame = maxTicksPerFrame;
        }

        /// <summary>프레임 시간(초)을 넣으면 이번 프레임에 돌릴 틱 수를 돌려준다.</summary>
        public int Advance(float frameSeconds)
        {
            if (frameSeconds > 0f) accumulator += frameSeconds;

            int ticks = (int)(accumulator / TickDt);
            accumulator -= ticks * (double)TickDt;

            if (ticks > MaxTicksPerFrame)
            {
                DroppedTicks += ticks - MaxTicksPerFrame;
                ticks = MaxTicksPerFrame;
            }

            float a = (float)(accumulator / TickDt);
            Alpha = a < 0f ? 0f : (a > 1f ? 1f : a);
            return ticks;
        }
    }
}
