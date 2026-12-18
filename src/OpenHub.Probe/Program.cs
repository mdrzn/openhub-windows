// openhub-probe: READ-ONLY. Lists every Logitech HID++ interface, the device indexes that answer on it and their
// feature tables. Writes probes/probe-<timestamp>.json next to the exe (git-ignored: may identify the hardware).
using System.Text.Json;
using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Hid;

var report = new List<object>();
byte[] indexes = [0xFF, 1, 2, 3, 4, 5, 6];

foreach (var itf in HidppEnumerator.Find())
{
    Console.WriteLine($"== {itf.Product}  PID {itf.ProductId:X4}  usage page {itf.UsagePage:X4}  out {itf.OutputLength} bytes");
    HidSharpTransport transport;
    try { transport = new HidSharpTransport(itf.Device); }
    catch (IOException e)
    {
        Console.WriteLine($"   {e.Message}");
        continue;
    }
    using (transport)
    {
        bool answered = false;
        foreach (byte index in indexes)
        {
            if (answered) break;
            using var device = new HidppDevice(transport, index, timeout: TimeSpan.FromMilliseconds(400));
            ProtocolVersion version;
            try { version = await Discovery.GetProtocolVersionAsync(device); }
            catch (TimeoutException) { continue; }
            catch (HidppException e)
            {
                Console.WriteLine($"   index 0x{index:X2}: {e.Message}");
                continue;
            }
            if (version.Major < 2)
            {
                Console.WriteLine($"   index 0x{index:X2}: HID++ {version.Major}.{version.Minor} (receiver), skipped");
                continue;
            }

            var map = await Discovery.ReadFeatureMapAsync(device);
            string? name = await Discovery.ReadNameAsync(device, map);
            Console.WriteLine($"   index 0x{index:X2}: {name ?? "(no name)"}  HID++ {version.Major}.{version.Minor}  {map.All.Count} features");
            foreach (var f in map.All.OrderBy(f => f.Index))
                Console.WriteLine($"      [{f.Index,2}] 0x{f.Id:X4} v{f.Version} {f.Name}{(f.IsHidden ? " (hidden)" : "")}{(FeatureIds.IsDenied(f.Id) ? " (blocked)" : "")}");

            await PrintStateAsync(device, map);

            answered = true;
            report.Add(new
            {
                itf.Product, ProductId = $"{itf.ProductId:X4}", UsagePage = $"{itf.UsagePage:X4}", DeviceIndex = $"{index:X2}", Name = name,
                Protocol = $"{version.Major}.{version.Minor}",
                Features = map.All.OrderBy(f => f.Index).Select(f => new { f.Index, Id = $"{f.Id:X4}", f.Name, f.Version, f.Type }),
            });
        }
    }
}

var dir = Path.Combine(AppContext.BaseDirectory, "probes");
Directory.CreateDirectory(dir);
var file = Path.Combine(dir, $"probe-{DateTime.Now:yyyyMMdd-HHmmss}.json");
File.WriteAllText(file, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"\nSaved {file}");

// Read-only state of the features OpenHub drives in phase 2. Each read is independent: one failing feature
// (the G733 rejects 0x8070 zone queries) must not hide the others.
static async Task PrintStateAsync(HidppDevice device, FeatureMap map)
{
    async Task Try(ushort id, Func<byte, Task> read)
    {
        if (!map.Has(id)) return;
        try { await read(map.IndexOf(id)); }
        catch (Exception e) when (e is HidppException or TimeoutException)
        {
            Console.WriteLine($"      {FeatureIds.NameOf(id)} read failed: {e.Message}");
        }
    }

    await Try(FeatureIds.ColorLedEffects, async i =>
    {
        foreach (var zone in await new ColorLedEffects(device, i).ReadZonesAsync())
            Console.WriteLine($"      light zone {zone.Index} {zone.LocationName}: effects " +
                string.Join(", ", zone.Effects.Select(e => $"{e.Index}=0x{e.EffectId:X4}")));
    });
    await Try(FeatureIds.AdjustableDpi, async i =>
    {
        var dpi = new AdjustableDpi(device, i);
        var caps = await dpi.GetCapabilitiesAsync();
        Console.WriteLine($"      dpi {await dpi.GetDpiAsync()} (range {caps.Min}-{caps.Max} step {caps.Step})");
    });
    await Try(FeatureIds.ReportRate, async i =>
    {
        var rate = new ReportRate(device, i);
        Console.WriteLine($"      report interval {await rate.GetIntervalAsync()} ms (supported {string.Join("/", await rate.GetSupportedIntervalsAsync())})");
    });
    await Try(FeatureIds.Sidetone, async i => Console.WriteLine($"      sidetone {await new Sidetone(device, i).GetAsync()}"));
    await Try(FeatureIds.AdcMeasurement, async i =>
    {
        var b = await new AdcBattery(device, i).ReadAsync();
        Console.WriteLine(b is null ? "      battery: headset off" : $"      battery {b.Percent}% ({b.Millivolts} mV){(b.Charging ? " charging" : "")}");
    });
}
