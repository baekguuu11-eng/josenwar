using System;

namespace JoseonWar.Sim
{
    /// <summary>
    /// 진영별 병사 격자(기술 설계: 병사용 격자, 틱마다 카운팅 정렬로 다시 만듦). 칸 크기는 grid_cell_soldier.
    /// 살아 있고 맵에 있는 병사만 넣는다(시체·도주 병사 제외). 맵 밖 좌표는 가장자리 칸에 넣는다.
    /// 배열은 시작할 때 한 번 만들고 다시 할당하지 않는다.
    /// </summary>
    public sealed class SpatialGrid
    {
        public readonly float CellSize;
        public readonly int CellsX;
        public readonly int CellsZ;

        readonly float invCell;
        readonly int[] cellStart;   // 칸 c의 병사는 items[cellStart[c] .. cellStart[c+1])
        readonly int[] cursor;
        readonly int[] items;
        readonly int[] cellOf;      // 병사 번호 → 칸(이번 빌드에서 들어간 병사만 유효)

        public SpatialGrid(float mapWidth, float mapHeight, float cellSize, int soldierCapacity)
        {
            CellSize = cellSize;
            invCell = 1f / cellSize;
            CellsX = Math.Max(1, (int)MathF.Ceiling(mapWidth / cellSize));
            CellsZ = Math.Max(1, (int)MathF.Ceiling(mapHeight / cellSize));
            int cells = CellsX * CellsZ;
            cellStart = new int[cells + 1];
            cursor = new int[cells];
            items = new int[soldierCapacity];
            cellOf = new int[soldierCapacity];
        }

        public int CellX(float x)
        {
            int c = (int)(x * invCell);
            return c < 0 ? 0 : (c >= CellsX ? CellsX - 1 : c);
        }

        public int CellZ(float z)
        {
            int c = (int)(z * invCell);
            return c < 0 ? 0 : (c >= CellsZ ? CellsZ - 1 : c);
        }

        public void Build(SoldierArrays s, byte faction)
        {
            Array.Clear(cellStart, 0, cellStart.Length);
            int n = s.Count;
            for (int i = 0; i < n; i++)
            {
                if (!s.Alive[i] || s.FactionOf[i] != faction) continue;
                int c = CellZ(s.PosZ[i]) * CellsX + CellX(s.PosX[i]);
                cellOf[i] = c;
                cellStart[c + 1]++;
            }
            for (int c = 0; c < cursor.Length; c++)
            {
                cellStart[c + 1] += cellStart[c];
                cursor[c] = cellStart[c];
            }
            for (int i = 0; i < n; i++)
            {
                if (!s.Alive[i] || s.FactionOf[i] != faction) continue;
                items[cursor[cellOf[i]]++] = i;
            }
        }

        /// <summary>칸 (cx, cz)의 병사 범위. items[start..end).</summary>
        public void Range(int cx, int cz, out int start, out int end)
        {
            int c = cz * CellsX + cx;
            start = cellStart[c];
            end = cellStart[c + 1];
        }

        public int Item(int k) => items[k];
    }
}
