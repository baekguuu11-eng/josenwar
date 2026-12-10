namespace JoseonWar.Data
{
    /// <summary>CSV 한 줄(레코드). Line은 파일에서의 줄 번호(1부터, 머리글이 1번째 줄).</summary>
    public readonly struct CsvRow
    {
        public readonly int Line;
        public readonly string[] Fields;

        public CsvRow(int line, string[] fields)
        {
            Line = line;
            Fields = fields;
        }
    }
}
