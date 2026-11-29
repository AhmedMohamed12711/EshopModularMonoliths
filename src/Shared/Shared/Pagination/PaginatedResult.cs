namespace Shared.Pagination;

public class PaginatedResult<TEntity>
    (int PageIndex,int PageSize,long count,IEnumerable<TEntity> data)
    where TEntity : class
{
    public int PageIndex { get; } = PageIndex;
    public int PageSize { get; } = PageSize;
    public long Count { get; }= count;
    public IEnumerable<TEntity> Data { get; } = data;
}
