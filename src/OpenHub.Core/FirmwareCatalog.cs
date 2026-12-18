using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenHub.Core;

public record Product(string Model, string Id, long Support);
public record Package(long Article, string Version, DateOnly Date, string Notes, string Url)
{
    public const string SpeakerUrl = "https://download01.logi.com/web/ftp/pub/techsupport/gaming/Logitech_G_G560_Gaming_Speaker_Updater_1.0.13.zip";
    public const string MouseUrl = "https://download01.logi.com/web/ftp/pub/techsupport/gaming/G502HERO_Update_127.1.7.exe";
    public string? Digest(string model) => (model, Article, Url, Version) switch
    {
        ("G560",35695571999639,SpeakerUrl,"1.0.13") => "EAD6716A66F26778D292B3069C4D7A8C7CE5AA74B193BE02FD4C34BFFF74BB25",
        ("G502",360025289793,MouseUrl,"127.1.7") => "F1F2FA7F4E90C8A7C2E25C02043B1F4A92B2F9F542A90B956FDF755B3A7BC18C",
        _ => null
    };
    public int? Compare(string model, string installed) =>
        model == "G502" && Article == 360025289793 && Url.EndsWith($"G502HERO_Update_{Version}.exe",StringComparison.Ordinal)
        && System.Version.TryParse(Version,out var offered) && System.Version.TryParse(installed,out var local)
            ? offered.CompareTo(local) : null;

    public bool CanRun(string model,string installed) => Digest(model)!=null &&
        System.Version.TryParse(installed,out _) && (model=="G560" || Compare(model,installed)>0);
}

public record CatalogEntry(DateTimeOffset Checked, Package? Latest);
public static class FirmwareCatalog
{
    public static readonly Product[] Products = [
        new("G560", "01M4GV2X4J0JZ15VNM65QXDJNM", 35695571999639L),
        new("G502", "01M4GV5H8QVRS2G3Q77QQF5KN1", 360025289793L),
        new("G733", "01M4GV4Z5FVK1WR7C796QQHTZF", 360053540233L),
        new("G512", "01M4GV518JXYFADTV6CNYPHM0H", 360024779713L),
        new("C920", "01M4GV316WZJ2ZFHH4G022SQ94", 360024789553L)
    ];
    public static bool Due(DateTimeOffset now, CatalogEntry? entry) =>
        entry == null || entry.Checked > now || now-entry.Checked >= TimeSpan.FromDays(7);

    static string Field(string text,string pattern) =>
        Regex.Match(text,pattern,RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1)).Groups[1].Value.Trim();

    public static (Package[] Packages,bool More) Parse(Product product,byte[] json)
    {
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        var found=new List<Package>();
        var articles=root.GetProperty("articles");
        if (articles.GetArrayLength()==0) throw new InvalidDataException("Empty support catalog");
        foreach(var article in articles.EnumerateArray())
        {
            var labels=article.GetProperty("label_names").EnumerateArray().Select(e=>e.GetString()).ToArray();
            if (!labels.Contains("webproduct="+product.Id)) throw new InvalidDataException("Product mismatch");
            if (!labels.Any(l=>l?.StartsWith("webos=windows-",StringComparison.OrdinalIgnoreCase)==true)) continue;
            var title=article.GetProperty("title").GetString() ?? "";
            if(!title.Contains(product.Model,StringComparison.OrdinalIgnoreCase) ||
                !(title.Contains("firmware",StringComparison.OrdinalIgnoreCase)||title.Contains("updater",StringComparison.OrdinalIgnoreCase))) continue;
            var html=article.GetProperty("body").GetString() ?? "";
            var plain=WebUtility.HtmlDecode(Regex.Replace(html,"<[^>]+>"," ",RegexOptions.None,TimeSpan.FromSeconds(1)));
            plain=Regex.Replace(plain,@"\s+"," ");
            var version=Field(plain,@"Software Version:\s*([0-9.]+)");
            var date=Field(plain,@"Last Update:\s*([0-9-]+)");
            var notes=Field(plain,@"Why Update\?\s*(.*?)Software Version:").TrimStart('-',' ');
            var link=Field(html,@"href=[""'](https://download01\.logi\.com/[^""']+)[""']");
            if (!Version.TryParse(version,out _) || !DateOnly.TryParseExact(date,"yyyy-MM-dd",out var day))
                throw new InvalidDataException("Unsupported update metadata");
            found.Add(new(article.GetProperty("id").GetInt64(),version,day,notes[..Math.Min(notes.Length,650)],link));
        }
        return (found.ToArray(),root.GetProperty("next_page").ValueKind==JsonValueKind.String);
    }

    static readonly HttpClient Client=new(new HttpClientHandler
        { AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.All })
        { Timeout=TimeSpan.FromSeconds(35),MaxResponseContentBufferSize=32*1024*1024 };

    static async Task<byte[]> Fetch(string url,CancellationToken cancel)
    {
        using var response=await Client.GetAsync(url,cancel);
        if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Logitech returned "+(int)response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync(cancel);
    }

    public static async Task<CatalogEntry> Check(Product p, CancellationToken cancel)
    {
        List<Package> items=[];
        for(int page=1;page<=8;page++)
        {
            var url=$"https://support.logi.com/api/v2/help_center/en-us/articles.json?label_names=webproduct={p.Id},webcontent=productdownload&per_page=100&page={page}";
            var result=Parse(p,await Fetch(url,cancel));
            items.AddRange(result.Packages);
            if(!result.More) return new(DateTimeOffset.UtcNow,items.OrderByDescending(x=>x.Date).FirstOrDefault());
        }
        throw new InvalidDataException("Incomplete catalog");
    }
    public static async Task<byte[]> Download(string model,Package item,CancellationToken cancel)
    {
        var hash=item.Digest(model) ?? throw new InvalidDataException("Unreviewed package");
        var data=await Fetch(item.Url,cancel);
        if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))!=hash)
            throw new InvalidDataException("The Logitech package changed. Review required.");
        return data;
    }
}
