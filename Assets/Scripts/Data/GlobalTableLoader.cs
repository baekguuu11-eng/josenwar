using System;
using System.Collections.Generic;
using System.Globalization;

namespace JoseonWar.Data
{
    /// <summary>
    /// globals.csv를 읽고 형식을 검증한다.
    /// 검사: 머리글, 빈 칸, 숫자 형식, code 중복·형식, xxx_min ≤ xxx_max 짝.
    /// 코드별 필수 여부와 범위는 그 값을 쓰는 설정 묶음(Sim/*Settings)이 GlobalTable.Read로 검사한다.
    /// </summary>
    public static class GlobalTableLoader
    {
        public const string FileName = GlobalTable.FileName;

        static readonly string[] Header = { "code", "name_ko", "value", "unit", "note_ko" };

        public static GlobalTable Load(string csvText, DataErrors errors)
        {
            int before = errors.Count;
            List<CsvRow> rows = CsvParser.Parse(csvText, FileName, errors);
            if (rows.Count == 0)
            {
                errors.Add(FileName, 0, null, "파일이 비어 있습니다");
                return null;
            }

            CsvRow header = rows[0];
            bool headerOk = header.Fields.Length == Header.Length;
            for (int i = 0; headerOk && i < Header.Length; i++) headerOk = header.Fields[i].Trim() == Header[i];
            if (!headerOk)
            {
                errors.Add(FileName, header.Line, null, "머리글은 '" + string.Join(",", Header) + "'이어야 합니다");
                return null;
            }

            var values = new Dictionary<string, float>(rows.Count);
            var lines = new Dictionary<string, int>(rows.Count);
            for (int r = 1; r < rows.Count; r++)
            {
                CsvRow row = rows[r];
                if (row.Fields.Length != Header.Length)
                {
                    errors.Add(FileName, row.Line, null,
                        "칸 수가 " + row.Fields.Length + "개입니다(머리글은 " + Header.Length + "개). 설명에 쉼표가 있으면 따옴표로 감싸야 합니다");
                    continue;
                }

                string code = row.Fields[0].Trim();
                string raw = row.Fields[2].Trim();
                if (code.Length == 0) { errors.Add(FileName, row.Line, "code", "빈 칸"); continue; }
                if (!IsCode(code)) { errors.Add(FileName, row.Line, "code", "'" + code + "'에 쓸 수 없는 글자가 있습니다(영문 소문자·숫자·_만)"); continue; }
                if (lines.TryGetValue(code, out int firstLine)) { errors.Add(FileName, row.Line, "code", "'" + code + "'가 " + firstLine + "번째 줄과 중복됩니다"); continue; }
                lines[code] = row.Line;

                if (raw.Length == 0) { errors.Add(FileName, row.Line, code, "value가 빈 칸"); continue; }
                if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v) || float.IsInfinity(v))
                {
                    errors.Add(FileName, row.Line, code, "value가 숫자가 아닙니다('" + raw + "')");
                    continue;
                }
                values[code] = v;
            }

            CheckMinMaxPairs(values, lines, errors);

            return errors.Count == before ? new GlobalTable(values, lines) : null;
        }

        // turn_time_min / turn_time_max 처럼 짝이 있으면 min ≤ max 인지 본다.
        static void CheckMinMaxPairs(Dictionary<string, float> values, Dictionary<string, int> lines, DataErrors errors)
        {
            foreach (KeyValuePair<string, float> kv in values)
            {
                if (!kv.Key.EndsWith("_min", StringComparison.Ordinal)) continue;
                string maxCode = kv.Key.Substring(0, kv.Key.Length - 4) + "_max";
                if (values.TryGetValue(maxCode, out float max) && kv.Value > max)
                    errors.Add(FileName, lines[kv.Key], kv.Key, "최소(" + Fmt(kv.Value) + ")가 " + maxCode + "(" + Fmt(max) + ")보다 큽니다");
            }
        }

        static bool IsCode(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ok = (c >= 'a' && c <= 'z') || c == '_' || (i > 0 && c >= '0' && c <= '9');
                if (!ok) return false;
            }
            return true;
        }

        static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
