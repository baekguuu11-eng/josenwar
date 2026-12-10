using System;
using System.Collections.Generic;
using System.Globalization;

namespace JoseonWar.Data
{
    /// <summary>
    /// globals.csv를 읽고 검증한다.
    /// 검사: 머리글, 빈 칸, 숫자 형식, code 중복·형식, 필수 코드와 그 범위, xxx_min ≤ xxx_max 짝.
    /// 필수 코드는 지금까지 구현된 단계가 실제로 쓰는 것만 둔다(단계가 늘면 여기에 추가).
    /// </summary>
    public static class GlobalTableLoader
    {
        public const string FileName = "globals.csv";

        static readonly string[] Header = { "code", "name_ko", "value", "unit", "note_ko" };

        // 필수 코드: 이름, 허용 최소, 허용 최대, 정수 여부. 범위는 입력 실수를 잡는 한계다.
        static readonly string[] RequiredCodes =
        {
            "sim_tick_hz", "tick_hz_min", "ticks_per_frame_max", "max_soldiers_total", "proto_map_width", "proto_map_height",
            "turn_time_min", "turn_time_max", "arrive_tol_min", "arrive_tol_max", "moving_slot_error", "settle_error",
            "settle_delay_min", "settle_delay_max", "lag_catchup_dist", "catchup_speed_max", "lead_slow_dist",
            "drag_click_max_width", "deploy_default_rows", "box_select_min_px",
        };
        static readonly float[] RequiredMin =
        {
            15f, 15f, 1f, 1f, 10f, 10f,         // 틱 15Hz 미만 금지(CLAUDE.md)
            0.05f, 0.05f, 0.01f, 0.01f, 0f, 0f,
            0f, 0f, 0.1f, 0f, 0.1f,
            0f, 1f, 0f,
        };
        static readonly float[] RequiredMax =
        {
            60f, 60f, 16f, 100000f, 5000f, 5000f,
            10f, 10f, 5f, 5f, 5f, 5f,
            30f, 30f, 100f, 1f, 100f,
            50f, 100f, 200f,
        };
        static readonly bool[] RequiredInt =
        {
            false, false, true, true, false, false,
            false, false, false, false, false, false,
            false, false, false, false, false,
            false, true, false,
        };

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

            CheckRequired(values, lines, errors);
            CheckMinMaxPairs(values, lines, errors);

            return errors.Count == before ? new GlobalTable(values) : null;
        }

        static void CheckRequired(Dictionary<string, float> values, Dictionary<string, int> lines, DataErrors errors)
        {
            for (int i = 0; i < RequiredCodes.Length; i++)
            {
                string code = RequiredCodes[i];
                if (!values.TryGetValue(code, out float v))
                {
                    if (!lines.ContainsKey(code)) errors.Add(FileName, 0, code, "필요한 코드가 없습니다");
                    continue; // 줄은 있는데 값이 잘못된 경우는 이미 보고됨
                }
                if (v < RequiredMin[i] || v > RequiredMax[i])
                    errors.Add(FileName, lines[code], code, "값 " + Fmt(v) + "이(가) 허용 범위 " + Fmt(RequiredMin[i]) + "~" + Fmt(RequiredMax[i]) + " 밖입니다");
                else if (RequiredInt[i] && v != (float)Math.Floor(v))
                    errors.Add(FileName, lines[code], code, "정수여야 합니다(" + Fmt(v) + ")");
            }

            if (values.TryGetValue("sim_tick_hz", out float hz) && values.TryGetValue("tick_hz_min", out float hzMin) && hzMin > hz)
                errors.Add(FileName, lines["tick_hz_min"], "tick_hz_min", "틱 하한(" + Fmt(hzMin) + ")이 기본 틱(" + Fmt(hz) + ")보다 큽니다");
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
