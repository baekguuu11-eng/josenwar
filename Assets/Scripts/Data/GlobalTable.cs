using System.Collections.Generic;

namespace JoseonWar.Data
{
    /// <summary>
    /// globals.csv의 공통 수치(code → value). 엑셀 '전역 수치' 시트와 같다.
    /// 시뮬레이션은 시작할 때 필요한 값을 자기 필드로 옮겨 두고, 틱 안에서는 여기를 조회하지 않는다.
    /// </summary>
    public sealed class GlobalTable
    {
        readonly Dictionary<string, float> values;

        public GlobalTable(Dictionary<string, float> values)
        {
            this.values = values;
        }

        public int Count => values.Count;

        public bool Has(string code) => values.ContainsKey(code);

        /// <summary>값을 돌려준다. 필수 코드는 로더가 미리 검사하므로 여기서 없을 일은 없다.</summary>
        public float Get(string code)
        {
            if (!values.TryGetValue(code, out float v))
                throw new KeyNotFoundException("globals.csv에 '" + code + "'가 없습니다. GlobalTableLoader의 필수 목록에 추가하세요");
            return v;
        }

        public int GetInt(string code) => (int)Get(code);
    }
}
