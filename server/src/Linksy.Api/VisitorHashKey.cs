namespace Linksy.Api;

public sealed class VisitorHashKey(byte[] value)
{
    public byte[] Value { get; } = value;
}
