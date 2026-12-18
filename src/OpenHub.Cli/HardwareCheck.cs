using OpenHub.Core;
using OpenHub.Core.Profiles;
using OpenHub.Hid;

internal static class HardwareCheck
{
    internal static async Task<int> Run()
    {
        if (GHubDetector.ForThisMachine().IsRunning)
        {
            Console.Error.WriteLine("Quit G HUB before testing.");
            return 3;
        }
        var control = new Controller();
        var desktop = GHubDatabase.Read().Profiles[0];
        var before = await control.Run();
        foreach (var row in before) Console.WriteLine($"Before {row}");
        var mouse = before.Single(r => r.Model == "G502");
        if (mouse.Dpi is null || mouse.Hz is null || desktop.Dpi == 0 || desktop.Hz == 0)
            throw new InvalidOperationException("No verified G502 baseline or desktop profile.");
        bool ok = false;
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancel.Cancel(); };
        Console.CancelKeyPress += handler;
        try
        {
            var rows = await control.Run(desktop, token: cancel.Token);
            foreach (var row in rows) Console.WriteLine($"Desktop {row}");
            var changed = rows.Single(r => r.Model == "G502");
            if (changed.Dpi == desktop.Dpi && changed.Hz == desktop.Hz && changed.State == "Applied")
            {
                var probe = desktop with { Dpi = desktop.Dpi <= 25550 ? desktop.Dpi + 50 : desktop.Dpi - 50,
                    Hz = desktop.Hz == 1000 ? 500 : 1000 };
                var sample = (await control.Run(probe, token: cancel.Token)).Single(r => r.Model == "G502");
                Console.WriteLine($"Temporary {sample}");
                var back = (await control.Run(desktop, token: cancel.Token)).Single(r => r.Model == "G502");
                Console.WriteLine($"Desktop again {back}");
                ok = rows.All(r => r.State == "Applied") && sample.State == "Applied" &&
                     sample.Dpi == probe.Dpi && sample.Hz == probe.Hz && back.State == "Applied" &&
                     back.Dpi == desktop.Dpi && back.Hz == desktop.Hz;
            }
        }
        finally
        {
            try
            {
                var released = await control.Run(restore: true);
                foreach (var row in released) Console.WriteLine($"Released {row}");
                var after = (await control.Run()).Single(r => r.Model == "G502");
                Console.WriteLine($"Independent read {after}");
                ok &= !control.Owned && after.Dpi == mouse.Dpi && after.Hz == mouse.Hz;
            }
            finally { Console.CancelKeyPress -= handler; }
        }
        return ok ? 0 : 1;
    }
}
