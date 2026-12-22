using Linksy.Data.Models;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;

namespace Linksy.Data.Repositories.Contracts;

public interface IClickRepository
{
    Task AddAsync(Click click);
    Task AddRangeAsync(IReadOnlyCollection<Click> clicks, CancellationToken cancellationToken = default);
    int GetLinkClickCount(Guid linkId);
    Task<Dictionary<Guid, int>> GetClickCountsAsync(IEnumerable<Guid> linkIds);
    IQueryable<Click> GetByLinkId(Guid linkId);
    Task<bool> AnyAsync(Expression<Func<Click, bool>> predicate);
    Task<Click?> FirstOrDefaultAsync(Expression<Func<Click, bool>> predicate);
}
