using System;
using System.Collections.Generic;
using System.Globalization;

namespace JoseonWar.Data
{
    /// <summary>
    /// globals.csv의 공통 수치(code → value). 엑셀 '전역 수치' 시트와 같다.
    /// 각 설정 묶음(SimSettings, MoveSettings 등)이 Read로 필요한 값을 꺼내며 범위를 검사한다.
    /// 시뮬레이션은 시작할 때 값을 자기 필드로 옮겨 두고, 틱 안에서는 여기를 조회하지 않는다.
    /// </summary>
    public sealed class GlobalTable
    {
        public const string FileName = "globals.csv";

        readonly Dictionary<string, float> values;
        readonly Dictionary<string, int> lines;

        public GlobalTable(Dictionary<string, float> values, Dictionary<string, int> lines)
        {
            this.values = values;
            this.lines = lines;
        }

        public int Count => values.Count;

        public bool Has(string code) => values.ContainsKey(code);

        /// <summary>
        /// 값을 읽고 허용 범위를 검사한다. 없거나 범위 밖이면 errors에 쌓고 min을 돌려준다(이후 전투는 시작하지 않음).
        /// 범위는 게임 수치가 아니라 입력 실수를 잡는 한계다.
        /// </summary>
        public float Read(string code, float min, float max, DataErrors errors)
        {
            if (!values.TryGetValue(code, out float v))
            {
                errors.Add(FileName, 0, code, "필요한 코드가 없습니다(엑셀 전역 수치에서 CSV로 다시 내보내세요)");
                return min;
            }
            if (v < min || v > max)
            {
                errors.Add(FileName, LineOf(code), code, "값 " + Fmt(v) + "이(가) 허용 범위 " + Fmt(min) + "~" + Fmt(max) + " 밖입니다");
                return min;
            }
            return v;
        }

        public int ReadInt(string code, int min, int max, DataErrors errors)
        {
            float v = Read(code, min, max, errors);
            if (v != (float)Math.Floor(v))
            {
                errors.Add(FileName, LineOf(code), code, "정수여야 합니다(" + Fmt(v) + ")");
                return min;
            }
            return (int)v;
        }

        /// <summary>두 코드가 min ≤ max 관계인지 검사한다.</summary>
        public void CheckOrder(string lowCode, float low, string highCode, float high, DataErrors errors)
        {
            if (low > high)
                errors.Add(FileName, LineOf(lowCode), lowCode, lowCode + "(" + Fmt(low) + ")가 " + highCode + "(" + Fmt(high) + ")보다 큽니다");
        }

        int LineOf(string code) => lines.TryGetValue(code, out int line) ? line : 0;

        static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
