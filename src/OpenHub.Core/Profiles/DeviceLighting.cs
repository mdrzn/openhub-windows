using OpenHub.Core.Features;

namespace OpenHub.Core.Profiles;

// A lighting edit cannot change DPI, report rate, executable matching or shortcuts.
public sealed record DeviceLighting(string Model, Zone[] Zones, KeyPaint? Paint = null)
{
    public static DeviceLighting Read(Profile profile,string model) =>
        new(model,profile.Zones.Where(z=>z.Device==model).OrderBy(z=>z.Index).ToArray(),
            model=="G512" ? profile.Keyboard : null);

    public bool Matches(DeviceLighting? other)
    {
        if(other==null || Model!=other.Model || !Zones.SequenceEqual(other.Zones)) return false;
        if(Paint==other.Paint) return true;
        return Paint!=null && other.Paint!=null && (Paint with {Overrides=other.Paint.Overrides})==other.Paint
            && Paint.Overrides.Count==other.Paint.Overrides.Count
            && Paint.Overrides.All(kv=>other.Paint.Overrides.GetValueOrDefault(kv.Key)==kv.Value);
    }

    public Profile Merge(Profile profile)
    {
        if (Zones.Any(z=>z.Device!=Model) || (Model!="G512" && Paint!=null))
            throw new InvalidDataException("Mixed lighting targets");
        var zones=profile.Zones.Where(z=>z.Device!=Model).Concat(Zones).ToArray();
        return profile with { Zones=zones,Keyboard=Model=="G512"?Paint:profile.Keyboard };
    }

    public static Profile? Find(Catalog catalog,Profile draft) =>
        catalog.Profiles.FirstOrDefault(p=>string.Equals(p.Exe,draft.Exe,StringComparison.OrdinalIgnoreCase)
            && p.Name==draft.Name);

    public Catalog SaveTo(Catalog catalog, Profile draft)
    {
        var match=Find(catalog,draft)??throw new InvalidOperationException("Save the new profile before saving its lighting.");
        var copy=catalog with { Profiles=catalog.Profiles.Select(p=>ReferenceEquals(p,match)?Merge(p):p).ToArray() };
        copy.Validate();
        return copy;
    }
}
