using System.Collections.Generic;

namespace JoseonWar.Data
{
    /// <summary>부대 종류 목록. 번호(Index) = units.csv에 적힌 순서.</summary>
    public sealed class UnitTypeTable
    {
        readonly UnitType[] types;
        readonly Dictionary<string, int> indexById;

        public UnitTypeTable(UnitType[] types)
        {
            this.types = types;
            indexById = new Dictionary<string, int>(types.Length);
            for (int i = 0; i < types.Length; i++)
            {
                types[i].Index = i;
                indexById[types[i].UnitId] = i;
            }
        }

        public int Count => types.Length;

        public UnitType this[int index] => types[index];

        /// <summary>unit_id로 번호를 찾는다. 없으면 -1. 시작 단계에서만 쓴다.</summary>
        public int IndexOf(string unitId)
        {
            return unitId != null && indexById.TryGetValue(unitId, out int i) ? i : -1;
        }
    }
}
