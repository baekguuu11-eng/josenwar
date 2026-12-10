using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>시뮬레이션이 쓰는 전역 수치 묶음. Create에서 모든 값을 읽고 검사한다(오류가 있으면 null).</summary>
    public sealed class SimConfig
    {
        public readonly SimSettings Sim;
        public readonly MoveSettings Move;
        public readonly CombatSettings Combat;
        public readonly MoraleSettings Morale;

        SimConfig(SimSettings sim, MoveSettings move, CombatSettings combat, MoraleSettings morale)
        {
            Sim = sim;
            Move = move;
            Combat = combat;
            Morale = morale;
        }

        public static SimConfig Create(GlobalTable g, DataErrors errors)
        {
            int before = errors.Count;
            var config = new SimConfig(new SimSettings(g, errors), new MoveSettings(g, errors),
                new CombatSettings(g, errors), new MoraleSettings(g, errors));
            return errors.Count == before ? config : null;
        }
    }
}
