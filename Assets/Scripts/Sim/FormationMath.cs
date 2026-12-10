using System;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 슬롯 위치 계산(기술 설계: 슬롯을 저장하지 않고 부대 중심 + 방향 + (열, 줄)로 계산).
    /// 슬롯 0 = 앞줄 왼쪽, 한 줄에 columns칸. 줄마다 가운데 정렬이라 마지막 줄은 가운데부터 채워진다.
    /// 앞뒤 줄 간격도 좌우 간격(gap)과 같게 둔다(간격 하나로 대형의 촘촘함을 나타냄).
    /// 방향 h: 정면 = (sin h, cos h), 오른쪽 = (cos h, -sin h).
    /// </summary>
    public static class FormationMath
    {
        public static int Rows(int count, int columns)
        {
            return columns <= 0 ? 0 : (count + columns - 1) / columns;
        }

        /// <summary>부대 중심 기준 로컬 좌표. lx = 오른쪽(+), lz = 정면(+).</summary>
        public static void SlotLocal(int slot, int count, int columns, float gap, out float lx, out float lz)
        {
            int rows = Rows(count, columns);
            int row = slot / columns;
            int col = slot - row * columns;
            int inRow = row == rows - 1 ? count - row * columns : columns;
            lx = (col - (inRow - 1) * 0.5f) * gap;
            lz = ((rows - 1) * 0.5f - row) * gap;
        }

        /// <summary>월드 (x, z). fwdX/fwdZ는 정면 단위 벡터(sin h, cos h).</summary>
        public static void SlotWorld(int slot, int count, int columns, float gap,
            float centerX, float centerZ, float fwdX, float fwdZ, out float x, out float z)
        {
            SlotLocal(slot, count, columns, gap, out float lx, out float lz);
            // 오른쪽 = (fwdZ, -fwdX)
            x = centerX + lx * fwdZ + lz * fwdX;
            z = centerZ - lx * fwdX + lz * fwdZ;
        }

        /// <summary>방향 차이를 -π~π로.</summary>
        public static float WrapAngle(float a)
        {
            const float TwoPi = 2f * MathF.PI;
            a %= TwoPi;
            if (a > MathF.PI) a -= TwoPi;
            else if (a < -MathF.PI) a += TwoPi;
            return a;
        }

        /// <summary>현재 방향을 목표 방향으로 최대 maxStep(라디안)만큼 돌린다.</summary>
        public static float TurnToward(float current, float target, float maxStep)
        {
            float diff = WrapAngle(target - current);
            if (diff > maxStep) diff = maxStep;
            else if (diff < -maxStep) diff = -maxStep;
            return WrapAngle(current + diff);
        }
    }
}
