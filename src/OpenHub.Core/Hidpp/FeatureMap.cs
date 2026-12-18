namespace OpenHub.Core.Hidpp;

public sealed record FeatureInfo(byte Index, ushort Id, byte Type, byte Version)
{
    public string Name => FeatureIds.NameOf(Id);
    public bool IsObsolete => (Type & 0x80) != 0;
    public bool IsHidden => (Type & 0x40) != 0;
    public bool IsEngineering => (Type & 0x20) != 0;
}

/// <summary>A device's feature table. The only way feature code gets an index, so denied features can't be reached.</summary>
public sealed class FeatureMap(IEnumerable<FeatureInfo> features)
{
    readonly Dictionary<ushort, FeatureInfo> _byId = features.GroupBy(f => f.Id).ToDictionary(g => g.Key, g => g.First());

    public IReadOnlyCollection<FeatureInfo> All => _byId.Values;

    public bool Has(ushort id) => !FeatureIds.IsDenied(id) && _byId.ContainsKey(id);

    public byte IndexOf(ushort id)
    {
        if (FeatureIds.IsDenied(id))
            throw new InvalidOperationException($"Feature 0x{id:X4} ({FeatureIds.NameOf(id)}) is firmware-level and blocked by OpenHub");
        return _byId.TryGetValue(id, out var f) ? f.Index : throw new NotSupportedException($"Device has no feature 0x{id:X4} ({FeatureIds.NameOf(id)})");
    }
}
