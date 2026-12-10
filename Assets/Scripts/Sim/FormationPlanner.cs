using System;
using JoseonWar.Data;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 명령에서 대형을 계산한다(엑셀 확정 규칙 '대형 입력').
    /// 드래그: 폭 ÷ 기본 간격 = 칸 수, 줄 수 = 올림, 간격은 박스를 꽉 채우도록 조정, 정면은 드래그 방향의 왼쪽.
    /// 한계 보정(제안): 최대 줄 수를 넘으면 폭을 넓히고, 최대 간격을 넘으면 박스를 줄인다 → 노랑.
    /// </summary>
    public static class FormationPlanner
    {
        /// <summary>우클릭 드래그(앞줄 선 A→B)로 대형을 만든다. 폭이 0에 가까우면 호출하지 않는다.</summary>
        public static FormationPlan FromDrag(float ax, float az, float bx, float bz, UnitType type, int count)
        {
            float dx = bx - ax, dz = bz - az;
            float width = MathF.Sqrt(dx * dx + dz * dz);
            float dirX = dx / width, dirZ = dz / width;

            var plan = new FormationPlan
            {
                // 오른쪽 = 드래그 방향 → 정면 = 드래그 방향의 왼쪽
                Heading = MathF.Atan2(-dirZ, dirX),
                Status = FormationPlan.StatusOk,
            };

            int cols = (int)MathF.Floor(width / type.GapBase) + 1;
            if (cols > count) cols = count;
            if (cols < 1) cols = 1;
            float gap = cols > 1 ? width / (cols - 1) : type.GapBase;
            int rows = FormationMath.Rows(count, cols);

            if (rows > type.MaxRows)
            {
                cols = (count + type.MaxRows - 1) / type.MaxRows;
                rows = FormationMath.Rows(count, cols);
                gap = type.GapBase;
                plan.Status = FormationPlan.StatusAdjusted;
            }
            if (gap > type.GapMax) { gap = type.GapMax; plan.Status = FormationPlan.StatusAdjusted; }
            if (gap < type.GapMin) { gap = type.GapMin; plan.Status = FormationPlan.StatusAdjusted; }

            plan.Columns = cols;
            plan.Rows = rows;
            plan.Gap = gap;

            // 앞줄 가운데 = 드래그 선의 가운데, 대형 중심은 거기서 (줄 수 - 1)/2 × 간격만큼 뒤
            float fwdX = MathF.Sin(plan.Heading), fwdZ = MathF.Cos(plan.Heading);
            float back = (rows - 1) * 0.5f * gap;
            plan.CenterX = (ax + bx) * 0.5f - fwdX * back;
            plan.CenterZ = (az + bz) * 0.5f - fwdZ * back;
            return plan;
        }

        /// <summary>우클릭(클릭): 지금 대형(열 수·간격)을 유지하고, 그 지점을 향해 방향을 바꿔 이동한다.</summary>
        public static FormationPlan FromClick(float targetX, float targetZ, float fromX, float fromZ,
            float currentHeading, int columns, float gap, int count)
        {
            float dx = targetX - fromX, dz = targetZ - fromZ;
            float heading = dx * dx + dz * dz > 0.0001f ? MathF.Atan2(dx, dz) : currentHeading;
            return new FormationPlan
            {
                CenterX = targetX,
                CenterZ = targetZ,
                Heading = heading,
                Columns = columns,
                Rows = FormationMath.Rows(count, columns),
                Gap = gap,
                Status = FormationPlan.StatusOk,
            };
        }

        /// <summary>전투 시작 대형: deploy_default_rows줄(부대 최대 줄 수 이하), 기본 간격.</summary>
        public static FormationPlan Initial(float centerX, float centerZ, float heading, UnitType type, int count, int defaultRows)
        {
            int rows = Math.Min(defaultRows, type.MaxRows);
            if (rows < 1) rows = 1;
            int cols = (count + rows - 1) / rows;
            return new FormationPlan
            {
                CenterX = centerX,
                CenterZ = centerZ,
                Heading = heading,
                Columns = cols,
                Rows = FormationMath.Rows(count, cols),
                Gap = type.GapBase,
                Status = FormationPlan.StatusOk,
            };
        }
    }
}
