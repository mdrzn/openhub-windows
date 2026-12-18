using OpenHub.Core.Profiles;

namespace OpenHub.Core.Features;

public record KeyboardLook(Zone Zone, KeyPaint? Paint)
{
    public string Effect => Paint is {Wave:true} ? "Wave" : Paint!=null ? "Fixed" : Zone.Mode;
    public string Base => Paint?.Base ?? (Zone.Mode=="Off" ? "#000000" : Zone.Color);
    public string Colour(byte id) => Paint?.Overrides.GetValueOrDefault(id) ?? Base;
    public int Period => Paint?.Period ?? Zone.Period;
    public int Brightness => Paint?.Brightness ?? Zone.Brightness;

    public KeyboardLook SetColour(IReadOnlySet<byte> ids, string colour)
    {
        if (ids.Count==0) return this;
        colour=Rgb.Parse(colour).ToString();
        if (ids.SetEquals(KeyboardGroups.All))
            return new(Zone with { Mode="Fixed", Color=colour },null);
        if(Effect is not ("Fixed" or "Off" or "Wave")) throw new InvalidOperationException("Choose Fixed or Wave before colouring individual keys.");
        var map=Paint==null ? new Dictionary<byte,string>() : new(Paint.Overrides);
        foreach(var id in ids)
        {
            if(!KeyboardGroups.All.Contains(id)) throw new ArgumentOutOfRangeException(nameof(ids));
            if(Effect!="Wave" && colour==Base) map.Remove(id);
            else map[id]=colour;
        }
        return WithMarks(map);
    }

    public KeyboardLook Erase(IEnumerable<byte> ids)
    {
        if(Paint==null) return this;
        var map=new Dictionary<byte,string>(Paint.Overrides);
        foreach(var id in ids) map.Remove(id);
        return WithMarks(map);
    }

    KeyboardLook WithMarks(Dictionary<byte,string> marks)
    {
        if(marks.Count==0 && Effect!="Wave")
            return new(Zone with { Mode="Fixed",Color=Base },null);
        return new(Zone, (Paint??new KeyPaint(Base,[],false,Math.Max(1000,Period),Brightness)) with { Overrides=marks });
    }

    public KeyboardLook SetEffect(string mode)
    {
        if(mode==Effect) return this;
        if(mode=="Wave") return new(Zone,new(Base,Paint?.Overrides??[],true,Math.Max(Period,1000),Brightness));
        if(mode=="Fixed" && Paint is {Overrides.Count:>0})
            return new(Zone with { Mode="Fixed",Color=Base },Paint with {Wave=false});
        if(mode is not ("Cycle" or "Breathing" or "Off" or "Fixed" or "Unchanged")) throw new ArgumentException(nameof(mode));
        return new(Zone with {Mode=mode,Color=Paint?.Base ?? Zone.Color,Period=Period,Brightness=Brightness},null);
    }

    public KeyboardLook Background(string colour) =>
        Paint!=null ? this with { Paint=Paint with { Base=Rgb.Parse(colour).ToString() } }
        : this with { Zone=Zone with { Color=Rgb.Parse(colour).ToString(),Mode=Effect=="Breathing"?"Breathing":"Fixed" } };

    public KeyboardLook Timing(int ms,int brightness) =>
        Paint!=null ? this with { Paint=Paint with { Period=ms,Brightness=brightness } }
        : this with { Zone=Zone with { Period=ms,Brightness=brightness } };

    public bool Same(KeyboardLook other) => Zone==other.Zone &&
        (Paint==other.Paint || (Paint!=null && other.Paint!=null && (Paint with { Overrides=other.Paint.Overrides })==other.Paint
        && Paint.Overrides.Count==other.Paint.Overrides.Count && Paint.Overrides.All(k=>other.Paint.Overrides.GetValueOrDefault(k.Key)==k.Value)));
}

public static class KeyboardGroups
{
    public static readonly IReadOnlySet<byte> All=KeyboardLayout.Keys.Select(k=>k.Usage).ToHashSet();
    public static readonly Dictionary<string,byte[]> Named=new()
    {
        ["All keys"]=All.ToArray(), ["WASD"]=[0x1a,4,0x16,7], ["Arrows"]=[0x4f,0x50,0x51,0x52],
        ["F1–F12"]=All.Where(i=>i is >=0x3a and <=0x45).ToArray(),
        ["1–0"]=All.Where(i=>i is >=0x1e and <=0x27).ToArray(),
        ["Numpad"]=All.Where(i=>i is >=0x53 and <=0x63).ToArray(),
        ["Modifiers"]=All.Where(i=>i is >=0xe0 and <=0xe7).ToArray()
    };

    public static HashSet<byte> Box(double x,double y,double x2,double y2)
    {
        var left=Math.Min(x,x2);var right=Math.Max(x,x2);
        var top=Math.Min(y,y2);var bottom=Math.Max(y,y2);
        return G512Layout.Caps.Where(k=>left<=k.X+k.Width && right>=k.X && top<=k.Y+8+k.Height && bottom>=k.Y+8)
            .Select(k=>k.Usage).ToHashSet();
    }
}
