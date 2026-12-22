using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;

namespace Linksy.Data.Repositories;

public class ClickRepository(ApplicationDbContext context) : IClickRepository
{
    public async Task AddAsync(Click click)
    {
        await context.Clicks.AddAsync(click);
        await context.SaveChangesAsync();
    }

    public async Task AddRangeAsync(IReadOnlyCollection<Click> clicks, CancellationToken cancellationToken = default)
    {
        context.Clicks.AddRange(clicks);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> AnyAsync(Expression<Func<Click, bool>> predicate)
    {
        return await context.Clicks.AnyAsync(predicate);
    }

    public async Task<Click?> FirstOrDefaultAsync(Expression<Func<Click, bool>> predicate)
    {
        return await context.Clicks.FirstOrDefaultAsync(predicate); 
    }

    public IQueryable<Click> GetByLinkId(Guid linkId)
    {
        return context.Clicks.Where(c => c.LinkId == linkId);
    }

    public async Task<Dictionary<Guid, int>> GetClickCountsAsync(IEnumerable<Guid> linkIds)
    {
        var ids = linkIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Clicks
            .Where(c => ids.Contains(c.LinkId))
            .GroupBy(c => c.LinkId)
            .Select(g => new { LinkId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.LinkId, x => x.Count);
    }

    public int GetLinkClickCount(Guid linkId)
    {
        return context.Clicks.Count(c => c.LinkId == linkId);
    }
}
