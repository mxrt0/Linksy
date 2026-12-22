using System.Threading.Channels;
using Linksy.Data.Models;

namespace Linksy.Api.Background;

/// <summary>
/// In-memory hand-off between redirects and <see cref="ClickWriter"/>. Bounded so a flood of
/// traffic can't exhaust memory: when full, new clicks are dropped rather than slowing redirects.
/// </summary>
public sealed class ClickQueue
{
    public const int DefaultCapacity = 10_000;

    private readonly Channel<Click> _channel;
    private readonly int _capacity;
    private long _saved;
    private long _dropped;

    public ClickQueue(int capacity = DefaultCapacity)
    {
        _capacity = capacity;
        _channel = Channel.CreateBounded<Click>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
            SingleWriter = false
        });
    }

    public ChannelReader<Click> Reader => _channel.Reader;

    /// <summary>Clicks written to the database so far. Lets tests wait for the writer without touching the database.</summary>
    public long Saved => Interlocked.Read(ref _saved);

    public long Dropped => Interlocked.Read(ref _dropped);

    public bool TryEnqueue(Click click)
    {
        // With DropWrite, TryWrite reports success even when the item was discarded,
        // so check for room first. A rare race past a full queue only drops one more click.
        if (_channel.Reader.CanCount && _channel.Reader.Count >= _capacity)
        {
            Interlocked.Increment(ref _dropped);
            return false;
        }

        return _channel.Writer.TryWrite(click);
    }

    public void MarkSaved(int count) => Interlocked.Add(ref _saved, count);

    /// <summary>Stops accepting clicks; the writer drains what is left and exits.</summary>
    public void Complete() => _channel.Writer.TryComplete();
}
