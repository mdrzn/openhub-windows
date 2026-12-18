using OpenHub.Core;
using OpenHub.Core.Profiles;
using OpenHub.Core.Features;
using OpenHub.Core.Hidpp;

namespace OpenHub.Hid;

public sealed record Reading(string Model, string State, int? Battery = null, int? Dpi = null, int? Hz = null);

public sealed partial class Controller
{
    readonly Func<int, IHidppTransport?>? openTestDevice;
    public Controller() { }
    internal Controller(GHubDetector detector, Func<int, IHidppTransport?> open)
    {
        ghub = detector;
        openTestDevice = open;
    }

    static readonly Dictionary<int, string> Models = DeviceCatalog.All
        .Where(d => d.Zones > 0).ToDictionary(d => d.ProductId, d => d.Model);
    public int[] DetectedProducts { get; private set; } = [];
    readonly GHubDetector ghub = GHubDetector.ForThisMachine();
    readonly Dictionary<string, (int Dpi, int Rate)> original = [];
    readonly HashSet<string> lights = [];
    readonly SemaphoreSlim gate = new(1, 1);
    Dictionary<byte, Rgb>? keyboardBaseline;
    CancellationTokenSource? animation;
    Task? worker;
    volatile Dictionary<byte,Rgb>? lastKeyboard;
    public IReadOnlyDictionary<byte,Rgb>? KeyboardFrame => lastKeyboard;
    public string? AnimationError { get; private set; }
    public bool Owned => original.Count > 0 || lights.Count > 0 || keyboardBaseline != null;

    async Task StopAnimation()
    {
        if (animation == null) return;
        animation.Cancel();
        if (worker != null) await worker;
        animation.Dispose();
        animation = null; worker = null;
        lastKeyboard=null; // Cancellation can interrupt a multi-packet wave frame.
        AnimationError = null;
    }

    async Task Animate(KeyPaint effect, Func<IHidppTransport> open, CancellationToken cancel)
    {
        try
        {
            using var io = open();
            using var dev = new HidppDevice(io, 0xff);
            var index = await Discovery.GetFeatureIndexAsync(dev, FeatureIds.PerKeyLighting);
            if (index == 0) throw new NotSupportedException();
            var leds = new PerKeyLights(dev, index);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (await timer.WaitForNextTickAsync(cancel))
            {
                if (ghub.IsRunning) break;
                var frame = effect.Frame(clock.ElapsedMilliseconds);
                await leds.Write(frame, cancel.ThrowIfCancellationRequested);
                lastKeyboard=frame;
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex) { AnimationError = "Keyboard wave stopped: " + ex.GetType().Name; }
    }

    async Task AnimateScene(Scene scene, Func<ISceneSample> source, List<(string Model,Func<IHidppTransport> Open)> open, CancellationToken cancel)
    {
        try
        {
            using var session = new SceneSession();
            foreach (var (model,create) in open)
            {
                cancel.ThrowIfCancellationRequested();
                if (ghub.IsRunning) return;
                await session.Connect(create(),model=="G512");
            }
            using var sample = source();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(scene.Mode == SceneMode.Screen ? 200 : 100));
            while (await timer.WaitForNextTickAsync(cancel))
            {
                if (ghub.IsRunning) break;
                var frame = sample.Read();
                await session.Frame(scene, clock.ElapsedMilliseconds, frame, cancel);
                if(session.KeyboardColor is {} rgb) lastKeyboard=new() { [0]=rgb };
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex) { AnimationError = "Sync stopped: " + ex.GetType().Name; }
    }

    public async Task<int> CycleDpi(int[] levels, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (ghub.IsRunning || !original.ContainsKey("G502"))
                throw new InvalidOperationException("Enable G502 control first.");
            using var io = openTestDevice != null ? openTestDevice(DeviceCatalog.G502) :
                new HidSharpTransport(HidppEnumerator.Find().Single(d => d.ProductId == DeviceCatalog.G502).Device);
            using var dev = new HidppDevice(io ?? throw new IOException("Mouse unavailable"), 0xff);
            var index = await Discovery.GetFeatureIndexAsync(dev, FeatureIds.AdjustableDpi);
            if (index == 0) throw new NotSupportedException("Adjustable DPI unavailable.");
            var sensor = new AdjustableDpi(dev, index);
            var caps = await sensor.GetCapabilitiesAsync();
            if (levels.Length is < 2 or > 5 || levels.Any(n => !caps.Accepts(n)))
                throw new InvalidDataException("Unsupported DPI level.");
            int current = await sensor.GetDpiAsync();
            int next = levels[(Array.IndexOf(levels, current) + 1) % levels.Length];
            token.ThrowIfCancellationRequested();
            if (ghub.IsRunning) throw new InvalidOperationException("G HUB active.");
            await sensor.SetDpiAsync(next);
            if (await sensor.GetDpiAsync() != next) throw new IOException("DPI verification failed.");
            return next;
        }
        finally { gate.Release(); }
    }

    public async Task<Reading> PreviewLights(DeviceLighting value, CancellationToken token=default)
    {
        if (!Models.ContainsValue(value.Model)) throw new ArgumentOutOfRangeException(nameof(value));
        var target=value.Merge(new Profile("Preview","",0,0,[],[]));
        var rows=await RunCore(target,false,token,null,null,value.Model);
        return rows.SingleOrDefault() ?? new Reading(value.Model,"Disconnected");
    }

    // Only an explicitly selected live animation retains device handles.
    public Task<Reading[]> Run(Profile? profile = null, bool restore = false, CancellationToken token = default, Scene? scene = null, Func<ISceneSample>? samples = null)
        => RunCore(profile,restore,token,scene,samples,null);

    async Task<Reading[]> RunCore(Profile? profile, bool restore, CancellationToken token, Scene? scene, Func<ISceneSample>? samples, string? lightingOnly)
    {
        await gate.WaitAsync(token);
        try
        {
            List<(string Model,Func<IHidppTransport> Open)> writers = [];
            if (scene != null)
            {
                scene.Validate();
                if (profile == null || restore || samples == null) throw new ArgumentException("Sync requires a live profile and source.");
                var initial = scene.At(0, 0, 1, 0, default);
                var zones = Models.Values.SelectMany(model => Enumerable.Range(0, DeviceCatalog.Zones(model))
                    .Select(i => new Zone(model, i, "Fixed", initial.ToString()))).ToArray();
                profile = profile with { Keyboard = null, Zones = zones };
            }
            bool affectsBoard=lightingOnly==null || lightingOnly=="G512";
            if ((profile != null || restore) && affectsBoard)
            {
                await StopAnimation();
                if (lightingOnly==null) lastKeyboard=null;
            }
            if (profile != null) new Catalog([profile with { Exe = "" }]).Validate();
            if (ghub.IsRunning && (restore || profile != null))
            {
                keyboardBaseline = null;
                original.Clear();
                lights.Clear();
                throw new InvalidOperationException("G HUB is active. Hardware controls are locked.");
            }
            var devices = openTestDevice == null ? HidppEnumerator.Find() : [];
            if (lightingOnly == null) DetectedProducts = devices.Select(d => d.ProductId).Distinct().ToArray();
            List<Reading> rows = [];
            foreach (var (pid, model) in Models)
            {
                if(lightingOnly!=null && lightingOnly!=model) continue;
                token.ThrowIfCancellationRequested();
                var matches = devices.Where(x => x.ProductId == pid).ToArray();
                if (openTestDevice == null && matches.Length != 1)
                {
                    rows.Add(new(model, matches.Length == 0 ? "Disconnected" : "Multiple devices"));
                    continue;
                }
                try
                {
                    bool keys = model == "G512" && (profile?.Keyboard != null || keyboardBaseline != null && (profile != null || restore));
                    IHidppTransport? Open() => openTestDevice != null ? openTestDevice(pid) : keys ? new KeyboardLink(matches[0]) : new HidSharpTransport(matches[0].Device);
                    {
                        using var io = Open();
                        if (io == null) continue;
                        using var dev = new HidppDevice(io, 0xff);
                        rows.Add(await Visit(model, dev, profile, restore, token, lightingOnly!=null));
                    }
                    if (scene != null)
                    {
                        if (rows[^1].State == "Applied") writers.Add((model,() => openTestDevice != null ? openTestDevice(pid)! : new HidSharpTransport(matches[0].Device)));
                    }
                    else if (keys && profile?.Keyboard is { Wave: true } wave)
                    {
                        animation = new CancellationTokenSource();
                        worker = Animate(wave, () => Open()!, animation.Token);
                    }
                }
                catch (HidppException ex) when (model == "G733" && ex.ErrorCode == 5)
                { rows.Add(new(model, "Headset asleep or out of range")); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                { rows.Add(new(model, ex is IOException ? "Device busy or disconnected" : ex.Message)); }
            }
            if (scene != null && writers.Count > 0)
            {
                animation = new CancellationTokenSource();
                worker = AnimateScene(scene, samples!, writers, animation.Token);
            }
            return rows.ToArray();
        }
        finally { gate.Release(); }
    }

    async Task<Reading> Visit(string model, HidppDevice dev, Profile? p, bool restore, CancellationToken token, bool lightsOnly)
    {
        void Guard()
        {
            token.ThrowIfCancellationRequested();
            if (ghub.IsRunning) throw new InvalidOperationException("G HUB started");
        }
        async Task<byte> Index(ushort id)
        {
            if (FeatureIds.IsDenied(id)) throw new InvalidOperationException();
            byte index = await Discovery.GetFeatureIndexAsync(dev, id);
            return index != 0 ? index : throw new NotSupportedException($"Feature {id:X4} unavailable");
        }
        int? battery = null, dpi = null, hz = null;
        if (!lightsOnly && model == "G733")
        {
            battery = (await new AdcBattery(dev, await Index(FeatureIds.AdcMeasurement)).ReadAsync())?.Percent;
            if (battery == null) return new(model, "Headset asleep");
            // G HUB leaves the physical mute key diverted to its software on exit.
            if (p != null)
            {
                byte keys = await Discovery.GetFeatureIndexAsync(dev, 0x8010);
                if (keys != 0) { Guard(); await dev.CallAsync(keys, 2, 0); }
            }
        }
        if (!lightsOnly && model == "G502")
        {
            var mouse = new AdjustableDpi(dev, await Index(FeatureIds.AdjustableDpi));
            var rate = new ReportRate(dev, await Index(FeatureIds.ReportRate));
            dpi = await mouse.GetDpiAsync();
            int ms = await rate.GetIntervalAsync();
            if (ms == 0 || dpi == 0) throw new InvalidDataException("Invalid mouse state");
            hz = 1000 / ms;
            if (p != null || (restore && original.ContainsKey(model)))
            {
                var wanted = restore ? original[model] : (Dpi: p!.Dpi, Rate: p.Hz == 0 ? 0 : 1000 / p.Hz);
                if (wanted.Dpi > 0 && !(await mouse.GetCapabilitiesAsync()).Accepts(wanted.Dpi))
                    throw new InvalidDataException("Unsupported DPI");
                if (wanted.Rate > 0 && !(await rate.GetSupportedIntervalsAsync()).Contains(wanted.Rate))
                    throw new InvalidDataException("Unsupported polling rate");
                if (!restore) original.TryAdd(model, (dpi.Value, ms));
                if (wanted.Dpi > 0 && dpi != wanted.Dpi)
                {
                    Guard();
                    await mouse.SetDpiAsync(wanted.Dpi);
                    dpi = await mouse.GetDpiAsync();
                    if (dpi != wanted.Dpi) throw new IOException("DPI verification failed");
                }
                if (wanted.Rate > 0 && wanted.Rate != ms)
                {
                    Guard();
                    await rate.SetIntervalAsync(wanted.Rate);
                    ms = await rate.GetIntervalAsync();
                    if (ms != wanted.Rate) throw new IOException("Polling verification failed");
                    hz = 1000 / ms;
                }
                if (restore) original.Remove(model);
            }
        }
        if (model == "G512" && (p != null || restore) && (p?.Keyboard != null || keyboardBaseline != null))
        {
            var perKey = new PerKeyLights(dev, await Index(FeatureIds.PerKeyLighting));
            if (p?.Keyboard is { } paint)
            {
                var frame = paint.Frame(0);
                var baseline = keyboardBaseline ?? await perKey.Read();
                if (frame.Keys.Any(key => !baseline.ContainsKey(key))) throw new NotSupportedException("G512 layout differs");
                if (lightsOnly && keyboardBaseline!=null && lastKeyboard is { } previous && previous.Count==frame.Count)
                {
                    var changed=frame.Where(pair=>!previous.TryGetValue(pair.Key,out var old) || old!=pair.Value)
                        .ToDictionary(pair=>pair.Key,pair=>pair.Value);
                    lastKeyboard=null;
                    if(changed.Count!=0)await perKey.Write(changed,Guard);
                    lastKeyboard=frame;
                    return new(model,"Applied");
                }
                keyboardBaseline ??= frame.Keys.ToDictionary(key => key, key => baseline[key]);
                var effects = new ColorLedEffects(dev, await Index(FeatureIds.ColorLedEffects));
                var zone = (await effects.ReadZonesAsync()).Single();
                Guard(); await effects.SetSoftwareControlAsync(true); lights.Add(model);
                Guard(); await effects.SetZoneEffectAsync(zone, new LightEffect.Off());
                await perKey.Write(frame, Guard);
                lastKeyboard=frame;
                return new(model, "Applied");
            }
            lastKeyboard=null;
            await perKey.Write(keyboardBaseline!, Guard);
            keyboardBaseline = null;
        }
        var zones = p?.Zones.Where(z => z.Device == model && z.Mode != "Unchanged").ToArray() ?? [];
        if (zones.Length > 0 || ((restore || p != null) && lights.Contains(model)))
        {
            var led = new ColorLedEffects(dev, await Index(FeatureIds.ColorLedEffects));
            if (zones.Length == 0)
            {
                Guard(); await led.SetSoftwareControlAsync(false);
                lights.Remove(model);
            }
            else
            {
                var available = await led.ReadZonesAsync();
                if (zones.Any(z => z.Index >= available.Count)) throw new InvalidDataException("Zone unavailable");
                // Drop stale effects when a previously previewed zone returns to hardware control.
                if(lights.Contains(model) && zones.Length<available.Count)
                {
                    Guard(); await led.SetSoftwareControlAsync(false);
                }
                Guard(); await led.SetSoftwareControlAsync(true);
                lights.Add(model);
                foreach (var z in zones)
                {
                    Guard();
                    await led.SetZoneEffectAsync(available[z.Index], z.Effect());
                    if (model == "G502" && z.Index == 0 && z.Mode != "Off")
                    {
                        // G502 HERO uses a separate RAM command for the DPI bars.
                        // G HUB sends level 3 for all three bars, irrespective of sensor DPI.
                        byte indicator = await Discovery.GetFeatureIndexAsync(dev, 0x1300);
                        if (indicator != 0)
                        {
                            var info = await dev.CallAsync(indicator, 1, 0);
                            if (info[0] == 0 && info[1] == 2 && info[2] == 3)
                            {
                                Guard();
                                await dev.CallAsync(indicator, 5, 0, 0, 2, 0, 3);
                            }
                        }
                    }
                }
            }
        }
        return new(model, p == null ? "Connected" : "Applied", battery, dpi, hz);
    }
}
