namespace Scaffold.Common.Utils.Repository.Domain;

/// <summary>一次分页查询的结果，页码从 1 开始，集合结构只读。</summary>
public sealed class PagedResult<T> {
    /// <summary>根据查询结果创建分页快照；不会深拷贝实体本身。</summary>
    public PagedResult(IEnumerable<T> items, int totalCount, int pageNumber, int pageSize) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        Items = Array.AsReadOnly(items.ToArray());
        TotalCount = totalCount;
        PageNumber = pageNumber;
        PageSize = pageSize;
    }

    /// <summary>当前页实体；请求超出末页时为空。</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>符合条件的总条目数。</summary>
    public int TotalCount { get; }

    /// <summary>请求的页码，从 1 开始。</summary>
    public int PageNumber { get; }

    /// <summary>请求的每页条目数。</summary>
    public int PageSize { get; }

    /// <summary>总页数，无数据时为 0。</summary>
    public int TotalPages => (int)(((long)TotalCount + PageSize - 1) / PageSize);

    /// <summary>是否还有下一页。</summary>
    public bool HasNextPage => PageNumber < TotalPages;
}
