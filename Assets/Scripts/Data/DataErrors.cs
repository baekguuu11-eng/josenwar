using System.Collections.Generic;
using System.Text;

namespace JoseonWar.Data
{
    /// <summary>
    /// 데이터 검증 오류를 모은다. 형식: "units.csv 7번째 줄 gap_base: 빈 칸".
    /// 한 번에 모든 오류를 보여 주어, 하나 고치고 다시 Play하는 일을 줄인다.
    /// </summary>
    public sealed class DataErrors
    {
        const int MaxKept = 50;

        readonly List<string> messages = new List<string>();

        public int Count { get; private set; }

        public void Add(string file, int line, string column, string message)
        {
            var sb = new StringBuilder();
            sb.Append(file);
            if (line > 0) sb.Append(' ').Append(line).Append("번째 줄");
            if (!string.IsNullOrEmpty(column)) sb.Append(' ').Append(column);
            sb.Append(": ").Append(message);
            Add(sb.ToString());
        }

        public void Add(string message)
        {
            Count++;
            if (messages.Count < MaxKept) messages.Add(message);
        }

        /// <summary>Console 첫 줄에 첫 오류가 보이도록 만든 보고문.</summary>
        public string ToReport()
        {
            if (Count == 0) return "데이터 오류 없음";
            var sb = new StringBuilder();
            sb.Append("데이터 오류 ").Append(Count).Append("건, 전투를 시작하지 않습니다. 첫 오류: ").Append(messages[0]);
            for (int i = 0; i < messages.Count; i++) sb.Append("\n - ").Append(messages[i]);
            if (Count > messages.Count) sb.Append("\n - … 외 ").Append(Count - messages.Count).Append("건");
            return sb.ToString();
        }
    }
}
