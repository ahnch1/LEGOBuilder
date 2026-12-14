using LEGOBuilder.Core.Colors;

namespace LEGOBuilder.Core.Editing;

/// <summary>최근 쓴 색 (새로 쓴 것이 앞, 같은 색은 하나만, 최대 Capacity 개). 투명도가 다르면 다른 색</summary>
public sealed class RecentColors
{
    readonly List<LegoColor> items = new();

    public int Capacity { get; }
    public IReadOnlyList<LegoColor> Items => items;

    public RecentColors(int capacity = 10) => Capacity = Math.Max(1, capacity);

    public void Use(LegoColor color)
    {
        items.Remove(color);
        items.Insert(0, color);
        if (items.Count > Capacity) items.RemoveAt(items.Count - 1);
    }
}
