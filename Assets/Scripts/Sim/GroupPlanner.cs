using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 여러 부대에 한 번에 내리는 이동 명령(엑셀 3장 '다중 선택 이동', 확정 v5.7).
    /// 부대들을 한 대형에 겹쳐 넣지 않고 옆으로 나란히 세운다. 부대 사이 = 관련 부대의 최대 간격 중 가장 큰 값(시작 배치와 같음).
    /// 순서는 지금 위치를 앞줄 선에 투영한 왼쪽→오른쪽 순서를 지켜, 부대끼리 엇갈려 지나가지 않게 한다.
    /// - 드래그: 드래그 선을 각 부대의 지금 폭 비율로 나눠 부대마다 대형 박스 맞춤을 한다.
    /// - 클릭: 지금 모양(열 수·간격) 그대로, 무리 중심에서 클릭 지점을 향해 클릭 지점에 나란히 선다.
    /// 준비 단계에서 배열을 한 번 만들고, 명령·미리보기 때는 할당하지 않는다.
    /// </summary>
    public sealed class GroupPlanner
    {
        readonly BattleSim sim;
        readonly int[] order;
        readonly float[] keys;
        readonly float[] widths;

        public GroupPlanner(BattleSim sim)
        {
            this.sim = sim;
            int cap = sim.Units.Capacity;
            order = new int[cap];
            keys = new float[cap];
            widths = new float[cap];
        }

        /// <summary>
        /// 드래그(앞줄 선 A→B)로 units[0..n)의 대형을 만든다. plans[k]는 units[k]의 대형.
        /// 맵 밖이면 Status = 불가. 부대 하나면 FormationPlanner.FromDrag와 같다.
        /// </summary>
        public void FromDrag(int[] units, int n, float ax, float az, float bx, float bz, FormationPlan[] plans)
        {
            float dx = bx - ax, dz = bz - az;
            float length = MathF.Sqrt(dx * dx + dz * dz);
            float dirX = dx / length, dirZ = dz / length;

            float between = SortAlong(units, n, ax, az, dirX, dirZ);
            float weightSum = 0f;
            for (int k = 0; k < n; k++) weightSum += widths[order[k]];
            float usable = MathF.Max(0.01f * n, length - between * (n - 1));

            float cursor = 0f;
            for (int k = 0; k < n; k++)
            {
                int idx = order[k];
                int u = units[idx];
                UnitType type = sim.TypeOf(u);
                int count = sim.Units.AliveCount[u];
                float share = usable * (weightSum > 0f ? widths[idx] / weightSum : 1f / n);
                float s0 = cursor, s1 = cursor + MathF.Max(share, 0.01f);
                FormationPlan plan = FormationPlanner.FromDrag(ax + dirX * s0, az + dirZ * s0, ax + dirX * s1, az + dirZ * s1, type, count);

                // 한계 보정으로 폭이 달라졌으면 실제 폭으로 이어 붙여 옆 부대와 겹치지 않게 한다
                float actual = (plan.Columns - 1) * plan.Gap;
                float shift = n == 1 ? 0f : (s0 + actual * 0.5f) - (s0 + s1) * 0.5f;
                plan.CenterX += dirX * shift;
                plan.CenterZ += dirZ * shift;
                cursor = s0 + actual + between;
                plans[idx] = plan;
            }
        }

        /// <summary>
        /// 클릭: 무리 중심 → 클릭 지점 방향을 정면으로, 클릭 지점을 지나는 앞뒤 수직선 위에 지금 모양 그대로 나란히 세운다.
        /// </summary>
        public void FromClick(int[] units, int n, float tx, float tz, FormationPlan[] plans)
        {
            UnitArrays ua = sim.Units;
            float gx = 0f, gz = 0f;
            for (int k = 0; k < n; k++)
            {
                gx += ua.CenterX[units[k]];
                gz += ua.CenterZ[units[k]];
            }
            gx /= n;
            gz /= n;
            float hx = tx - gx, hz = tz - gz;
            float heading = hx * hx + hz * hz > 0.0001f ? MathF.Atan2(hx, hz) : ua.Heading[units[0]];
            float rightX = MathF.Cos(heading), rightZ = -MathF.Sin(heading);

            float between = SortAlong(units, n, tx, tz, rightX, rightZ);
            float total = between * (n - 1);
            for (int k = 0; k < n; k++) total += widths[order[k]];

            float cursor = -total * 0.5f;
            for (int k = 0; k < n; k++)
            {
                int idx = order[k];
                int u = units[idx];
                int cols = Math.Max(1, ua.Columns[u]);
                float along = cursor + widths[idx] * 0.5f;
                plans[idx] = new FormationPlan
                {
                    CenterX = tx + rightX * along,
                    CenterZ = tz + rightZ * along,
                    Heading = heading,
                    Columns = cols,
                    Rows = FormationMath.Rows(ua.AliveCount[u], cols),
                    Gap = ua.Gap[u],
                    Status = FormationPlan.StatusOk,
                };
                cursor += widths[idx] + between;
            }
        }

        // 지금 대형 폭을 구하고, 지금 중심을 (ox, oz)에서 (dirX, dirZ) 방향으로 투영한 값으로 정렬한다(삽입 정렬, 부대 수가 적음).
        // 돌려주는 값 = 부대 사이 간격.
        float SortAlong(int[] units, int n, float ox, float oz, float dirX, float dirZ)
        {
            UnitArrays ua = sim.Units;
            float between = 0f;
            for (int k = 0; k < n; k++)
            {
                int u = units[k];
                int cols = Math.Max(1, ua.Columns[u]);
                widths[k] = (cols - 1) * ua.Gap[u];
                keys[k] = (ua.CentroidX[u] - ox) * dirX + (ua.CentroidZ[u] - oz) * dirZ;
                order[k] = k;
                between = MathF.Max(between, sim.TypeOf(u).GapMax);
            }
            for (int a = 1; a < n; a++)
            {
                int cur = order[a];
                int b = a - 1;
                while (b >= 0 && keys[order[b]] > keys[cur])
                {
                    order[b + 1] = order[b];
                    b--;
                }
                order[b + 1] = cur;
            }
            return between;
        }
    }
}
