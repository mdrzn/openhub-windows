// openhub-cli: hardware test tool for phase 2. Each command writes one setting to one device.
//   openhub-cli <device> light <zone|all> off | fixed RRGGBB | cycle [ms] | breathing RRGGBB [ms]
//   openhub-cli <device> release            hand lighting back to the firmware
//   openhub-cli <device> dpi <value> | rate <ms> | sidetone <0-100> | battery
// <device> is a case-insensitive part of the product name (g502, g512, g560, g733).
using OpenHub.Core;
using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;
using OpenHub.Hid;

if (args is ["community-check"])
{
    foreach (var endpoint in HidppEnumerator.Find())
    {
        try
        {
            var results = await CommunityCheck.Run(endpoint, false, null, CancellationToken.None);
            Console.WriteLine(CommunityCheck.Report(endpoint.ProductId, endpoint.UsagePage, results));
        }
        catch { Console.WriteLine($"Interface {endpoint.ProductId:X4} unavailable"); }
    }
    return 0;
}

if (args is ["test-desktop", "--apply"])
{
    try { return await HardwareCheck.Run(); }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

if (args is ["keyboard-audit"])
{
    try
    {
        var keyboard = HidppEnumerator.Find().Single(k => k.ProductId == 0xc33c);
        using var link = new KeyboardLink(keyboard);
        using var kbd = new HidppDevice(link, 0xff);
        byte index = await Discovery.GetFeatureIndexAsync(kbd, FeatureIds.PerKeyLighting);
        if (index == 0) return 4;
        var colors = await new PerKeyLights(kbd, index).Read();
        int supported = KeyboardLayout.Keys.Count(k => colors.ContainsKey(k.Usage));
        Console.WriteLine($"G512: {supported}/{KeyboardLayout.Keys.Length} layout keys readable. No changes made.");
        return supported == KeyboardLayout.Keys.Length ? 0 : 1;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

if (args is ["buttons"])
{
    var mice = HidppEnumerator.Find().Where(d => d.ProductId == 0xc08b && d.UsagePage == 0xff00).ToArray();
    if (mice.Length != 1) { Console.Error.WriteLine("Connect exactly one G502 HERO."); return 4; }
    using var io = new HidSharpTransport(mice[0].Device);
    using var mouse = new HidppDevice(io, 0xff);
    byte index = await Discovery.GetFeatureIndexAsync(mouse, 0x8110);
    if (index == 0 || (await mouse.CallAsync(index, 0))[0] != 11) return 4;
    var decoder = new MouseButtons(0xff, index);
    int edges = 0;
    mouse.Notification += msg =>
    {
        foreach (var change in decoder.Decode(msg))
        {
            Console.WriteLine($"Bit {change.Number - 1} {(change.Down ? "down" : "up")}");
            Interlocked.Increment(ref edges);
        }
    };
    Console.WriteLine("G502 HERO: press and release side buttons within 15 seconds. No mappings changed.");
    await Task.Delay(TimeSpan.FromSeconds(15));
    Console.WriteLine($"{edges} transitions. Zero indicates no input or inactive reporting.");
    return 0;
}

if (args is ["audit"])
{
    try
    {
        var catalog = OpenHub.Core.Profiles.GHubDatabase.Read();
        Console.WriteLine($"{catalog.Profiles.Length} active profiles, auto switch: {catalog.AutoSwitch}");
        foreach (var profile in catalog.Profiles)
            Console.WriteLine($"{profile.Name}: {profile.Dpi} DPI, {profile.Hz} Hz, {profile.Zones.Length} zones, {profile.Warnings.Length} warnings, {profile.Suggestions.Length} inactive suggestions");
        foreach (var row in await new Controller().Run()) Console.WriteLine(row);
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex.Message);
        return 1;
    }
}

if (args.Length < 2)
{
    Console.WriteLine("usage: openhub-cli <device> <command> [args]");
    return 2;
}
if (GHubDetector.ForThisMachine().IsRunning && args[1] != "battery" && !args.Contains("--force"))
{
    Console.WriteLine("G HUB is running and would overwrite the change. Quit it first (or pass --force).");
    return 3;
}

var itf = HidppEnumerator.Find().FirstOrDefault(i => i.Product.Contains(args[0], StringComparison.OrdinalIgnoreCase));
if (itf is null)
{
    Console.WriteLine($"No HID++ device matching '{args[0]}'");
    return 4;
}

using var transport = new HidSharpTransport(itf.Device);
using var device = new HidppDevice(transport, 0xFF);
string[] rest = args.Skip(2).Where(a => a != "--force").ToArray();

try
{
    // A wireless headset that is switched off still enumerates through its dongle, but every call fails.
    var map = await Discovery.ReadFeatureMapAsync(device);
    switch (args[1])
    {
        case "light":
            await LightAsync(device, map, rest);
            break;
        case "release":
            await new ColorLedEffects(device, map.IndexOf(FeatureIds.ColorLedEffects)).SetSoftwareControlAsync(false);
            break;
        case "dpi":
            var dpi = new AdjustableDpi(device, map.IndexOf(FeatureIds.AdjustableDpi));
            int value = int.Parse(rest[0]);
            if (!(await dpi.GetCapabilitiesAsync()).Accepts(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "DPI not supported");
            await dpi.SetDpiAsync(value);
            Console.WriteLine($"dpi now {await dpi.GetDpiAsync()}");
            break;
        case "rate":
            var rate = new ReportRate(device, map.IndexOf(FeatureIds.ReportRate));
            await rate.SetIntervalAsync(int.Parse(rest[0]));
            Console.WriteLine($"report interval now {await rate.GetIntervalAsync()} ms");
            break;
        case "sidetone":
            var sidetone = new Sidetone(device, map.IndexOf(FeatureIds.Sidetone));
            await sidetone.SetAsync(int.Parse(rest[0]));
            Console.WriteLine($"sidetone now {await sidetone.GetAsync()}");
            break;
        case "battery":
            BatteryReading? b;
            try { b = await new AdcBattery(device, map.IndexOf(FeatureIds.AdcMeasurement)).ReadAsync(); }
            catch (HidppException) { b = null; }
            Console.WriteLine(b is null ? "headset off" : $"{b.Percent}% ({b.Millivolts} mV){(b.Charging ? " charging" : "")}");
            break;
        default:
            Console.WriteLine($"unknown command {args[1]}");
            return 2;
    }
}
catch (Exception e) when (e is HidppException or TimeoutException or NotSupportedException or ArgumentException or FormatException)
{
    Console.WriteLine($"failed: {e.Message}");
    return 1;
}
Console.WriteLine("ok");
return 0;

static async Task LightAsync(HidppDevice device, FeatureMap map, string[] a)
{
    var leds = new ColorLedEffects(device, map.IndexOf(FeatureIds.ColorLedEffects));
    var zones = await leds.ReadZonesAsync();
    var targets = a[0] == "all" ? zones : zones.Where(z => z.Index == int.Parse(a[0])).ToList();
    int Period(int at, int fallback) => a.Length > at ? int.Parse(a[at]) : fallback;
    LightEffect effect = a[1] switch
    {
        "off" => new LightEffect.Off(),
        "fixed" => new LightEffect.Fixed(Rgb.Parse(a[2])),
        "cycle" => new LightEffect.Cycle(Period(2, 8000), 100),
        "breathing" => new LightEffect.Breathing(Rgb.Parse(a[2]), Period(3, 4000), 100),
        _ => throw new ArgumentException($"unknown effect {a[1]}"),
    };
    await leds.SetSoftwareControlAsync(true);
    foreach (var zone in targets)
    {
        await leds.SetZoneEffectAsync(zone, effect);
        Console.WriteLine($"zone {zone.Index} {zone.LocationName}: {effect}");
    }
}
