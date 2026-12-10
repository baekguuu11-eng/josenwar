using System.Collections.Generic;
using System.Text;

namespace JoseonWar.Data
{
    /// <summary>
    /// 엑셀 'CSV UTF-8'로 저장한 파일을 읽는다.
    /// 따옴표로 감싼 칸(안의 쉼표·줄바꿈·"" 포함), BOM, CRLF/LF를 처리한다.
    /// 완전히 빈 줄은 건너뛴다. 시작할 때 한 번만 쓰므로 할당을 신경 쓰지 않는다.
    /// </summary>
    public static class CsvParser
    {
        public static List<CsvRow> Parse(string text, string fileName, DataErrors errors)
        {
            var rows = new List<CsvRow>();
            var fields = new List<string>();
            var cell = new StringBuilder();

            int i = 0;
            if (text.Length > 0 && text[0] == '﻿') i = 1; // BOM

            int line = 1;
            int rowStartLine = 1;
            bool inQuotes = false;
            bool cellWasQuoted = false;

            while (i < text.Length)
            {
                char c = text[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i += 2; continue; }
                        inQuotes = false; i++; continue;
                    }
                    if (c == '\n') line++;
                    if (c != '\r') cell.Append(c);
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    if (cell.Length == 0 && !cellWasQuoted) { inQuotes = true; cellWasQuoted = true; }
                    else errors.Add(fileName, line, null, "따옴표 위치가 잘못되었습니다(칸 중간의 \")");
                    i++;
                    continue;
                }

                if (c == ',')
                {
                    fields.Add(cell.ToString());
                    cell.Clear();
                    cellWasQuoted = false;
                    i++;
                    continue;
                }

                if (c == '\r') { i++; continue; }

                if (c == '\n')
                {
                    EndRow(rows, fields, cell, rowStartLine, ref cellWasQuoted);
                    line++;
                    rowStartLine = line;
                    i++;
                    continue;
                }

                cell.Append(c);
                i++;
            }

            if (inQuotes) errors.Add(fileName, rowStartLine, null, "닫히지 않은 따옴표가 있습니다");
            EndRow(rows, fields, cell, rowStartLine, ref cellWasQuoted);
            return rows;
        }

        static void EndRow(List<CsvRow> rows, List<string> fields, StringBuilder cell, int line, ref bool cellWasQuoted)
        {
            fields.Add(cell.ToString());
            cell.Clear();

            bool empty = !cellWasQuoted && fields.Count == 1 && fields[0].Trim().Length == 0;
            if (!empty) rows.Add(new CsvRow(line, fields.ToArray()));

            fields.Clear();
            cellWasQuoted = false;
        }
    }
}
