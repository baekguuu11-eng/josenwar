namespace JoseonWar.Sim
{
    /// <summary>
    /// 병사와 슬롯을 짝짓는다. 살아 있는 병사만 대상이며 슬롯 수 = 부대의 AliveCount.
    /// Assign(명령 때, 엑셀 2장 '병사 배정': 1회 정렬 + 교차 쌍 교환):
    ///   1) 새 정면 방향으로 앞에 있는 병사부터 줄을 채운다 → 뒤로 돌면 뒷줄이 새 앞줄이 된다(확정 규칙).
    ///   2) 줄 안에서는 왼쪽부터. 3) 이웃 슬롯 둘을 바꿔 이동 거리 제곱 합이 줄면 바꾼다.
    /// Reform(사망 뒤, 엑셀 2장 '재편성'): 빈 자리는 같은 열 뒷사람이 채우고, 남는 빈 자리는 뒤에서부터 당겨 번호를 다시 매긴다.
    /// 작업 배열은 처음에 최대 인원으로 만들어 두고 다시 할당하지 않는다.
    /// </summary>
    public sealed class SlotAssigner
    {
        const int SwapPasses = 2;

        readonly int[] order;   // order[k] = 슬롯 k의 병사 번호(-1 = 빈 자리)
        readonly float[] key;   // 병사 번호별 정렬 기준값

        public SlotAssigner(int capacity)
        {
            order = new int[capacity];
            key = new float[capacity];
        }

        public void Assign(SoldierArrays s, int first, int total, in FormationPlan plan)
        {
            int count = 0;
            for (int i = first; i < first + total; i++) if (s.Alive[i]) order[count++] = i;
            if (count == 0) return;

            float fwdX = System.MathF.Sin(plan.Heading), fwdZ = System.MathF.Cos(plan.Heading);
            int cols = plan.Columns;

            // 1) 앞쪽(정면 방향 투영이 큰) 병사부터
            for (int k = 0; k < count; k++)
            {
                int i = order[k];
                key[i] = -((s.PosX[i] - plan.CenterX) * fwdX + (s.PosZ[i] - plan.CenterZ) * fwdZ);
            }
            SortByKey(0, count);

            // 2) 줄마다 왼쪽(오른쪽 방향 투영이 작은)부터
            for (int k = 0; k < count; k++)
            {
                int i = order[k];
                key[i] = (s.PosX[i] - plan.CenterX) * fwdZ - (s.PosZ[i] - plan.CenterZ) * fwdX;
            }
            for (int rowStart = 0; rowStart < count; rowStart += cols)
            {
                int rowEnd = rowStart + cols < count ? rowStart + cols : count;
                SortByKey(rowStart, rowEnd);
            }

            // 3) 이웃 쌍 교환
            for (int pass = 0; pass < SwapPasses; pass++)
            {
                for (int k = 0; k < count; k++)
                {
                    int right = k + 1;
                    if (right < count && right / cols == k / cols) TrySwap(s, k, right, count, plan, fwdX, fwdZ);
                    int behind = k + cols;
                    if (behind < count) TrySwap(s, k, behind, count, plan, fwdX, fwdZ);
                }
            }

            for (int k = 0; k < count; k++) s.SlotIndex[order[k]] = k;
        }

        /// <summary>사망·도주로 빈 슬롯을 메운다. 반환값 = 살아 있는 인원(새 슬롯 수).</summary>
        public int Reform(SoldierArrays s, int first, int total, int columns)
        {
            for (int k = 0; k < total; k++) order[k] = -1;
            int maxSlot = 0;
            for (int i = first; i < first + total; i++)
            {
                if (!s.Alive[i]) continue;
                int slot = s.SlotIndex[i];
                if (slot < 0 || slot >= total || order[slot] >= 0) slot = FirstFree(total);   // 방어: 겹치면 빈 곳으로
                order[slot] = i;
                if (slot + 1 > maxSlot) maxSlot = slot + 1;
            }

            // 같은 열 뒷사람이 앞의 빈 자리로
            for (int k = 0; k < maxSlot; k++)
            {
                if (order[k] >= 0) continue;
                for (int b = k + columns; b < maxSlot; b += columns)
                {
                    if (order[b] < 0) continue;
                    order[k] = order[b];
                    order[b] = -1;
                    break;
                }
            }

            // 남은 빈 자리를 없애며 번호를 다시 매긴다(순서 유지)
            int n = 0;
            for (int k = 0; k < maxSlot; k++)
            {
                if (order[k] < 0) continue;
                s.SlotIndex[order[k]] = n++;
            }
            return n;
        }

        int FirstFree(int total)
        {
            for (int k = 0; k < total; k++) if (order[k] < 0) return k;
            return 0;
        }

        void TrySwap(SoldierArrays s, int slotA, int slotB, int count, in FormationPlan plan, float fwdX, float fwdZ)
        {
            FormationMath.SlotWorld(slotA, count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float ax, out float az);
            FormationMath.SlotWorld(slotB, count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float bx, out float bz);
            int a = order[slotA], b = order[slotB];
            float now = Dist2(s, a, ax, az) + Dist2(s, b, bx, bz);
            float swapped = Dist2(s, a, bx, bz) + Dist2(s, b, ax, az);
            if (swapped < now - 0.0001f)
            {
                order[slotA] = b;
                order[slotB] = a;
            }
        }

        static float Dist2(SoldierArrays s, int i, float x, float z)
        {
            float dx = s.PosX[i] - x, dz = s.PosZ[i] - z;
            return dx * dx + dz * dz;
        }

        // 삽입 정렬(부대 하나는 수십~수백 명이라 충분히 빠르고 할당이 없다). 같은 값이면 병사 번호 순(결정론).
        void SortByKey(int start, int end)
        {
            for (int a = start + 1; a < end; a++)
            {
                int item = order[a];
                float k = key[item];
                int b = a - 1;
                while (b >= start && (key[order[b]] > k || (key[order[b]] == k && order[b] > item)))
                {
                    order[b + 1] = order[b];
                    b--;
                }
                order[b + 1] = item;
            }
        }
    }
}
