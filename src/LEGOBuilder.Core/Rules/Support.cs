using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Rules;

/// <summary>
/// 결합 검사 (계획서 4.1 · 열린 질문 #2): 자유 모드를 끄면 공중에 뜬 블록은 놓을 수 없음.
/// 받침 = 바닥(y = 0) 이거나, 바로 아래 블록의 윗면 · 바로 위 블록의 아랫면과 바닥 사각형이 겹침 (스터드로 맞물림).
/// 옆면만 닿은 것은 받침이 아님.
/// </summary>
public static class Support
{
    /// <param name="ignore">받침으로 치지 않을 블록 (함께 옮기는 블록들)</param>
    public static bool IsSupported(BrickIndex index, BrickInstance b, Func<BrickInstance, bool>? ignore = null)
    {
        if (b.Y == 0) return true;
        var f = Footprint.Of(b);
        foreach (var o in index.Overlapping2D(f))
        {
            if (ReferenceEquals(o, b) || (ignore != null && ignore(o))) continue;
            var of = Footprint.Of(o);
            if (of.Top == f.Y || of.Y == f.Top) return true;
        }
        return false;
    }
}
