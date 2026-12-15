using System.Text;

namespace LEGOBuilder.Core.Taxonomy;

/// <summary>
/// 작은 CSV 읽기 (Rebrickable 내려받기 파일): 쉼표 구분, 큰따옴표로 감싼 칸 (안의 "" = "), 한 줄 = 한 행.
/// 첫 행은 머리글 → 칸 이름으로 번호를 찾음.
/// </summary>
public sealed class Csv
{
    readonly Dictionary<string, int> columns;

    public IReadOnlyList<string> Header { get; }

    Csv(IReadOnlyList<string> header)
    {
        Header = header;
        columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Count; i++) columns[header[i]] = i;
    }

    /// <summary>칸 번호 (없으면 예외: 내려받은 파일 형식이 바뀐 것)</summary>
    public int this[string name] => columns.TryGetValue(name, out var i) ? i : throw new FormatException($"CSV 에 '{name}' 칸이 없음 (있는 칸: {string.Join(", ", Header)})");

    /// <summary>머리글을 읽고 나머지 행을 하나씩 (빈 줄은 건너뜀)</summary>
    public static IEnumerable<string[]> Read(TextReader reader, out Csv csv)
    {
        var first = reader.ReadLine() ?? throw new FormatException("빈 CSV");
        csv = new Csv(Split(first.TrimStart('﻿')));
        return Rows(reader);
    }

    static IEnumerable<string[]> Rows(TextReader reader)
    {
        for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
            if (line.Length > 0) yield return Split(line);
    }

    public static string[] Split(string line)
    {
        if (line.IndexOf('"') < 0) return line.Split(',');
        var cells = new List<string>();
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c != '"') sb.Append(c);
                else if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells.ToArray();
    }
}
