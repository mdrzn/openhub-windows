using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

public enum CheckState { Stable, Changed, Legacy, NoTable, Timeout, Unavailable, Incomplete }
public record CheckResult(byte Address, CheckState State, ProtocolVersion? Protocol = null, FeatureInfo[]? Features = null)
{
    public string Summary => $"{(Address==255?"Direct":$"Slot {Address}")}   ·   {State}" +
        (Protocol is {} v ? $"   ·   HID++ {v.Major}.{v.Minor}" : "") +
        (Features is {} f ? $"   ·   {f.Length} features" : "");
}

// No raw packets, exception text, device names, paths, identifiers or user-entered strings.
public static class CommunityCheck
{
    internal static async Task<CheckResult> Test(IHidppTransport io, byte address, CancellationToken token,
        Action<int>? pass = null, int timeoutMs = 500)
    {
        using var dev = new HidppDevice(io,address,swId:0x0B,timeout:TimeSpan.FromMilliseconds(timeoutMs));
        ProtocolVersion? first=null;
        FeatureInfo[]? table=null;
        try
        {
            for(int round=1;round<=2;round++)
            {
                token.ThrowIfCancellationRequested();
                pass?.Invoke(round);
                var version=await Discovery.GetProtocolVersionAsync(dev);
                if(first!=null && version!=first) return new(address,CheckState.Changed,first,table);
                first=version;
                if(version.Major<2) return new(address,CheckState.Legacy,version);
                var map=await Discovery.ReadFeatureMapAsync(dev,token);
                if(!map.Has(FeatureIds.FeatureSet)) return new(address,CheckState.NoTable,version);
                var next=map.All.OrderBy(f=>f.Index).ToArray();
                if(table!=null && !table.SequenceEqual(next)) return new(address,CheckState.Changed,first,table);
                table=next;
            }
            return new(address,CheckState.Stable,first,table);
        }
        catch(OperationCanceledException) { throw; }
        catch(Exception ex)
        {
            var state=first!=null ? CheckState.Incomplete :
                ex is TimeoutException ? CheckState.Timeout : CheckState.Unavailable;
            return new(address,state,first,table);
        }
    }

    public static async Task<List<CheckResult>> Run(HidppInterface endpoint, bool slots,
        IProgress<string>? progress, CancellationToken cancel)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        using var io=new HidSharpTransport(endpoint.Device);
        List<CheckResult> results=[];
        byte[] addresses=slots ? [1,2,3,4,5,6] : [255];
        foreach(byte address in addresses)
        {
            string target=slots?$"Receiver slot {address} of 6":"Direct interface";
            results.Add(await Test(io,address,limit.Token,
                round=>progress?.Report($"{target}   ·   Reading feature table {round} of 2…")));
        }
        return results;
    }

    public static string ShortReply(int pid,uint page,IEnumerable<CheckResult> results)
    {
        var lines=new List<string> { $"OpenHub 0.16.0 / Windows / 046D:{pid:X4} / {page:X4}" };
        foreach(var result in results)
        {
            lines.Add(result.Summary);
            if(result.Features is {} table)
                lines.Add(string.Join(" ",table.Select(f=>$"{f.Id:X4}.{f.Version}.{f.Type:X2}")));
        }
        return string.Join(Environment.NewLine,lines);
    }

    public static string Report(int pid,uint page,IEnumerable<CheckResult> results)
    {
        var lines=new List<string> { "OpenHub 0.16.0 / Windows / read-only check", $"USB/HID 046D:{pid:X4}   usage {page:X4}" };
        foreach(var result in results)
        {
            lines.Add(result.Summary);
            foreach(var feature in result.Features ?? [])
                lines.Add($"  {feature.Id:X4} v{feature.Version} flags={feature.Type:X2} {FeatureIds.NameOf(feature.Id)}");
        }
        return string.Join(Environment.NewLine,lines);
    }
}
