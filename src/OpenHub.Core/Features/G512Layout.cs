namespace OpenHub.Core.Features;

public record KeyCap(byte Usage, int Scan, string Legend, double X, double Y, double Width, double Height);

public static class G512Layout
{
    // Geometry of the Italian ISO artwork, normalized to 804 x 294.
    public static readonly KeyCap[] Caps = Build();
    static readonly Dictionary<int,byte> ByScan = Caps.ToDictionary(k=>k.Scan,k=>k.Usage);
    public static byte Usage(int scan,bool extended,int virtualKey)
    {
        if (virtualKey == 0x13) return 0x48; // Pause shares a scan code with Num Lock
        if (virtualKey == 0x2c) return 0x46;
        if (virtualKey == 0x90) return 0x53;
        return ByScan.GetValueOrDefault(scan | (extended ? 0x100 : 0));
    }

    static KeyCap[] Build()
    {
        var result=new List<KeyCap>();
        void Row(int row,double y,string scans,double[] starts,double[]? widths=null)
        {
            var codes=scans.Split(' ');
            var tiles=KeyboardLayout.Keys.Where(k=>k.Row==row).ToArray();
            if (tiles.Length!=codes.Length || starts.Length!=tiles.Length) throw new InvalidDataException("G512 row mismatch");
            for(int i=0;i<tiles.Length;i++)
            {
                var t=tiles[i];
                var label=t.Usage switch
                {
                    0x35=>"\\", 0x2d=>"'", 0x2e=>"ì", 0x2f=>"è", 0x30=>"+", 0x33=>"ò", 0x34=>"à",
                    0x32=>"ù", 0x38=>"-", 0x2a=>"←", 0x28=>"↵", 0x2c=>"─", 0xE6=>"AltGr",
                    0x53=>"Num", 0x58=>"↵", 0x4b=>"Pg↑", 0x4e=>"Pg↓", 0x4a=>"↖", 0x48=>"Pau", _=>t.Caption
                };
                result.Add(new(t.Usage,Convert.ToInt32(codes[i],16),label,starts[i],y,
                    widths!=null && widths[i]>0 ? widths[i] : 31, t.Usage is 0x28 or 0x57 or 0x58 ? 65 : 30));
            }
        }
        Row(0,59,"01 3B 3C 3D 3E 3F 40 41 42 43 44 57 58 137 46 145",
            [10,70,105,140,175,232,267,302,337,393,428,463,497,543,578,613]);
        Row(1,102,"29 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 152 147 149 45 135 37 4A",
            [10,45,80,115,150,185,219,254,289,324,358,393,428,462,543,578,613,658,693,728,763],
            [0,0,0,0,0,0,0,0,0,0,0,0,0,65,0,0,0,0,0,0,0]);
        Row(2,136.5,"0F 10 11 12 13 14 15 16 17 18 19 1A 1B 1C 153 14F 151 47 48 49 4E",
            [10,62,97,132,167,202,236,271,306,341,375,410,445,488,543,578,613,658,693,728,763],
            [48,0,0,0,0,0,0,0,0,0,0,0,0,39,0,0,0,0,0,0,0]);
        Row(3,171,"3A 1E 1F 20 21 22 23 24 25 26 27 28 2B 4B 4C 4D",
            [10,71,106,141,176,211,245,280,315,350,384,419,454,658,693,728],
            [57,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]);
        Row(4,205.5,"2A 56 2C 2D 2E 2F 30 31 32 33 34 35 36 148 4F 50 51 11C",
            [10,54,89,124,159,193,228,263,298,333,367,402,437,578,658,693,728,763],
            [40,0,0,0,0,0,0,0,0,0,0,0,90,0,0,0,0,0]);
        Row(5,240,"1D 15B 38 39 138 15C 15D 11D 14B 150 14D 52 53",
            [10,62,105,149,349,393,436,479,543,578,613,658,728],
            [48,39,40,196,40,39,39,48,0,0,0,66,0]);
        return result.ToArray();
    }
}
