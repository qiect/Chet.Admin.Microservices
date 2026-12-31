namespace Chet.Admin.BuildingBlocks.Application.Common;

/// <summary>
/// 分页请求参数。
/// </summary>
public class PagedRequest
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSizeLimit = 100;

    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = DefaultPageSize;

    public string? Keyword { get; set; }

    /// <summary>字典类型筛选（精确匹配，仅字典查询使用）。</summary>
    public string? DictType { get; set; }

    public int Skip => (PageNumber - 1) * PageSize;

    public void Normalize(int maxPageSize = MaxPageSizeLimit)
    {
        if (PageNumber < 1)
        {
            PageNumber = 1;
        }

        if (PageSize < 1)
        {
            PageSize = DefaultPageSize;
        }

        if (PageSize > maxPageSize)
        {
            PageSize = maxPageSize;
        }
    }
}

/// <summary>
/// 分页元数据。
/// </summary>
public class PagedMetadata
{
    public int PageNumber { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => PageNumber > 1;

    public bool HasNextPage => PageNumber < TotalPages;

    public PagedMetadata(int pageNumber, int pageSize, int totalCount)
    {
        PageNumber = pageNumber;
        PageSize = pageSize;
        TotalCount = totalCount;
    }
}

/// <summary>
/// 分页结果包装。
/// </summary>
/// <typeparam name="T">数据类型。</typeparam>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = [];

    public PagedMetadata Metadata { get; set; } = null!;

    public PagedResult()
    {
    }

    public PagedResult(List<T> items, int pageNumber, int pageSize, int totalCount)
    {
        Items = items;
        Metadata = new PagedMetadata(pageNumber, pageSize, totalCount);
    }
}
