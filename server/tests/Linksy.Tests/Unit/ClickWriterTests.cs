using System.Collections.Concurrent;
using System.Linq.Expressions;
using Linksy.Api.Background;
using Linksy.Data.Models;
using Linksy.Data.Repositories.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Linksy.Tests.Unit;

[TestFixture]
public class ClickWriterTests
{
    private static readonly Guid BadLink = Guid.NewGuid();

    private ClickQueue _queue = null!;
    private RecordingClickRepository _repository = null!;
    private ClickWriter _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _queue = new ClickQueue();
        _repository = new RecordingClickRepository();

        var services = new ServiceCollection();
        services.AddSingleton<IClickRepository>(_repository);
        var provider = services.BuildServiceProvider();

        _writer = new ClickWriter(
            _queue,
            provider.GetRequiredService<IServiceScopeFactory>(),
            new ClickWriterOptions { MaxBatchSize = 100, FlushInterval = TimeSpan.FromMilliseconds(50) },
            NullLogger<ClickWriter>.Instance);
    }

    [TearDown]
    public void TearDown() => _writer.Dispose();

    [Test]
    public async Task SavesClicksInBatches_OfAtMostTheMaximumSize()
    {
        for (var i = 0; i < 250; i++) _queue.TryEnqueue(NewClick());

        await _writer.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _queue.Saved == 250);
        await _writer.StopAsync(CancellationToken.None);

        Assert.That(_repository.Batches.Sum(b => b.Count), Is.EqualTo(250));
        Assert.That(_repository.Batches, Has.All.Count.LessThanOrEqualTo(100));
        Assert.That(_repository.Batches.Count, Is.LessThanOrEqualTo(4), "clicks that are already waiting are saved together");
    }

    [Test]
    public async Task Stopping_DrainsWhatIsStillQueued()
    {
        await _writer.StartAsync(CancellationToken.None);
        for (var i = 0; i < 5; i++) _queue.TryEnqueue(NewClick());

        await _writer.StopAsync(CancellationToken.None);

        Assert.That(_repository.Batches.Sum(b => b.Count), Is.EqualTo(5));
        Assert.That(_queue.Saved, Is.EqualTo(5));
    }

    [Test]
    public async Task ABadClick_DoesNotLoseTheRestOfItsBatch_AndTheWriterCarriesOn()
    {
        _queue.TryEnqueue(NewClick());
        _queue.TryEnqueue(NewClick(BadLink));
        _queue.TryEnqueue(NewClick());

        await _writer.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _queue.Saved == 2);

        _queue.TryEnqueue(NewClick());
        await WaitUntilAsync(() => _queue.Saved == 3);
        await _writer.StopAsync(CancellationToken.None);

        Assert.That(_repository.Batches.SelectMany(b => b).Count(c => c.LinkId == BadLink), Is.Zero);
    }

    [Test]
    public void AFullQueue_DropsNewClicks_InsteadOfBlocking()
    {
        var queue = new ClickQueue(capacity: 2);

        Assert.That(queue.TryEnqueue(NewClick()), Is.True);
        Assert.That(queue.TryEnqueue(NewClick()), Is.True);
        Assert.That(queue.TryEnqueue(NewClick()), Is.False);
        Assert.That(queue.Dropped, Is.EqualTo(1));
    }

    private static Click NewClick(Guid? linkId = null) => new()
    {
        Id = Guid.NewGuid(),
        LinkId = linkId ?? Guid.NewGuid(),
        ClickedAt = DateTime.UtcNow,
        IpAddress = "203.0.113.0",
        UserAgent = "test",
        Referer = string.Empty
    };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail("Timed out waiting for the click writer.");
            await Task.Delay(10);
        }
    }

    /// <summary>Remembers each saved batch and rejects any batch containing a click for <see cref="BadLink"/>, like a foreign-key failure.</summary>
    private sealed class RecordingClickRepository : IClickRepository
    {
        private readonly ConcurrentQueue<List<Click>> _batches = new();

        public IReadOnlyList<List<Click>> Batches => _batches.ToList();

        public Task AddRangeAsync(IReadOnlyCollection<Click> clicks, CancellationToken cancellationToken = default)
        {
            if (clicks.Any(c => c.LinkId == BadLink))
                throw new InvalidOperationException("FOREIGN KEY constraint failed");

            _batches.Enqueue(clicks.ToList());
            return Task.CompletedTask;
        }

        public Task AddAsync(Click click) => throw new NotSupportedException();
        public int GetLinkClickCount(Guid linkId) => throw new NotSupportedException();
        public Task<Dictionary<Guid, int>> GetClickCountsAsync(IEnumerable<Guid> linkIds) => throw new NotSupportedException();
        public IQueryable<Click> GetByLinkId(Guid linkId) => throw new NotSupportedException();
        public Task<bool> AnyAsync(Expression<Func<Click, bool>> predicate) => throw new NotSupportedException();
        public Task<Click?> FirstOrDefaultAsync(Expression<Func<Click, bool>> predicate) => throw new NotSupportedException();
    }
}
