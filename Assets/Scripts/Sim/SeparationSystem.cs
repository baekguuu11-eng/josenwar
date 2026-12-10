using System;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사 분리(엑셀 v5 '병사 분리', 확정): 반경(큐브 폭 + separation_pad) 안에 겹친 병사끼리 서로 밀어낸다.
    /// 아군·적군 모두 대상, 시체·도주 병사는 제외. 한 틱에 최대 separation_max_step만큼만 밀린다.
    /// 밀어낼 양을 먼저 모두 계산한 뒤 한꺼번에 적용해서 병사 순서와 무관하게 같은 결과가 나온다(결정론).
    /// </summary>
    public sealed class SeparationSystem
    {
        readonly BattleSim sim;

        public SeparationSystem(BattleSim sim)
        {
            this.sim = sim;
        }

        public void Tick()
        {
            SoldierArrays s = sim.Soldiers;
            MoveSettings move = sim.Config.Move;
            float pad = move.SeparationPad;
            float maxStep = move.SeparationMaxStep;
            int n = s.Count;

            for (int i = 0; i < n; i++)
            {
                s.PushX[i] = 0f;
                s.PushZ[i] = 0f;
                if (!s.Alive[i]) continue;

                float ri = sim.Types[s.TypeIndex[i]].CubeWidth + pad;
                float x = s.PosX[i], z = s.PosZ[i];
                for (int f = 0; f < Faction.Count; f++)
                {
                    SpatialGrid grid = sim.Grids[f];
                    int cx = grid.CellX(x), cz = grid.CellZ(z);
                    int x0 = Math.Max(0, cx - 1), x1 = Math.Min(grid.CellsX - 1, cx + 1);
                    int z0 = Math.Max(0, cz - 1), z1 = Math.Min(grid.CellsZ - 1, cz + 1);
                    for (int gz = z0; gz <= z1; gz++)
                    {
                        for (int gx = x0; gx <= x1; gx++)
                        {
                            grid.Range(gx, gz, out int start, out int end);
                            for (int k = start; k < end; k++)
                            {
                                int j = grid.Item(k);
                                if (j == i || !s.Alive[j]) continue;
                                float rj = sim.Types[s.TypeIndex[j]].CubeWidth + pad;
                                float r = (ri + rj) * 0.5f;
                                float dx = x - s.PosX[j], dz = z - s.PosZ[j];
                                float d2 = dx * dx + dz * dz;
                                if (d2 >= r * r) continue;

                                float d = MathF.Sqrt(d2);
                                float push = (r - d) * 0.5f;
                                if (d > 0.0001f)
                                {
                                    s.PushX[i] += dx / d * push;
                                    s.PushZ[i] += dz / d * push;
                                }
                                else
                                {
                                    // 완전히 겹치면 번호 순서로 좌우를 정한다
                                    s.PushX[i] += i < j ? -push : push;
                                }
                            }
                        }
                    }
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (!s.Alive[i]) continue;
                float px = s.PushX[i], pz = s.PushZ[i];
                float len2 = px * px + pz * pz;
                if (len2 == 0f) continue;
                if (len2 > maxStep * maxStep)
                {
                    float k = maxStep / MathF.Sqrt(len2);
                    px *= k;
                    pz *= k;
                }
                s.PosX[i] += px;
                s.PosZ[i] += pz;
            }
        }
    }
}
